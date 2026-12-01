using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Difficulty;
using MazePCG.Generation;
using MazePCG.Metrics;
using MazePCG.Npcs;
using MazePCG.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace MazePCG.Tests
{
    public class NpcTests
    {
        /// <summary>Corredor reto 1×N (só aberto na horizontal), útil para testar visão e perseguição.</summary>
        private static MazeGrid Corridor(int length)
        {
            var maze = new MazeGrid(length, 2);
            for (int x = 0; x < length - 1; x++) maze.Carve(new Vector2Int(x, 0), new Vector2Int(x + 1, 0));
            return maze;
        }

        private static GuardSpawn SpawnAt(params Vector2Int[] route) => new GuardSpawn { Route = new List<Vector2Int>(route) };

        [Test]
        public void Placement_RoutesAreValidAndAwayFromStart([Values(GeneratorType.RecursiveBacktracker, GeneratorType.Prim)] GeneratorType type)
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var maze = GeneratorFactory.Create(type).Generate(20, 20, seed);
                var layout = GuardPlacer.Place(maze, 3, seed);
                Assert.AreEqual(3, layout.Count);
                foreach (var g in layout.Guards)
                {
                    Assert.Greater(g.Route.Count, 0);
                    Assert.AreNotEqual(maze.Start, g.Route[0]);
                    for (int i = 1; i < g.Route.Count; i++)
                        Assert.IsTrue(maze.IsOpen(g.Route[i - 1], g.Route[i]), "Rota com passo inválido");
                }
            }
        }

        [Test]
        public void Placement_RoutesDoNotCrossLockedDoors()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var maze = new KruskalGenerator().Generate(20, 20, seed);
                var locks = LockKeyGenerator.Place(maze, 3, seed);
                var layout = GuardPlacer.Place(maze, 4, seed, locks);
                foreach (var g in layout.Guards)
                    for (int i = 1; i < g.Route.Count; i++)
                        Assert.AreEqual(-1, locks.DoorBetween(maze, maze.Index(g.Route[i - 1]), maze.Index(g.Route[i])));
            }
        }

        [Test]
        public void Guard_SeesAlongStraightCorridorOnly()
        {
            var maze = Corridor(10);
            Assert.IsTrue(GuardNavigation.CanSee(maze, maze.Index(new Vector2Int(0, 0)), maze.Index(new Vector2Int(5, 0)), 6, GuardNavigation.AlwaysPass));
            Assert.IsFalse(GuardNavigation.CanSee(maze, maze.Index(new Vector2Int(0, 0)), maze.Index(new Vector2Int(8, 0)), 6, GuardNavigation.AlwaysPass), "Fora do alcance");
            Assert.IsFalse(GuardNavigation.CanSee(maze, maze.Index(new Vector2Int(0, 0)), maze.Index(new Vector2Int(0, 1)), 6, GuardNavigation.AlwaysPass), "Atrás de uma parede");
        }

        [Test]
        public void Guard_ChasesAndCatchesStillPlayer()
        {
            var maze = Corridor(10);
            var guard = new GuardAgent(maze, SpawnAt(new Vector2Int(0, 0)), 0, 1);
            int player = maze.Index(new Vector2Int(4, 0));
            for (int i = 0; i < 4; i++) guard.Tick(maze, player, GuardNavigation.AlwaysPass);
            Assert.AreEqual(GuardState.Chase, guard.State);
            Assert.AreEqual(player, guard.Cell);
            Assert.AreEqual(1, guard.TimesSpotted);
        }

        [Test]
        public void Guard_SearchesThenReturnsWhenPlayerDisappears()
        {
            var maze = Corridor(12);
            var guard = new GuardAgent(maze, SpawnAt(new Vector2Int(0, 0), new Vector2Int(1, 0)), 0, 1) { SearchDuration = 3 };
            guard.Tick(maze, maze.Index(new Vector2Int(3, 0)), GuardNavigation.AlwaysPass); // vê o jogador
            Assert.AreEqual(GuardState.Chase, guard.State);

            var seen = new HashSet<GuardState>();
            for (int i = 0; i < 40; i++)
            {
                guard.Tick(maze, -1, GuardNavigation.AlwaysPass); // o jogador desapareceu
                seen.Add(guard.State);
            }
            Assert.IsTrue(seen.Contains(GuardState.Search));
            Assert.IsTrue(seen.Contains(GuardState.Return));
            Assert.AreEqual(GuardState.Patrol, guard.State);
        }

        [Test]
        public void Guard_DoesNotCrossClosedDoor()
        {
            var maze = Corridor(8);
            var locks = new LockKeyLayout();
            locks.Doors.Add(new Door { A = new Vector2Int(2, 0), B = new Vector2Int(3, 0), KeyId = 0 });
            var closed = GuardNavigation.WithDoors(maze, locks, null);
            var open = GuardNavigation.WithDoors(maze, locks, id => true);
            int behindDoor = maze.Index(new Vector2Int(3, 0));
            int player = maze.Index(new Vector2Int(0, 0));

            // porta fechada: não há caminho nem linha de visão
            Assert.AreEqual(behindDoor, GuardNavigation.NextStep(maze, behindDoor, player, closed));
            Assert.IsFalse(GuardNavigation.CanSee(maze, behindDoor, player, 6, closed));

            // porta aberta pelo jogador: o guarda já passa
            Assert.AreEqual(maze.Index(new Vector2Int(2, 0)), GuardNavigation.NextStep(maze, behindDoor, player, open));
            Assert.IsTrue(GuardNavigation.CanSee(maze, behindDoor, player, 6, open));

            // um guarda do outro lado nunca chega ao jogador enquanto a porta estiver fechada
            var guard = new GuardAgent(maze, SpawnAt(new Vector2Int(5, 0)), 0, 1);
            for (int i = 0; i < 30; i++) guard.Tick(maze, player, closed);
            Assert.GreaterOrEqual(guard.Cell % maze.Width, 3, "O guarda atravessou uma porta fechada");
        }

        [Test]
        public void NextStep_FollowsShortestPath()
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var maze = new PrimGenerator().Generate(15, 15, seed);
                int start = maze.Index(maze.Start), goal = maze.Index(maze.Exit);
                int steps = 0, cur = start;
                while (cur != goal && steps < maze.CellCount)
                {
                    cur = GuardNavigation.NextStep(maze, cur, goal, GuardNavigation.AlwaysPass);
                    steps++;
                }
                Assert.AreEqual(MazeMetrics.Compute(maze).SolutionSteps, steps);
            }
        }

        [Test]
        public void Simulation_IsDeterministic()
        {
            var maze = new RecursiveBacktrackerGenerator().Generate(20, 20, 3);
            var path = MazeMetrics.Compute(maze).SolutionPath;
            var layout = GuardPlacer.Place(maze, 3, 3);
            var a = GuardSimulation.Run(maze, layout, path, 3);
            var b = GuardSimulation.Run(maze, layout, path, 3);
            Assert.AreEqual(a.Caught, b.Caught);
            Assert.AreEqual(a.CaptureStep, b.CaptureStep);
            Assert.AreEqual(a.TimesSpotted, b.TimesSpotted);
        }

        [Test]
        public void DifficultyProfiles_PlaceGuards()
        {
            var hard = DifficultyMazeFactory.Generate(DifficultyPresets.Get(DifficultyLevel.Hard), GeneratorType.Kruskal, 5);
            Assert.AreEqual(2, hard.Guards.Count);
            var easy = DifficultyMazeFactory.Generate(DifficultyPresets.Get(DifficultyLevel.Easy), GeneratorType.Kruskal, 5);
            Assert.AreEqual(0, easy.Guards.Count);
        }
    }
}
