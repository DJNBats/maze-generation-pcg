using System;
using System.Collections.Generic;
using System.Diagnostics;
using MazePCG.Core;
using UnityEngine;

namespace MazePCG.Solving
{
    public enum SolverType
    {
        BFS,
        DFS,
        Dijkstra,
        AStar
    }

    public static class SolverFactory
    {
        public static readonly SolverType[] All = { SolverType.BFS, SolverType.DFS, SolverType.Dijkstra, SolverType.AStar };

        public static MazeSolverBase Create(SolverType type)
        {
            switch (type)
            {
                case SolverType.BFS: return new BfsSolver();
                case SolverType.DFS: return new DfsSolver();
                case SolverType.Dijkstra: return new DijkstraSolver();
                default: return new AStarSolver();
            }
        }
    }

    /// <summary>
    /// Base comum: mede o tempo, reconstrói o caminho e regista as métricas de pesquisa.
    /// Os solvers trabalham sobre índices de células (sem alocações por vizinho) para que o tempo medido
    /// reflita o algoritmo e não o garbage collector.
    /// </summary>
    public abstract class MazeSolverBase : IMazeSolver
    {
        /// <summary>Guardar a ordem de expansão (para a animação). Desligar nas experiências para não afetar o tempo.</summary>
        public bool RecordVisitOrder = true;

        public abstract string Name { get; }

        public SolveResult Solve(MazeGrid maze, Vector2Int start, Vector2Int goal)
        {
            var result = new SolveResult { Solver = Name };
            var parent = new int[maze.CellCount];
            for (int i = 0; i < parent.Length; i++) parent[i] = -1;

            var sw = Stopwatch.StartNew();
            bool found = Search(maze, maze.Index(start), maze.Index(goal), parent, result);
            sw.Stop();

            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            result.Success = found;
            if (found) BuildPath(maze, parent, maze.Index(start), maze.Index(goal), result.Path);
            return result;
        }

        /// <summary>Executa a pesquisa. Deve preencher <paramref name="parent"/> e as métricas de <paramref name="r"/>.</summary>
        protected abstract bool Search(MazeGrid maze, int start, int goal, int[] parent, SolveResult r);

        /// <summary>Custo de entrar numa célula. Uniforme (1) por omissão; pode ser alterado para terreno com custos.</summary>
        protected virtual float StepCost(MazeGrid maze, int from, int to) => 1f;

        protected void Visit(MazeGrid maze, int cell, SolveResult r)
        {
            r.NodesExplored++;
            if (RecordVisitOrder) r.VisitOrder.Add(maze.FromIndex(cell));
        }

        private static void BuildPath(MazeGrid maze, int[] parent, int start, int goal, List<Vector2Int> path)
        {
            for (int c = goal; c != -1; c = c == start ? -1 : parent[c])
                path.Add(maze.FromIndex(c));
            path.Reverse();
        }
    }

    /// <summary>
    /// Breadth-First Search: explora por camadas de distância. Completo e ótimo com custos uniformes.
    /// Complexidade O(V + E); a fronteira pode crescer até à largura máxima da árvore de pesquisa.
    /// </summary>
    public sealed class BfsSolver : MazeSolverBase
    {
        public override string Name => "BFS";

