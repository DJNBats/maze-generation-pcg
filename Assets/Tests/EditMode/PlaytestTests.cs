using System;
using System.Collections.Generic;
using System.Linq;
using MazePCG.Metrics;
using MazePCG.Playtesting;
using NUnit.Framework;

namespace MazePCG.Tests
{
    public class PlaytestTests
    {
        private static PlaytestOptions Only(bool generators = false, bool levels = false, bool adaptive = false, bool practice = false) =>
            new PlaytestOptions { Practice = practice, Generators = generators, Levels = levels, Adaptive = adaptive };

        private static int Columns(string csvLine) => Csv.Split(csvLine).Count;

        [Test]
        public void GeneratorOrder_EachGeneratorOncePerParticipantAndOncePerPosition()
        {
            int k = PlaytestPlan.GeneratorConditions.Length;
            var counts = new int[k, k]; // gerador × posição
            for (int p = 1; p <= k; p++)
            {
                var gens = PlaytestPlan.Build($"P{p:00}", Only(generators: true)).Select(t => t.Generator).ToList();
                CollectionAssert.AreEquivalent(PlaytestPlan.GeneratorConditions, gens);
                for (int pos = 0; pos < gens.Count; pos++) counts[Array.IndexOf(PlaytestPlan.GeneratorConditions, gens[pos]), pos]++;
            }
            foreach (int c in counts) Assert.AreEqual(1, c);
        }

        [Test]
        public void GeneratorOrder_BalancesFirstOrderCarryOver()
        {
            var pairs = new HashSet<(int, int)>();
            foreach (var order in PlaytestPlan.GeneratorOrders)
                for (int i = 0; i + 1 < order.Length; i++)
                    Assert.IsTrue(pairs.Add((order[i], order[i + 1])), "Par repetido");
            Assert.AreEqual(4 * 3, pairs.Count); // todos os pares ordenados de 4 condições
        }

        [Test]
        public void LevelOrder_EachLevelTwiceInEachPositionOverSixParticipants()
        {
            var counts = new int[3, 3];
            for (int p = 1; p <= 6; p++)
            {
                var levels = PlaytestPlan.Build($"P{p}", Only(levels: true)).Select(t => t.Level.Value).ToList();
                CollectionAssert.AreEquivalent(PlaytestPlan.LevelConditions, levels);
                for (int pos = 0; pos < 3; pos++) counts[Array.IndexOf(PlaytestPlan.LevelConditions, levels[pos]), pos]++;
            }
            foreach (int c in counts) Assert.AreEqual(2, c);
        }

        [Test]
        public void Plan_IsDeterministicAndOrderedByBlock()
        {
            var a = PlaytestPlan.Build("P03", new PlaytestOptions());
            var b = PlaytestPlan.Build("P03", new PlaytestOptions());
            Assert.AreEqual(1 + 4 + 3 + 3, a.Count);
            Assert.AreEqual(PlaytestBlock.Practice, a[0].Block);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(i, a[i].Index);
                Assert.AreEqual(a[i].Condition, b[i].Condition);
                Assert.AreEqual(a[i].Seed, b[i].Seed);
                if (i > 0) Assert.GreaterOrEqual((int)a[i].Block, (int)a[i - 1].Block, "Blocos fora de ordem");
            }
            Assert.IsTrue(a.Where(t => t.Block == PlaytestBlock.Generators).All(t => t.Doors == 0 && t.Guards == 0));
        }

        [Test]
        public void Plan_SeedsDifferBetweenParticipants()
        {
            var a = PlaytestPlan.Build("P01", Only(generators: true)).ToDictionary(t => t.Condition, t => t.Seed);
            var b = PlaytestPlan.Build("P02", Only(generators: true)).ToDictionary(t => t.Condition, t => t.Seed);
            foreach (var kv in a) Assert.AreNotEqual(kv.Value, b[kv.Key]);
        }

        [Test]
        public void ParticipantNumber_ParsesDigitsOrHashes()
        {
            Assert.AreEqual(7, PlaytestPlan.ParticipantNumber("P07"));
            Assert.AreEqual(12, PlaytestPlan.ParticipantNumber("p12"));
            int h = PlaytestPlan.ParticipantNumber("Ana");
            Assert.Greater(h, 0);
            Assert.AreEqual(h, PlaytestPlan.ParticipantNumber("ana"));
        }

