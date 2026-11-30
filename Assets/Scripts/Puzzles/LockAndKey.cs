using System;
using System.Collections.Generic;
using System.Diagnostics;
using MazePCG.Core;
using UnityEngine;
using Random = System.Random;

namespace MazePCG.Puzzles
{
    /// <summary>Porta trancada na passagem entre A (lado da entrada) e B. Abre-se com a chave <see cref="KeyId"/>.</summary>
    [Serializable]
    public struct Door
    {
        public Vector2Int A;
        public Vector2Int B;
        public int KeyId;
    }

    [Serializable]
    public struct KeyItem
    {
        public Vector2Int Cell;
        public int Id;
    }

    public enum KeyPlacementStrategy
    {
        /// <summary>Chave numa célula aleatória da zona acessível antes da porta.</summary>
        Random,

        /// <summary>Chave entre as células mais afastadas do caminho de solução (obriga a explorar ramos).</summary>
        MaxDetour
    }

    /// <summary>
    /// Conjunto de portas e chaves de um labirinto (R09). A porta i abre com a chave i; as chaves não se gastam.
    /// Os índices são ordenados pela posição da porta no caminho de solução.
    /// </summary>
    [Serializable]
    public class LockKeyLayout
    {
        public const int MaxDoors = 8;

        public List<Door> Doors = new List<Door>();
        public List<KeyItem> Keys = new List<KeyItem>();

        [NonSerialized] private Dictionary<long, int> doorByEdge;
        [NonSerialized] private Dictionary<int, int> keyByCell;
        [NonSerialized] private int cachedWidth;

        public int Count => Doors.Count;

        /// <summary>Id da chave necessária para atravessar a passagem a↔b (índices de célula), ou -1 se não houver porta.</summary>
        public int DoorBetween(MazeGrid maze, int a, int b)
        {
            BuildLookups(maze);
            return doorByEdge.TryGetValue(EdgeKey(a, b), out int id) ? id : -1;
        }

        /// <summary>Id da chave pousada na célula, ou -1.</summary>
        public int KeyAt(MazeGrid maze, int cell)
        {
            BuildLookups(maze);
            return keyByCell.TryGetValue(cell, out int id) ? id : -1;
        }

        public static long EdgeKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        private void BuildLookups(MazeGrid maze)
        {
            if (doorByEdge != null && cachedWidth == maze.Width) return;
            cachedWidth = maze.Width;
            doorByEdge = new Dictionary<long, int>();
            keyByCell = new Dictionary<int, int>();
            foreach (var d in Doors) doorByEdge[EdgeKey(maze.Index(d.A), maze.Index(d.B))] = d.KeyId;
            foreach (var k in Keys) keyByCell[maze.Index(k.Cell)] = k.Id;
        }
    }

