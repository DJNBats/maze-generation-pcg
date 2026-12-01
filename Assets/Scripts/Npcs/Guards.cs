using System;
using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Puzzles;
using UnityEngine;
using Random = System.Random;

namespace MazePCG.Npcs
{
    /// <summary>Estados da máquina de estados finita de um guarda.</summary>
    public enum GuardState
    {
        /// <summary>Percorre a rota de patrulha (vai e volta).</summary>
        Patrol,

        /// <summary>Viu o jogador: segue-o com A* até à última posição conhecida.</summary>
        Chase,

        /// <summary>Perdeu o jogador de vista: anda ao acaso pelas redondezas durante algum tempo.</summary>
        Search,

        /// <summary>Desistiu da busca: volta à rota de patrulha com A*.</summary>
        Return
    }

    /// <summary>Indica se um agente pode passar da célula <c>from</c> para a célula vizinha <c>to</c> (índices).</summary>
    public delegate bool PassFunc(int from, int to);

    /// <summary>Rota de patrulha de um guarda (células adjacentes; o guarda começa na primeira).</summary>
    [Serializable]
    public class GuardSpawn
    {
        public List<Vector2Int> Route = new List<Vector2Int>();
    }

    [Serializable]
    public class GuardLayout
    {
        public List<GuardSpawn> Guards = new List<GuardSpawn>();
        public int Count => Guards.Count;
    }

    /// <summary>Navegação dos guardas: A*, linha de visão e BFS, todos respeitando um predicado de passagem (portas).</summary>
    public static class GuardNavigation
    {
        public static readonly PassFunc AlwaysPass = (a, b) => true;

        /// <summary>
        /// Predicado que bloqueia as portas trancadas. <paramref name="doorOpen"/> diz se a porta com esse id já está
        /// aberta (o jogador apanhou a chave); null = todas fechadas.
        /// </summary>
        public static PassFunc WithDoors(MazeGrid maze, LockKeyLayout locks, Func<int, bool> doorOpen)
        {
            if (locks == null || locks.Count == 0) return AlwaysPass;
            return (a, b) =>
            {
                int door = locks.DoorBetween(maze, a, b);
                return door < 0 || (doorOpen != null && doorOpen(door));
            };
        }

        /// <summary>
        /// A* (heurística de Manhattan) de <paramref name="from"/> até <paramref name="to"/>. Devolve a próxima célula
        /// do caminho, ou <paramref name="from"/> se já lá estiver ou se o destino for inalcançável.
        /// </summary>
        public static int NextStep(MazeGrid maze, int from, int to, PassFunc pass)
        {
            if (from == to) return from;
            int n = maze.CellCount, w = maze.Width;
            int tx = to % w, ty = to / w;
            var g = new int[n];
            var parent = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) g[i] = int.MaxValue;
            var open = new MinHeap(32);

            int H(int c) => Math.Abs(c % w - tx) + Math.Abs(c / w - ty);

            g[from] = 0;
            parent[from] = -1;
            open.Push(from, H(from), H(from));
            while (open.Count > 0)
            {
                int cur = open.Pop();
                if (closed[cur]) continue;
                closed[cur] = true;
                if (cur == to) break;
                for (int d = 0; d < 4; d++)
                {
                    int nb = maze.OpenNeighbourIndex(cur, d);
                    if (nb < 0 || closed[nb] || !pass(cur, nb)) continue;
                    int ng = g[cur] + 1;
                    if (ng >= g[nb]) continue;
                    g[nb] = ng;
                    parent[nb] = cur;
                    open.Push(nb, ng + H(nb), H(nb));
                }
            }

            if (!closed[to]) return from;
            int c = to;
            while (parent[c] != from) c = parent[c];
            return c;
        }