        protected override bool Search(MazeGrid maze, int start, int goal, int[] parent, SolveResult r)
        {
            var visited = new bool[maze.CellCount];
            var queue = new Queue<int>();
            visited[start] = true;
            queue.Enqueue(start);
            r.NodesGenerated = 1;

            while (queue.Count > 0)
            {
                r.Iterations++;
                int cur = queue.Dequeue();
                Visit(maze, cur, r);
                if (cur == goal) return true;

                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || visited[n]) continue;
                    visited[n] = true;
                    parent[n] = cur;
                    queue.Enqueue(n);
                    r.NodesGenerated++;
                }
                if (queue.Count > r.MaxFrontierSize) r.MaxFrontierSize = queue.Count;
            }
            return false;
        }
    }

    /// <summary>
    /// Depth-First Search: segue um corredor até ao fim antes de recuar. Completo em grafos finitos mas NÃO ótimo
    /// em labirintos com ciclos. Incluído como termo de comparação (equivalente a um jogador que explora "às cegas").
    /// </summary>
    public sealed class DfsSolver : MazeSolverBase
    {
        public override string Name => "DFS";

        protected override bool Search(MazeGrid maze, int start, int goal, int[] parent, SolveResult r)
        {
            var visited = new bool[maze.CellCount];
            var stack = new Stack<int>();
            stack.Push(start);
            r.NodesGenerated = 1;

            while (stack.Count > 0)
            {
                r.Iterations++;
                int cur = stack.Pop();
                if (visited[cur]) continue;
                visited[cur] = true;
                Visit(maze, cur, r);
                if (cur == goal) return true;

                // ordem inversa para que o Norte seja expandido primeiro
                for (int d = 3; d >= 0; d--)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || visited[n]) continue;
                    parent[n] = cur;
                    stack.Push(n);
                    r.NodesGenerated++;
                }
                if (stack.Count > r.MaxFrontierSize) r.MaxFrontierSize = stack.Count;
            }
            return false;
        }
    }

    /// <summary>
    /// Dijkstra: expande por ordem crescente de custo acumulado g(n) com uma fila de prioridade.
    /// Com custos uniformes encontra o mesmo caminho que o BFS, mas paga o custo O(log n) da fila de prioridade —
    /// a diferença no tempo de execução é um dos pontos de análise.
    /// </summary>
    public sealed class DijkstraSolver : MazeSolverBase
    {
        public override string Name => "Dijkstra";

        protected override bool Search(MazeGrid maze, int start, int goal, int[] parent, SolveResult r)
        {
            var dist = new float[maze.CellCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = float.PositiveInfinity;
            var closed = new bool[maze.CellCount];
            var open = new MinHeap(64);

            dist[start] = 0f;
            open.Push(start, 0f);
            r.NodesGenerated = 1;

            while (open.Count > 0)
            {
                r.Iterations++;
                int cur = open.Pop();
                if (closed[cur]) continue; // entrada obsoleta (lazy deletion)
                closed[cur] = true;
                Visit(maze, cur, r);
                if (cur == goal) return true;

                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || closed[n]) continue;
                    float nd = dist[cur] + StepCost(maze, cur, n);
                    if (nd >= dist[n]) continue;
                    dist[n] = nd;
                    parent[n] = cur;
                    open.Push(n, nd);
                    r.NodesGenerated++;
                }
                if (open.Count > r.MaxFrontierSize) r.MaxFrontierSize = open.Count;
            }
            return false;
        }
    }

    /// <summary>
    /// A*: expande por ordem de f(n) = g(n) + h(n), com h = distância de Manhattan até à saída (admissível e
    /// consistente numa grelha 4-conexa, logo o caminho é ótimo). Desempate por menor h para favorecer nós mais
    /// próximos do objetivo. Num labirinto perfeito a heurística engana-se com frequência (a saída "parece perto"
    /// mas o corredor afasta-se), o que é interessante de analisar.
    /// </summary>
    public sealed class AStarSolver : MazeSolverBase
    {
        public override string Name => "A*";

        /// <summary>Peso da heurística (1 = A* clássico; &gt;1 = Weighted A*, mais rápido mas não ótimo).</summary>
        public float HeuristicWeight = 1f;

        protected override bool Search(MazeGrid maze, int start, int goal, int[] parent, SolveResult r)
        {
            var g = new float[maze.CellCount];
            for (int i = 0; i < g.Length; i++) g[i] = float.PositiveInfinity;
            var closed = new bool[maze.CellCount];
            var open = new MinHeap(64);
            int gx = goal % maze.Width, gy = goal / maze.Width;

            float H(int cell) => HeuristicWeight * (Math.Abs(cell % maze.Width - gx) + Math.Abs(cell / maze.Width - gy));

            g[start] = 0f;
            open.Push(start, H(start), H(start));
            r.NodesGenerated = 1;

            while (open.Count > 0)
            {
                r.Iterations++;
                int cur = open.Pop();
                if (closed[cur]) continue;
                closed[cur] = true;
                Visit(maze, cur, r);
                if (cur == goal) return true;

                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || closed[n]) continue;
                    float ng = g[cur] + StepCost(maze, cur, n);
                    if (ng >= g[n]) continue;
                    g[n] = ng;
                    parent[n] = cur;
                    float h = H(n);
                    open.Push(n, ng + h, h);
                    r.NodesGenerated++;
                }
                if (open.Count > r.MaxFrontierSize) r.MaxFrontierSize = open.Count;
            }
            return false;
        }
    }
}
