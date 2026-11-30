using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Difficulty;
using MazePCG.Generation;
using MazePCG.Puzzles;
using MazePCG.Solving;
using NUnit.Framework;
using Random = System.Random;

namespace MazePCG.Tests
{
    public class LockKeyTests
    {
        private static IEnumerable<MazeGrid> Mazes()
        {
            foreach (var type in new[] { GeneratorType.RecursiveBacktracker, GeneratorType.Prim, GeneratorType.Kruskal, GeneratorType.RecursiveDivision })
            for (int seed = 0; seed < 8; seed++)
            {
                yield return GeneratorFactory.Create(type).Generate(15, 15, seed);
                var braided = GeneratorFactory.Create(type).Generate(15, 15, seed + 100);
                MazePostProcessing.Braid(braided, new Random(seed), 0.5f);
                yield return braided;
            }
        }

        [Test]
        public void Puzzles_AreAlwaysSolvable([Values(1, 2, 3, 5)] int doors,
            [Values(KeyPlacementStrategy.Random, KeyPlacementStrategy.MaxDetour)] KeyPlacementStrategy strategy)
        {
            int seed = 0;
            foreach (var maze in Mazes())
            {
                var layout = LockKeyGenerator.Place(maze, doors, seed++, strategy);
                Assert.AreEqual(layout.Doors.Count, layout.Keys.Count);
                var r = KeyDoorSolver.Solve(maze, layout);
                Assert.IsTrue(r.Success, $"Puzzle sem solução (seed {seed}, {layout.Count} portas)");
            }
        }

        [Test]
        public void Doors_CannotBeBypassed()
        {
            int seed = 0;
            foreach (var maze in Mazes())
            {
                var layout = LockKeyGenerator.Place(maze, 2, seed++);
                if (layout.Count == 0) continue;

                // Sem nenhuma chave (removidas), a saída não pode ser alcançável.
                var noKeys = new LockKeyLayout { Doors = layout.Doors };
                Assert.IsFalse(KeyDoorSolver.Solve(maze, noKeys).Success, "Uma porta pode ser contornada");
            }
        }

        [Test]
        public void PerfectMazes_GetAllRequestedDoors()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var maze = new RecursiveBacktrackerGenerator().Generate(20, 20, seed);
                Assert.AreEqual(3, LockKeyGenerator.Place(maze, 3, seed).Count);
            }
        }

        [Test]
        public void KeySolver_PathIsValidAndCollectsKeysBeforeDoors()
        {
            var maze = new PrimGenerator().Generate(20, 20, 4);
            var layout = LockKeyGenerator.Place(maze, 3, 4);
            var r = KeyDoorSolver.Solve(maze, layout);
            Assert.IsTrue(r.Success);
            Assert.AreEqual(maze.Start, r.Path[0]);
            Assert.AreEqual(maze.Exit, r.Path[r.Path.Count - 1]);

            int mask = 0;
            for (int i = 0; i < r.Path.Count; i++)
            {
                int cell = maze.Index(r.Path[i]);
                if (i > 0)
                {
                    int prev = maze.Index(r.Path[i - 1]);
                    Assert.IsTrue(maze.IsOpen(r.Path[i - 1], r.Path[i]));
                    int door = layout.DoorBetween(maze, prev, cell);
                    if (door >= 0) Assert.AreNotEqual(0, mask & (1 << door), $"Atravessou a porta {door} sem a chave");
                }
                int key = layout.KeyAt(maze, cell);
                if (key >= 0) mask |= 1 << key;
            }
        }

        [Test]
        public void KeysAddDetour_AndMaxDetourIsLongerThanRandom()
        {
            double random = 0, maxDetour = 0;
            for (int seed = 0; seed < 15; seed++)
            {
                var maze = new RecursiveBacktrackerGenerator().Generate(20, 20, seed);
                var lkR = LockKeyMetrics.Compute(maze, LockKeyGenerator.Place(maze, 2, seed, KeyPlacementStrategy.Random));
                var lkM = LockKeyMetrics.Compute(maze, LockKeyGenerator.Place(maze, 2, seed, KeyPlacementStrategy.MaxDetour));
                Assert.GreaterOrEqual(lkM.StepsWithKeys, lkM.BaseSteps);
                random += lkR.Detour;
                maxDetour += lkM.Detour;
            }
            Assert.Greater(maxDetour, random);
        }

        [Test]
        public void WithoutDoors_KeySolverMatchesBfs()
        {
            foreach (var maze in Mazes())
            {
                var a = KeyDoorSolver.Solve(maze, new LockKeyLayout());
                var b = new BfsSolver().Solve(maze, maze.Start, maze.Exit);
                Assert.AreEqual(b.PathLength, a.PathLength);
            }
        }

        [Test]
        public void DifficultyProfiles_PlaceDoors()
        {
            var hard = DifficultyMazeFactory.Generate(DifficultyPresets.Get(DifficultyLevel.Hard), GeneratorType.Kruskal, 3);
            Assert.AreEqual(2, hard.Locks.Count);
            Assert.IsTrue(KeyDoorSolver.Solve(hard.Maze, hard.Locks).Success);
            var easy = DifficultyMazeFactory.Generate(DifficultyPresets.Get(DifficultyLevel.Easy), GeneratorType.Kruskal, 3);
            Assert.AreEqual(0, easy.Locks.Count);
        }
    }
}