        /// <summary>
        /// Linha de visão: mesma linha ou coluna, a uma distância ≤ <paramref name="range"/>, sem paredes nem portas
        /// fechadas pelo meio (o guarda vê ao longo dos corredores retos).
        /// </summary>
        public static bool CanSee(MazeGrid maze, int from, int to, int range, PassFunc pass)
        {
            if (from == to) return true;
            int w = maze.Width;
            int fx = from % w, fy = from / w, tx = to % w, ty = to / w;
            if (fx != tx && fy != ty) return false;
            if (Math.Abs(fx - tx) + Math.Abs(fy - ty) > range) return false;

            int dir = fx == tx ? (ty > fy ? 0 : 2) : (tx > fx ? 1 : 3); // 0=N, 1=E, 2=S, 3=W
            int cur = from;
            while (cur != to)
            {
                int nb = maze.OpenNeighbourIndex(cur, dir);
                if (nb < 0 || !pass(cur, nb)) return false;
                cur = nb;
            }
            return true;
        }

        /// <summary>BFS a partir de <paramref name="from"/> (-1 = inalcançável). Se dado, preenche <paramref name="parent"/>.</summary>
        public static int[] Distances(MazeGrid maze, int from, PassFunc pass, int[] parent = null)
        {
            var dist = new int[maze.CellCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            if (parent != null)
                for (int i = 0; i < parent.Length; i++) parent[i] = -1;
            var queue = new Queue<int>();
            dist[from] = 0;
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int nb = maze.OpenNeighbourIndex(cur, d);
                    if (nb < 0 || dist[nb] >= 0 || !pass(cur, nb)) continue;
                    dist[nb] = dist[cur] + 1;
                    if (parent != null) parent[nb] = cur;
                    queue.Enqueue(nb);
                }
            }
            return dist;
        }
    }

    /// <summary>
    /// NPC guarda (R10) controlado por uma máquina de estados finita:
    /// <code>
    /// Patrol ──vê o jogador──► Chase ──chega à última posição sem o ver──► Search ──tempo esgotado──► Return ──na rota──► Patrol
    ///    ▲                       ▲                                           │                          │
    ///    └───────────────────────┴──────────────── vê o jogador ─────────────┴──────────────────────────┘
    /// </code>
    /// Perceção: linha de visão ao longo de corredores retos (alcance <see cref="VisionRange"/>).
    /// Perseguição e regresso: A* sobre o labirinto, recalculado a cada passo (o alvo move-se).
    /// O guarda não tem chaves: só atravessa portas que o jogador já abriu.
    /// A lógica é independente do Unity (testável e usada também nas experiências).
    /// </summary>
    public class GuardAgent
    {
        public readonly int Id;
        public readonly List<int> Route;

        public int VisionRange = 6;
        public int SearchDuration = 8;

        public int Cell { get; private set; }
        public int PreviousCell { get; private set; }
        public GuardState State { get; private set; } = GuardState.Patrol;
        public int LastSeenPlayer { get; private set; } = -1;

        /// <summary>Número de vezes que o guarda detetou o jogador (transições para Chase).</summary>
        public int TimesSpotted { get; private set; }

        private int routeIndex;
        private int routeDir = 1;
        private int searchLeft;
        private readonly Random rng;
        private readonly int[] options = new int[4];

        public GuardAgent(MazeGrid maze, GuardSpawn spawn, int id, int seed)
        {
            if (spawn == null || spawn.Route.Count == 0) throw new ArgumentException("Rota de patrulha vazia");
            Id = id;
            Route = spawn.Route.ConvertAll(c => maze.Index(c));
            Cell = Route[0];
            PreviousCell = Cell;
            rng = new Random(unchecked(seed * 13 + id * 101 + 7));
        }

        /// <summary>Avança um passo. <paramref name="playerCell"/> = índice da célula do jogador (-1 = sem jogador).</summary>
        public void Tick(MazeGrid maze, int playerCell, PassFunc pass)
        {
            bool sees = playerCell >= 0 && GuardNavigation.CanSee(maze, Cell, playerCell, VisionRange, pass);
            if (sees)
            {
                if (State != GuardState.Chase) TimesSpotted++;
                State = GuardState.Chase;
                LastSeenPlayer = playerCell;
            }

            int next = Cell;
            switch (State)
            {
                case GuardState.Chase:
                    next = GuardNavigation.NextStep(maze, Cell, LastSeenPlayer, pass);
                    if (next == Cell)
                    {
                        StartSearch();
                        next = RandomStep(maze, pass);
                    }
                    break;

                case GuardState.Search:
                    next = RandomStep(maze, pass);
                    if (--searchLeft <= 0) State = GuardState.Return;
                    break;

                case GuardState.Return:
                    if (Cell == Route[routeIndex])
                    {
                        State = GuardState.Patrol;
                        next = PatrolStep(maze, pass);
                    }
                    else
                    {
                        next = GuardNavigation.NextStep(maze, Cell, Route[routeIndex], pass);
                    }
                    break;

                default:
                    next = PatrolStep(maze, pass);
                    break;
            }

            PreviousCell = Cell;
            Cell = next;

            // chegou ao último sítio onde viu o jogador e já não o vê: começa a procurar
            if (State == GuardState.Chase && !sees && Cell == LastSeenPlayer) StartSearch();
        }

        private void StartSearch()
        {
            State = GuardState.Search;
            searchLeft = SearchDuration;
        }

        private int PatrolStep(MazeGrid maze, PassFunc pass)
        {
            if (Route.Count == 1) return Cell;
            if (Cell != Route[routeIndex]) return GuardNavigation.NextStep(maze, Cell, Route[routeIndex], pass);

            int ni = routeIndex + routeDir;
            if (ni < 0 || ni >= Route.Count)
            {
                routeDir = -routeDir;
                ni = routeIndex + routeDir;
            }
            routeIndex = ni;
            return GuardNavigation.NextStep(maze, Cell, Route[routeIndex], pass);
        }

        /// <summary>Passo aleatório que evita voltar para trás, exceto num beco sem saída.</summary>
        private int RandomStep(MazeGrid maze, PassFunc pass)
        {
            int count = 0, back = -1;
            for (int d = 0; d < 4; d++)
            {
                int nb = maze.OpenNeighbourIndex(Cell, d);
                if (nb < 0 || !pass(Cell, nb)) continue;
                if (nb == PreviousCell)
                {
                    back = nb;
                    continue;
                }
                options[count++] = nb;
            }
            if (count == 0) return back >= 0 ? back : Cell;
            return options[rng.Next(count)];
        }
    }

    /// <summary>
    /// Coloca os guardas: âncoras afastadas da entrada e umas das outras (amostragem do ponto mais distante, com
    /// aleatoriedade entre os 30% melhores candidatos); cada rota é um caminho de até <c>routeLength</c> células a
    /// partir da âncora, sem atravessar portas trancadas.
    /// </summary>
    public static class GuardPlacer
    {
        public static GuardLayout Place(MazeGrid maze, int count, int seed, LockKeyLayout locks = null, int routeLength = 8)
        {
            var layout = new GuardLayout();
            if (count <= 0) return layout;

            var rng = new Random(unchecked(seed * 17 + 5));
            var closedDoors = GuardNavigation.WithDoors(maze, locks, null);
            int start = maze.Index(maze.Start), exit = maze.Index(maze.Exit);

            var fromStart = GuardNavigation.Distances(maze, start, GuardNavigation.AlwaysPass);
            int maxDist = 0;
            foreach (int d in fromStart) maxDist = Math.Max(maxDist, d);
            int minDist = Math.Max(4, maxDist / 4);

            var candidates = new List<int>();
            for (int i = 0; i < fromStart.Length; i++)
                if (fromStart[i] >= minDist && i != exit) candidates.Add(i);
            if (candidates.Count == 0) return layout;

            // distância de cada célula ao "repulsor" mais próximo (entrada e guardas já colocados)
            var nearest = (int[])fromStart.Clone();
            var parent = new int[maze.CellCount];

            for (int k = 0; k < count && candidates.Count > 0; k++)
            {
                candidates.Sort((a, b) => nearest[b] != nearest[a] ? nearest[b].CompareTo(nearest[a]) : a.CompareTo(b));
                int top = Math.Max(1, (int)Math.Ceiling(candidates.Count * 0.3));
                int anchor = candidates[rng.Next(top)];
                candidates.Remove(anchor);

                var spawn = new GuardSpawn();
                var dist = GuardNavigation.Distances(maze, anchor, closedDoors, parent);
                int reach = 0;
                foreach (int d in dist) reach = Math.Max(reach, d);
                int length = Math.Min(routeLength - 1, reach);

                var ends = new List<int>();
                var safeEnds = new List<int>();
                for (int i = 0; i < dist.Length; i++)
                {
                    if (dist[i] != length) continue;
                    ends.Add(i);
                    if (fromStart[i] >= minDist / 2) safeEnds.Add(i);
                }
                var pool = safeEnds.Count > 0 ? safeEnds : ends;
                int end = pool.Count > 0 ? pool[rng.Next(pool.Count)] : anchor;

                var route = new List<Vector2Int>();
                for (int c = end; c != -1; c = c == anchor ? -1 : parent[c]) route.Add(maze.FromIndex(c));
                route.Reverse(); // âncora → extremo
                spawn.Route = route;
                layout.Guards.Add(spawn);

                var fromAnchor = GuardNavigation.Distances(maze, anchor, GuardNavigation.AlwaysPass);
                for (int i = 0; i < nearest.Length; i++)
                    if (fromAnchor[i] >= 0 && (nearest[i] < 0 || fromAnchor[i] < nearest[i])) nearest[i] = fromAnchor[i];
            }
            return layout;
        }
    }

    public class GuardSimResult
    {
        public int Guards;
        public bool Caught;
        public int CaptureStep = -1;
        public int TimesSpotted;
        public int PlayerSteps;

        /// <summary>Menor distância de Manhattan entre o jogador e um guarda durante o percurso.</summary>
        public int MinDistance = int.MaxValue;
    }

    /// <summary>
    /// Simulação usada nas experiências: um jogador-robô segue um caminho fixo (normalmente o caminho ótimo, sem
    /// reagir aos guardas) enquanto os guardas dão um passo a cada <c>playerStepsPerGuardStep</c> passos do jogador.
    /// Mede quão "perigoso" é cada tipo de labirinto para os mesmos guardas.
    /// </summary>
    public static class GuardSimulation
    {
        public static GuardSimResult Run(MazeGrid maze, GuardLayout layout, IList<Vector2Int> playerPath, int seed,
            int playerStepsPerGuardStep = 2, PassFunc pass = null)
        {
            pass ??= GuardNavigation.AlwaysPass;
            var result = new GuardSimResult { Guards = layout.Count, PlayerSteps = Math.Max(0, playerPath.Count - 1) };
            if (layout.Count == 0 || playerPath.Count == 0)
            {
                result.MinDistance = -1;
                return result;
            }

            var agents = new List<GuardAgent>();
            for (int i = 0; i < layout.Count; i++) agents.Add(new GuardAgent(maze, layout.Guards[i], i, seed));
            int ratio = Math.Max(1, playerStepsPerGuardStep);
            int w = maze.Width;

            for (int step = 0; step < playerPath.Count && !result.Caught; step++)
            {
                int p = maze.Index(playerPath[step]);
                if (Check(agents, p, step, w, result)) break;
                if (step == 0 || step % ratio != 0) continue;
                foreach (var g in agents) g.Tick(maze, p, pass);
                Check(agents, p, step, w, result);
            }

            foreach (var g in agents) result.TimesSpotted += g.TimesSpotted;
            return result;
        }

        private static bool Check(List<GuardAgent> agents, int player, int step, int w, GuardSimResult r)
        {
            foreach (var g in agents)
            {
                int d = Math.Abs(g.Cell % w - player % w) + Math.Abs(g.Cell / w - player / w);
                if (d < r.MinDistance) r.MinDistance = d;
                if (g.Cell == player)
                {
                    r.Caught = true;
                    r.CaptureStep = step;
                    return true;
                }
            }
            return false;
        }
    }
}