    /// <summary>
    /// Gerador de puzzles de portas e chaves com garantia de solubilidade.
    ///
    /// 1. Calcula o caminho mais curto entrada→saída.
    /// 2. Candidatas a porta: passagens do caminho que são PONTES (sem elas a saída fica inalcançável). Num labirinto
    ///    perfeito todas o são; com ciclos (braiding) só estas garantem que a porta não pode ser contornada.
    /// 3. Escolhe as portas espalhadas ao longo do caminho (com variação aleatória).
    /// 4. Para a porta i calcula a zona acessível com as portas i..k-1 fechadas (as anteriores já podem ser abertas)
    ///    e coloca lá a chave i — de preferência na parte nova da zona (depois da porta i-1), para criar uma sequência,
    ///    e, na estratégia MaxDetour, longe do caminho de solução.
    /// Por construção, a chave i é sempre alcançável antes da porta i ⇒ o puzzle tem solução (verificado também nos testes
    /// com o <see cref="KeyDoorSolver"/>).
    /// </summary>
    public static class LockKeyGenerator
    {
        public static LockKeyLayout Place(MazeGrid maze, int doorCount, int seed,
            KeyPlacementStrategy strategy = KeyPlacementStrategy.MaxDetour)
        {
            var layout = new LockKeyLayout();
            doorCount = Math.Min(Math.Max(0, doorCount), LockKeyLayout.MaxDoors);
            if (doorCount == 0) return layout;

            var rng = new Random(unchecked(seed * 7 + 3));
            int start = maze.Index(maze.Start), exit = maze.Index(maze.Exit);
            var path = ShortestPath(maze, start, exit, null);
            if (path == null || path.Count < 3) return layout;

            // --- 2. pontes do caminho (a passagem 0 fica de fora para a entrada não ficar fechada logo à partida) ---
            var candidates = new List<int>(); // índice i ⇒ passagem path[i] → path[i+1]
            var blocked = new HashSet<long>();
            for (int i = 1; i < path.Count - 1; i++)
            {
                blocked.Clear();
                blocked.Add(LockKeyLayout.EdgeKey(path[i], path[i + 1]));
                if (ShortestPath(maze, start, exit, blocked) == null) candidates.Add(i);
            }
            if (candidates.Count == 0) return layout;
            doorCount = Math.Min(doorCount, candidates.Count);

            // --- 3. portas espalhadas pelo caminho ---
            var chosen = new List<int>();
            float segment = (float)candidates.Count / (doorCount + 1);
            for (int j = 0; j < doorCount; j++)
            {
                float jitter = (float)(rng.NextDouble() - 0.5) * segment * 0.5f;
                int idx = Math.Max(0, Math.Min(candidates.Count - 1, (int)Math.Round(segment * (j + 1) + jitter)));
                while (chosen.Contains(candidates[idx]) && idx < candidates.Count - 1) idx++;
                while (chosen.Contains(candidates[idx]) && idx > 0) idx--;
                if (!chosen.Contains(candidates[idx])) chosen.Add(candidates[idx]);
            }
            chosen.Sort();
            for (int j = 0; j < chosen.Count; j++)
            {
                int i = chosen[j];
                layout.Doors.Add(new Door { A = maze.FromIndex(path[i]), B = maze.FromIndex(path[i + 1]), KeyId = j });
            }

            // --- 4. chaves ---
            var onPath = new HashSet<int>(path);
            var distToPath = DistanceToCells(maze, path);
            var used = new HashSet<int> { start, exit };
            bool[] previousRegion = null;

            for (int j = 0; j < layout.Doors.Count; j++)
            {
                blocked.Clear();
                for (int d = j; d < layout.Doors.Count; d++)
                    blocked.Add(LockKeyLayout.EdgeKey(maze.Index(layout.Doors[d].A), maze.Index(layout.Doors[d].B)));
                var region = Reachable(maze, start, blocked);

                var fresh = new List<int>();
                var any = new List<int>();
                for (int c = 0; c < region.Length; c++)
                {
                    if (!region[c] || used.Contains(c)) continue;
                    any.Add(c);
                    if (previousRegion == null || !previousRegion[c]) fresh.Add(c);
                }
                var pool = fresh.Count > 0 ? fresh : any;
                if (pool.Count == 0) pool.Add(start); // caso degenerado (zona só com a entrada)

                int keyCell = PickKeyCell(pool, onPath, distToPath, rng, strategy);
                used.Add(keyCell);
                layout.Keys.Add(new KeyItem { Cell = maze.FromIndex(keyCell), Id = j });
                previousRegion = region;
            }
            return layout;
        }

        private static int PickKeyCell(List<int> pool, HashSet<int> onPath, int[] distToPath, Random rng, KeyPlacementStrategy strategy)
        {
            var offPath = pool.FindAll(c => !onPath.Contains(c));
            var candidates = offPath.Count > 0 ? offPath : pool;
            if (strategy == KeyPlacementStrategy.Random) return candidates[rng.Next(candidates.Count)];

            // MaxDetour: escolhe aleatoriamente entre os ~15% mais afastados do caminho
            candidates.Sort((a, b) => distToPath[b].CompareTo(distToPath[a]) != 0 ? distToPath[b].CompareTo(distToPath[a]) : a.CompareTo(b));
            int top = Math.Max(1, (int)Math.Ceiling(candidates.Count * 0.15));
            return candidates[rng.Next(top)];
        }

