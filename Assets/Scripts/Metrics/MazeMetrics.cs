using System;
using System.Collections.Generic;
using MazePCG.Core;
using UnityEngine;

namespace MazePCG.Metrics
{
    /// <summary>Análise de grafo sobre o labirinto (BFS sem alocações extra por vizinho).</summary>
    public static class MazeAnalysis
    {
        /// <summary>Distância em passos de <paramref name="from"/> a todas as células (-1 = inalcançável).</summary>
        public static int[] Distances(MazeGrid maze, int from, int[] parent = null)
        {
            var dist = new int[maze.CellCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            if (parent != null)
                for (int i = 0; i < parent.Length; i++) parent[i] = -1;

            var queue = new int[maze.CellCount];
            int head = 0, tail = 0;
            dist[from] = 0;
            queue[tail++] = from;
            while (head < tail)
            {
                int cur = queue[head++];
                for (int d = 0; d < 4; d++)
                {
                    int n = maze.OpenNeighbourIndex(cur, d);
                    if (n < 0 || dist[n] >= 0) continue;
                    dist[n] = dist[cur] + 1;
                    if (parent != null) parent[n] = cur;
                    queue[tail++] = n;
                }
            }
            return dist;
        }

        /// <summary>Célula alcançável mais distante de <paramref name="from"/>.</summary>
        public static int Farthest(MazeGrid maze, int from)
        {
            var dist = Distances(maze, from);
            int best = from;
            for (int i = 0; i < dist.Length; i++)
                if (dist[i] > dist[best]) best = i;
            return best;
        }

        /// <summary>Número de componentes ligadas (1 = todas as células alcançáveis).</summary>
        public static int ConnectedComponents(MazeGrid maze)
        {
            var seen = new bool[maze.CellCount];
            var stack = new Stack<int>();
            int components = 0;
            for (int s = 0; s < seen.Length; s++)
            {
                if (seen[s]) continue;
                components++;
                seen[s] = true;
                stack.Push(s);
                while (stack.Count > 0)
                {
                    int cur = stack.Pop();
                    for (int d = 0; d < 4; d++)
                    {
                        int n = maze.OpenNeighbourIndex(cur, d);
                        if (n < 0 || seen[n]) continue;
                        seen[n] = true;
                        stack.Push(n);
                    }
                }
            }
            return components;
        }
    }

    /// <summary>
    /// Métricas estruturais de um labirinto (R05). Todas são calculadas em O(n) sobre o número de células, para
    /// poderem ser usadas dentro da função de fitness do algoritmo genético.
    /// </summary>
    [Serializable]
    public class MazeMetrics
    {
        public int Width;
        public int Height;
        public int Cells;

        /// <summary>Existe caminho entre a entrada e a saída (R03).</summary>
        public bool Solvable;

        /// <summary>Número de componentes ligadas (1 = todas as células são alcançáveis).</summary>
        public int Components;

        /// <summary>Número de células do caminho mais curto entre entrada e saída (inclui ambas).</summary>
        public int SolutionLength;

        /// <summary>SolutionLength / Cells: fração do labirinto que o caminho de solução percorre.</summary>
        public float SolutionRatio;

        /// <summary>Passos da solução / distância de Manhattan entre entrada e saída (1 = caminho em linha reta).</summary>
        public float Tortuosity;

        /// <summary>Células com uma única abertura (excluindo entrada e saída).</summary>
        public int DeadEnds;
        public float DeadEndRatio;

        /// <summary>Células com 3 ou mais aberturas.</summary>
        public int Junctions;
        public float JunctionRatio;

        /// <summary>Células com exatamente 2 aberturas.</summary>
        public int Corridors;

        /// <summary>Média de (aberturas − 1) nas células que não são becos: nº médio de opções para "seguir em frente".</summary>
        public float BranchingFactor;

        /// <summary>Número ciclomático (arestas − células + componentes): nº de ciclos independentes = caminhos alternativos.</summary>
        public int Loops;
        public float LoopRatio;

        /// <summary>Células do caminho de solução onde o jogador tem de escolher entre 2 ou mais opções.</summary>
        public int DecisionsOnPath;

        /// <summary>DecisionsOnPath / passos da solução.</summary>
        public float DecisionDensity;

        /// <summary>Mudanças de direção ao longo do caminho de solução.</summary>
        public int TurnsOnPath;
        public float TurnRatio;

        /// <summary>Comprimento médio/máximo dos ramos sem saída (desde o beco até à interseção mais próxima).</summary>
        public float MeanDeadEndDepth;
        public int MaxDeadEndDepth;

        /// <summary>Pontuação composta de dificuldade em [0,1] (ver <see cref="ComputeDifficultyScore"/>).</summary>
        public float DifficultyScore;

        [NonSerialized] public List<Vector2Int> SolutionPath = new List<Vector2Int>();

        public int SolutionSteps => Math.Max(0, SolutionLength - 1);

