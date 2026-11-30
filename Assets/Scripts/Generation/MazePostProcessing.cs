using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Metrics;
using UnityEngine;
using Random = System.Random;

namespace MazePCG.Generation
{
    public enum ExitPlacement
    {
        /// <summary>Entrada em (0,0) e saída no canto oposto.</summary>
        OppositeCorners,

        /// <summary>Entrada em (0,0) e saída na célula mais distante (em passos) da entrada.</summary>
        FarthestFromStart,

        /// <summary>Entrada e saída nos extremos do caminho mais longo do labirinto (diâmetro).</summary>
        LongestPath
    }

    /// <summary>Operações aplicadas depois da geração para ajustar a dificuldade.</summary>
    public static class MazePostProcessing
    {
        /// <summary>
        /// "Braiding": remove uma fração dos becos sem saída abrindo uma parede extra, o que cria ciclos e, portanto,
        /// caminhos alternativos (o labirinto deixa de ser perfeito). Devolve o número de becos removidos.
        /// </summary>
        public static int Braid(MazeGrid maze, Random rng, float fraction)
        {
            if (fraction <= 0f) return 0;

            var deadEnds = new List<Vector2Int>();
            for (int i = 0; i < maze.CellCount; i++)
                if (maze.Degree(i) == 1) deadEnds.Add(maze.FromIndex(i));
            rng.Shuffle(deadEnds);

            var options = new List<Vector2Int>(3);
            var preferred = new List<Vector2Int>(3);
            int removed = 0;
            foreach (var c in deadEnds)
            {
                if (maze.Degree(c) != 1) continue; // já deixou de ser beco por causa de uma abertura anterior
                if (rng.NextDouble() >= fraction) continue;

                options.Clear();
                preferred.Clear();
                foreach (var n in maze.AllNeighbours(c))
                {
                    if (maze.IsOpen(c, n)) continue;
                    options.Add(n);
                    if (maze.Degree(n) == 1) preferred.Add(n); // ligar dois becos elimina ambos
                }
                if (options.Count == 0) continue;

                var target = preferred.Count > 0 ? preferred[rng.Next(preferred.Count)] : options[rng.Next(options.Count)];
                maze.Carve(c, target);
                removed++;
            }
            return removed;
        }

        public static void PlaceStartExit(MazeGrid maze, ExitPlacement placement, Random rng)
        {
            switch (placement)
            {
                case ExitPlacement.OppositeCorners:
                    maze.Start = new Vector2Int(0, 0);
                    maze.Exit = new Vector2Int(maze.Width - 1, maze.Height - 1);
                    break;

                case ExitPlacement.FarthestFromStart:
                    maze.Start = new Vector2Int(0, 0);
                    maze.Exit = maze.FromIndex(MazeAnalysis.Farthest(maze, maze.Index(maze.Start)));
                    break;

                case ExitPlacement.LongestPath:
                    int a = MazeAnalysis.Farthest(maze, rng.Next(maze.CellCount));
                    int b = MazeAnalysis.Farthest(maze, a);
                    maze.Start = maze.FromIndex(a);
                    maze.Exit = maze.FromIndex(b);
                    break;
            }
        }
    }
}