        /// <summary>BFS com passagens bloqueadas. Devolve o caminho (índices) ou null.</summary>
        internal static List<int> ShortestPath(MazeGrid maze, int from, int to, HashSet<long> blocked)
        {
            var parent = new int[maze.CellCount];
            for (int i = 0; i < parent.Length; i++) parent[i] = -2;
            var queue = new Queue<int>();
            parent[from] = -1;
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                if (cur == to) break;
                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || parent[n] != -2) continue;
                    if (blocked != null && blocked.Contains(LockKeyLayout.EdgeKey(cur, n))) continue;
                    parent[n] = cur;
                    queue.Enqueue(n);
                }
            }
            if (parent[to] == -2) return null;
            var path = new List<int>();
            for (int c = to; c != -1; c = parent[c]) path.Add(c);
            path.Reverse();
            return path;
        }

        internal static bool[] Reachable(MazeGrid maze, int from, HashSet<long> blocked)
        {
            var seen = new bool[maze.CellCount];
            var stack = new Stack<int>();
            seen[from] = true;
            stack.Push(from);
            while (stack.Count > 0)
            {
                int cur = stack.Pop();
                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || seen[n] || blocked.Contains(LockKeyLayout.EdgeKey(cur, n))) continue;
                    seen[n] = true;
                    stack.Push(n);
                }
            }
            return seen;
        }

        /// <summary>BFS multi-fonte: distância de cada célula à célula mais próxima do conjunto.</summary>
        private static int[] DistanceToCells(MazeGrid maze, List<int> sources)
        {
            var dist = new int[maze.CellCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
            var queue = new Queue<int>();
            foreach (int s in sources)
            {
                dist[s] = 0;
                queue.Enqueue(s);
            }
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || dist[n] != int.MaxValue) continue;
                    dist[n] = dist[cur] + 1;
                    queue.Enqueue(n);
                }
            }
            return dist;
        }
    }

    /// <summary>
    /// Agente que resolve labirintos com portas e chaves: BFS no espaço de estados (célula, conjunto de chaves),
    /// codificado como célula × 2^k. Encontra o percurso mais curto que apanha as chaves necessárias.
    /// O caminho devolvido pode repetir células (ir buscar uma chave a um beco e voltar).
    /// </summary>
    public static class KeyDoorSolver
    {
        public static SolveResult Solve(MazeGrid maze, LockKeyLayout layout, bool recordVisitOrder = true)
        {
            var result = new SolveResult { Solver = "BFS (célula, chaves)" };
            int k = layout?.Count ?? 0;
            if (k > LockKeyLayout.MaxDoors) throw new ArgumentException("Demasiadas portas");
            int masks = 1 << k;
            int n = maze.CellCount;
            int start = maze.Index(maze.Start), exit = maze.Index(maze.Exit);

            var sw = Stopwatch.StartNew();
            var parent = new int[n * masks];
            for (int i = 0; i < parent.Length; i++) parent[i] = -2;
            var visitedCell = recordVisitOrder ? new bool[n] : null;
            var queue = new Queue<int>();

            int startMask = KeyMask(maze, layout, start, 0);
            int startState = startMask * n + start;
            parent[startState] = -1;
            queue.Enqueue(startState);
            result.NodesGenerated = 1;
            int goalState = -1;

            while (queue.Count > 0)
            {
                result.Iterations++;
                int state = queue.Dequeue();
                int cell = state % n, mask = state / n;
                result.NodesExplored++;
                if (recordVisitOrder && !visitedCell[cell])
                {
                    visitedCell[cell] = true;
                    result.VisitOrder.Add(maze.FromIndex(cell));
                }
                if (cell == exit)
                {
                    goalState = state;
                    break;
                }

                for (int d = 0; d < 4; d++)
                {
                    int next = maze.OpenNeighbourIndex(cell, d);
                    if (next < 0) continue;
                    int door = k > 0 ? layout.DoorBetween(maze, cell, next) : -1;
                    if (door >= 0 && (mask & (1 << door)) == 0) continue; // porta trancada
                    int nextMask = KeyMask(maze, layout, next, mask);
                    int ns = nextMask * n + next;
                    if (parent[ns] != -2) continue;
                    parent[ns] = state;
                    queue.Enqueue(ns);
                    result.NodesGenerated++;
                }
                if (queue.Count > result.MaxFrontierSize) result.MaxFrontierSize = queue.Count;
            }

            sw.Stop();
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            result.Success = goalState >= 0;
            if (result.Success)
            {
                for (int s = goalState; s != -1; s = parent[s]) result.Path.Add(maze.FromIndex(s % n));
                result.Path.Reverse();
            }
            return result;
        }

        private static int KeyMask(MazeGrid maze, LockKeyLayout layout, int cell, int mask)
        {
            if (layout == null || layout.Count == 0) return mask;
            int key = layout.KeyAt(maze, cell);
            return key >= 0 ? mask | (1 << key) : mask;
        }
    }

    /// <summary>Métricas do puzzle: quanto as chaves obrigam a desviar do caminho direto.</summary>
    [Serializable]
    public class LockKeyMetrics
    {
        public int Doors;
        public bool Solvable;
        public int BaseSteps;
        public int StepsWithKeys;
        public int StatesExplored;
        public double SolveMs;

        /// <summary>Passos extra para ir buscar as chaves.</summary>
        public int Detour => Solvable ? StepsWithKeys - BaseSteps : 0;

        /// <summary>Passos com chaves / passos do caminho direto (1 = as chaves estão no caminho).</summary>
        public float DetourRatio => Solvable && BaseSteps > 0 ? (float)StepsWithKeys / BaseSteps : 0f;

        public static LockKeyMetrics Compute(MazeGrid maze, LockKeyLayout layout)
        {
            var baseSolve = KeyDoorSolver.Solve(maze, null, false);
            var r = KeyDoorSolver.Solve(maze, layout, false);
            return new LockKeyMetrics
            {
                Doors = layout?.Count ?? 0,
                Solvable = r.Success,
                BaseSteps = Math.Max(0, baseSolve.PathLength - 1),
                StepsWithKeys = Math.Max(0, r.PathLength - 1),
                StatesExplored = r.NodesExplored,
                SolveMs = r.ElapsedMs
            };
        }
    }
}