        public static MazeMetrics Compute(MazeGrid maze)
        {
            var m = new MazeMetrics
            {
                Width = maze.Width,
                Height = maze.Height,
                Cells = maze.CellCount
            };

            int start = maze.Index(maze.Start);
            int exit = maze.Index(maze.Exit);
            var parent = new int[maze.CellCount];
            var dist = MazeAnalysis.Distances(maze, start, parent);

            // --- caminho de solução ---
            m.Solvable = dist[exit] >= 0;
            if (m.Solvable)
            {
                for (int c = exit; c != -1; c = parent[c]) m.SolutionPath.Add(maze.FromIndex(c));
                m.SolutionPath.Reverse();
            }
            m.SolutionLength = m.SolutionPath.Count;
            m.SolutionRatio = (float)m.SolutionLength / m.Cells;
            int manhattan = Math.Abs(maze.Exit.x - maze.Start.x) + Math.Abs(maze.Exit.y - maze.Start.y);
            m.Tortuosity = m.Solvable && manhattan > 0 ? (float)m.SolutionSteps / manhattan : 0f;

            // --- tipos de célula ---
            int branchingSum = 0, branchingCells = 0;
            for (int i = 0; i < maze.CellCount; i++)
            {
                int deg = maze.Degree(i);
                if (deg == 1 && i != start && i != exit) m.DeadEnds++;
                else if (deg == 2) m.Corridors++;
                else if (deg >= 3) m.Junctions++;
                if (deg >= 2)
                {
                    branchingSum += deg - 1;
                    branchingCells++;
                }
            }
            m.DeadEndRatio = (float)m.DeadEnds / m.Cells;
            m.JunctionRatio = (float)m.Junctions / m.Cells;
            m.BranchingFactor = branchingCells > 0 ? (float)branchingSum / branchingCells : 0f;

            // --- ciclos / caminhos alternativos ---
            m.Components = MazeAnalysis.ConnectedComponents(maze);
            m.Loops = maze.OpenEdgeCount() - m.Cells + m.Components;
            m.LoopRatio = (float)m.Loops / m.Cells;

            // --- decisões e viragens ao longo da solução ---
            var path = m.SolutionPath;
            for (int i = 0; i < path.Count - 1; i++)
            {
                int options = maze.Degree(path[i]) - (i > 0 ? 1 : 0); // não conta voltar para trás
                if (options >= 2) m.DecisionsOnPath++;
                if (i > 0 && path[i] - path[i - 1] != path[i + 1] - path[i]) m.TurnsOnPath++;
            }
            m.DecisionDensity = m.SolutionSteps > 0 ? (float)m.DecisionsOnPath / m.SolutionSteps : 0f;
            m.TurnRatio = m.SolutionSteps > 1 ? (float)m.TurnsOnPath / (m.SolutionSteps - 1) : 0f;

            // --- profundidade dos ramos sem saída ("armadilhas") ---
            ComputeDeadEndDepth(maze, start, exit, m);

            m.DifficultyScore = ComputeDifficultyScore(m);
            return m;
        }

        private static void ComputeDeadEndDepth(MazeGrid maze, int start, int exit, MazeMetrics m)
        {
            long total = 0;
            int count = 0;
            for (int i = 0; i < maze.CellCount; i++)
            {
                if (i == start || i == exit || maze.Degree(i) != 1) continue;
                int prev = -1, cur = i, depth = 0;
                // avança enquanto estiver num corredor sem escolhas
                while (depth <= maze.CellCount)
                {
                    int next = -1;
                    for (int d = 0; d < 4; d++)
                    {
                        int n = maze.OpenNeighbourIndex(cur, d);
                        if (n >= 0 && n != prev) { next = n; break; }
                    }
                    if (next < 0) break;
                    depth++;
                    prev = cur;
                    cur = next;
                    if (maze.Degree(cur) != 2 || cur == start || cur == exit) break;
                }
                total += depth;
                count++;
                if (depth > m.MaxDeadEndDepth) m.MaxDeadEndDepth = depth;
            }
            m.MeanDeadEndDepth = count > 0 ? (float)total / count : 0f;
        }

        /// <summary>
        /// Pontuação de dificuldade em [0,1]. Combinação ponderada (decisão de projeto, a discutir no relatório):
        /// 30% dimensão, 25% comprimento relativo da solução, 20% densidade de decisões, 15% becos sem saída
        /// e 10% ausência de caminhos alternativos.
        /// </summary>
        public static float ComputeDifficultyScore(MazeMetrics m)
        {
            if (!m.Solvable) return 0f;
            float size = Clamp01(m.Cells / 1600f);            // 40x40 = 1
            float path = Clamp01(m.SolutionRatio / 0.5f);
            float decisions = Clamp01(m.DecisionDensity / 0.4f);
            float deadEnds = Clamp01(m.DeadEndRatio / 0.3f);
            float noLoops = 1f - Clamp01(m.LoopRatio / 0.1f);
            return 0.30f * size + 0.25f * path + 0.20f * decisions + 0.15f * deadEnds + 0.10f * noLoops;
        }

        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>Diversidade entre labirintos: distância de Hamming normalizada sobre as paredes internas.</summary>
    public static class MazeDiversity
    {
        public static float Distance(MazeGrid a, MazeGrid b) => (float)a.EdgeDifferences(b) / a.InternalEdgeCount;

        /// <summary>Média das distâncias entre todos os pares (0 = todos iguais).</summary>
        public static float MeanPairwise(IList<MazeGrid> mazes)
        {
            double sum = 0;
            int pairs = 0;
            for (int i = 0; i < mazes.Count; i++)
            for (int j = i + 1; j < mazes.Count; j++)
            {
                sum += Distance(mazes[i], mazes[j]);
                pairs++;
            }
            return pairs > 0 ? (float)(sum / pairs) : 0f;
        }
    }

    /// <summary>Estatística descritiva para as tabelas das experiências.</summary>
    public static class Stats
    {
        public static double Mean(IList<double> v)
        {
            if (v.Count == 0) return 0;
            double s = 0;
            foreach (var x in v) s += x;
            return s / v.Count;
        }

        /// <summary>Desvio-padrão amostral (n − 1).</summary>
        public static double StdDev(IList<double> v)
        {
            if (v.Count < 2) return 0;
            double mean = Mean(v), s = 0;
            foreach (var x in v) s += (x - mean) * (x - mean);
            return Math.Sqrt(s / (v.Count - 1));
        }
    }
}
