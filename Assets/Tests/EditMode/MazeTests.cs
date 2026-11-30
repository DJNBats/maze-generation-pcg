using System.Collections.Generic;
using System.Linq;
using MazePCG.Core;
using MazePCG.Difficulty;
using MazePCG.Generation;
using MazePCG.Generation.SearchBased;
using MazePCG.Metrics;
using MazePCG.Solving;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace MazePCG.Tests
{
    public class GeneratorTests
    {
        private static readonly GeneratorType[] Constructive =
        {
            GeneratorType.RecursiveBacktracker, GeneratorType.Prim, GeneratorType.Kruskal, GeneratorType.RecursiveDivision
        };

        private static IMazeGenerator FastGa(IMazeFitness fitness = null) =>
            new GeneticMazeGenerator(fitness ?? new ComplexityFitness(), new GeneticConfig { PopulationSize = 12, Generations = 8 });

        [Test]
        public void ConstructiveGenerators_ProducePerfectMazes([ValueSource(nameof(Constructive))] GeneratorType type,
            [Values(2, 5, 10, 23)] int size)
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var maze = GeneratorFactory.Create(type).Generate(size, size + 1, seed);
                var m = MazeMetrics.Compute(maze);
                Assert.IsTrue(m.Solvable, $"{type} seed {seed}: sem caminho");
                Assert.AreEqual(1, m.Components, $"{type} seed {seed}: células inalcançáveis");
                Assert.AreEqual(0, m.Loops, $"{type} seed {seed}: um labirinto perfeito não tem ciclos");
                Assert.AreEqual(maze.CellCount - 1, maze.OpenEdgeCount());
            }
        }

        [Test]
        public void Generators_AreDeterministicPerSeed([ValueSource(nameof(Constructive))] GeneratorType type)
        {
            var a = GeneratorFactory.Create(type).Generate(15, 15, 42);
            var b = GeneratorFactory.Create(type).Generate(15, 15, 42);
            var c = GeneratorFactory.Create(type).Generate(15, 15, 43);
            Assert.AreEqual(0, a.EdgeDifferences(b));
            Assert.Greater(a.EdgeDifferences(c), 0);
        }

        [Test]
        public void Genetic_IsDeterministicAndAlwaysSolvable()
        {
            var a = FastGa().Generate(12, 12, 7);
            var b = FastGa().Generate(12, 12, 7);
            Assert.AreEqual(0, a.EdgeDifferences(b));
            var m = MazeMetrics.Compute(a);
            Assert.IsTrue(m.Solvable);
            Assert.AreEqual(1, m.Components);
        }

        [Test]
        public void Genetic_BestFitnessNeverDecreases()
        {
            var ga = new GeneticMazeGenerator(new SolutionLengthFitness(), new GeneticConfig { PopulationSize = 20, Generations = 25 });
            ga.Generate(10, 10, 3);
            var best = ga.LastRun.BestPerGeneration;
            for (int i = 1; i < best.Count; i++) Assert.GreaterOrEqual(best[i], best[i - 1] - 1e-9);
            Assert.Greater(best.Last(), best.First());
        }

        [Test]
        public void Genetic_SolutionLengthFitness_BeatsRandomTrees()
        {
            var ga = new GeneticMazeGenerator(new SolutionLengthFitness(), new GeneticConfig { PopulationSize = 30, Generations = 40 });
            var evolved = MazeMetrics.Compute(ga.Generate(10, 10, 11)).SolutionRatio;
            var kruskal = Enumerable.Range(0, 10)
                .Average(s => MazeMetrics.Compute(new KruskalGenerator().Generate(10, 10, s)).SolutionRatio);
            Assert.Greater(evolved, kruskal);
        }

        [Test]
        public void Braid_CreatesLoopsAndRemovesDeadEnds()
        {
            var maze = new RecursiveBacktrackerGenerator().Generate(20, 20, 5);
            var before = MazeMetrics.Compute(maze);
            int removed = MazePostProcessing.Braid(maze, new Random(1), 1f);
            var after = MazeMetrics.Compute(maze);
            Assert.Greater(removed, 0);
            Assert.Greater(after.Loops, 0);
            Assert.Less(after.DeadEnds, before.DeadEnds);
            Assert.IsTrue(after.Solvable);
        }

        [Test]
        public void LongestPathPlacement_IsAtLeastAsLongAsCorners()
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var maze = new PrimGenerator().Generate(15, 15, seed);
                int corners = MazeMetrics.Compute(maze).SolutionLength;
                MazePostProcessing.PlaceStartExit(maze, ExitPlacement.LongestPath, new Random(seed));
                Assert.GreaterOrEqual(MazeMetrics.Compute(maze).SolutionLength, corners);
            }
        }
    }

    public class SolverTests
    {
        private static IEnumerable<MazeGrid> Mazes()
        {
            for (int seed = 0; seed < 6; seed++)
            {
                yield return new KruskalGenerator().Generate(12, 9, seed);
                var braided = new RecursiveBacktrackerGenerator().Generate(14, 14, seed);
                MazePostProcessing.Braid(braided, new Random(seed), 0.7f);
                yield return braided;
            }
        }

        [Test]
        public void OptimalSolvers_FindShortestPath([Values(SolverType.BFS, SolverType.Dijkstra, SolverType.AStar)] SolverType type)
        {
            foreach (var maze in Mazes())
            {
                var expected = MazeMetrics.Compute(maze).SolutionLength;
                var r = SolverFactory.Create(type).Solve(maze, maze.Start, maze.Exit);
                Assert.IsTrue(r.Success);
                Assert.AreEqual(expected, r.PathLength, $"{type} não encontrou o caminho mais curto");
                AssertValidPath(maze, r.Path);
            }
        }

        [Test]
        public void Dfs_FindsAValidPath()
        {
            foreach (var maze in Mazes())
            {
                var r = new DfsSolver().Solve(maze, maze.Start, maze.Exit);
                Assert.IsTrue(r.Success);
                AssertValidPath(maze, r.Path);
                Assert.GreaterOrEqual(r.PathLength, MazeMetrics.Compute(maze).SolutionLength);
            }
        }

        [Test]
        public void AStar_ExploresNoMoreThanDijkstra()
        {
            foreach (var maze in Mazes())
            {
                var a = new AStarSolver().Solve(maze, maze.Start, maze.Exit);
                var d = new DijkstraSolver().Solve(maze, maze.Start, maze.Exit);
                Assert.LessOrEqual(a.NodesExplored, d.NodesExplored);
            }
        }

        [Test]
        public void Solvers_ReportFailureWhenExitIsWalledOff([Values] SolverType type)
        {
            var maze = new MazeGrid(3, 3); // todas as paredes: nenhum caminho
            var r = SolverFactory.Create(type).Solve(maze, maze.Start, maze.Exit);
            Assert.IsFalse(r.Success);
            Assert.AreEqual(0, r.PathLength);
        }

        private static void AssertValidPath(MazeGrid maze, List<Vector2Int> path)
        {
            Assert.AreEqual(maze.Start, path[0]);
            Assert.AreEqual(maze.Exit, path[path.Count - 1]);
            for (int i = 1; i < path.Count; i++)
                Assert.IsTrue(maze.IsOpen(path[i - 1], path[i]), $"Passo inválido {path[i - 1]} → {path[i]}");
        }
    }

    public class MetricsTests
    {
        /// <summary>Corredor em "serpente" 3x3: um único caminho que passa por todas as células.</summary>
        private static MazeGrid Snake()
        {
            var m = new MazeGrid(3, 3);
            Vector2Int V(int x, int y) => new Vector2Int(x, y);
            m.Carve(V(0, 0), V(1, 0)); m.Carve(V(1, 0), V(2, 0)); m.Carve(V(2, 0), V(2, 1));
            m.Carve(V(2, 1), V(1, 1)); m.Carve(V(1, 1), V(0, 1)); m.Carve(V(0, 1), V(0, 2));
            m.Carve(V(0, 2), V(1, 2)); m.Carve(V(1, 2), V(2, 2));
            return m;
        }

        [Test]
        public void Snake_HasNoDecisionsOrDeadEnds()
        {
            var m = MazeMetrics.Compute(Snake());
            Assert.AreEqual(9, m.SolutionLength);
            Assert.AreEqual(1f, m.SolutionRatio, 1e-6);
            Assert.AreEqual(0, m.DeadEnds);
            Assert.AreEqual(0, m.Junctions);
            Assert.AreEqual(0, m.DecisionsOnPath);
            Assert.AreEqual(0, m.Loops);
            Assert.AreEqual(4, m.TurnsOnPath);
            Assert.AreEqual(2f, m.Tortuosity, 1e-6); // 8 passos / Manhattan 4
        }

        [Test]
        public void OpenRoom_CountsLoops()
        {
            var maze = new MazeGrid(3, 3);
            maze.OpenAllInternal();
            var m = MazeMetrics.Compute(maze);
            Assert.AreEqual(12 - 9 + 1, m.Loops);
            Assert.AreEqual(5, m.SolutionLength);
        }

        [Test]
        public void Diversity_IsZeroForIdenticalMazes()
        {
            var a = new PrimGenerator().Generate(10, 10, 1);
            Assert.AreEqual(0f, MazeDiversity.MeanPairwise(new[] { a, a.Clone() }));
            Assert.Greater(MazeDiversity.Distance(a, new PrimGenerator().Generate(10, 10, 2)), 0f);
        }

        [Test]
        public void DifficultyScore_GrowsWithSize()
        {
            float small = MazeMetrics.Compute(new RecursiveBacktrackerGenerator().Generate(10, 10, 1)).DifficultyScore;
            float large = MazeMetrics.Compute(new RecursiveBacktrackerGenerator().Generate(40, 40, 1)).DifficultyScore;
            Assert.Greater(large, small);
        }
    }

    public class DifficultyTests
    {
        [Test]
        public void HarderLevels_HaveHigherScores()
        {
            float previous = -1f;
            foreach (DifficultyLevel level in System.Enum.GetValues(typeof(DifficultyLevel)))
            {
                var r = DifficultyMazeFactory.Generate(DifficultyPresets.Get(level), GeneratorType.RecursiveBacktracker, 100);
                Assert.IsTrue(r.Metrics.Solvable);
                Assert.Greater(r.Metrics.DifficultyScore, previous, $"{level} não é mais difícil que o nível anterior");
                previous = r.Metrics.DifficultyScore;
            }
        }

        [Test]
        public void AdaptiveDifficulty_RespondsToPerformance()
        {
            var ad = new AdaptiveDifficulty { Level = 0.5f };
            ad.RecordResult(new PlayerRunStats { Completed = true, Moves = 40, OptimalSteps = 40, TimeSeconds = 10 });
            Assert.Greater(ad.Level, 0.5f);
            float afterGood = ad.Level;
            ad.RecordResult(new PlayerRunStats { Completed = true, Moves = 200, OptimalSteps = 40, TimeSeconds = 120 });
            Assert.Less(ad.Level, afterGood);
        }
    }
}