        [Test]
        public void Session_GoesThroughEveryMazeAndBothQuestionnaires()
        {
            var s = new PlaytestSession("P01", new PlaytestOptions { Levels = false, Adaptive = false });
            int n = s.Trials.Count;
            Assert.AreEqual(5, n);
            for (int i = 0; i < n; i++)
            {
                Assert.AreEqual(PlaytestPhase.Playing, s.Phase);
                var run = new PlayerRunStats { Completed = true, Moves = 12, OptimalSteps = 10, Doors = i == 0 ? 1 : 0 };
                s.Tag(run);
                Assert.AreEqual("P01", run.Participant);
                Assert.AreEqual(i + 1, run.Trial);

                s.RunFinished(run);
                Assert.AreEqual(PlaytestPhase.MazeQuestionnaire, s.Phase);
                Assert.IsFalse(s.MazeQuestionnaireComplete);
                for (int q = 0; q < s.MazeAnswers.Length; q++) s.MazeAnswers[q] = 3;
                s.MazeComment = "linha 1,\n\"linha\" 2";
                Assert.IsTrue(s.MazeQuestionnaireComplete);

                string row = s.MazeCsvRow();
                Assert.AreEqual(Columns(PlaytestSession.MazeCsvHeader), Columns(row));
                StringAssert.Contains(run.RunId, row);
                Assert.IsFalse(row.Contains("\n"), "O comentário partiu a linha do CSV");

                Assert.AreEqual(i + 1 < n, s.NextTrial());
            }

            Assert.AreEqual(PlaytestPhase.FinalQuestionnaire, s.Phase);
            Assert.AreEqual(4, s.FavouriteCandidates.Count);
            Assert.IsFalse(s.FinalQuestionnaireComplete);

            for (int i = 0; i < PlaytestQuestions.Final.Length; i++) s.FinalAnswers[i] = 4;
            Assert.IsFalse(s.FinalQuestionnaireComplete, "Falta o labirinto preferido");
            s.FavouriteTrial = s.FavouriteCandidates[2].Index;
            Assert.IsTrue(s.FinalQuestionnaireComplete);

            // viu portas (treino) mas não guardas nem labirintos adaptativos: essas perguntas ficam vazias
            Assert.IsTrue(s.IsApplicable(PlaytestQuestions.Final.First(q => q.Id == PlaytestQuestions.DoorsId)));
            Assert.IsFalse(s.IsApplicable(PlaytestQuestions.Final.First(q => q.Id == PlaytestQuestions.GuardsId)));
            Assert.IsFalse(s.IsApplicable(PlaytestQuestions.Final.First(q => q.Id == PlaytestQuestions.AdaptiveId)));
            Assert.AreEqual(Columns(PlaytestSession.FinalCsvHeader), Columns(s.FinalCsvRow()));
            StringAssert.Contains(s.FavouriteCandidates[2].Condition, s.FinalCsvRow());
        }

        [Test]
        public void Session_AdaptiveTrialsUpdateTheSessionLevel()
        {
            var s = new PlaytestSession("P02", new PlaytestOptions { Practice = false, Generators = false, Levels = false, AdaptiveTrials = 2 });
            float before = s.Adaptive.Level;
            var run = new PlayerRunStats { Completed = false };
            s.Tag(run);
            StringAssert.StartsWith("adaptive:", run.Difficulty);
            s.RunFinished(run);
            Assert.Less(s.Adaptive.Level, before, "Não concluir deve baixar o nível");
            Assert.IsTrue(s.PlayedAdaptive);
        }

        [Test]
        public void Csv_EscapeAndSplitRoundTrip()
        {
            string[] fields = { "a", "b,c", "d\"e", "", "ação" };
            string line = string.Join(",", fields.Select(Csv.Escape));
            CollectionAssert.AreEqual(fields, Csv.Split(line));
        }

        [Test]
        public void PlayerRunStats_HeaderMatchesRowAndUnfinishedRunHasNoEfficiency()
        {
            var unfinished = new PlayerRunStats { Generator = "Randomized Prim", Completed = false, Moves = 34, OptimalSteps = 162 };
            Assert.AreEqual(0f, unfinished.Efficiency);
            Assert.AreEqual(Columns(PlayerRunStats.CsvHeader), Columns(unfinished.ToCsv()));

            var finished = new PlayerRunStats { Completed = true, Moves = 20, OptimalSteps = 10 };
            Assert.AreEqual(0.5f, finished.Efficiency, 1e-6f);
        }
    }
}
