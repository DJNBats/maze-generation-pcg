using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MazePCG.Difficulty;
using MazePCG.Generation;
using MazePCG.Generation.SearchBased;
using MazePCG.Metrics;

namespace MazePCG.Playtesting
{
    // =========================================================================================================
    // Plano da sessão
    // =========================================================================================================

    public enum PlaytestBlock { Practice, Generators, Levels, Adaptive }

    /// <summary>Um labirinto da sessão de teste e a forma de o gerar.</summary>
    public class PlaytestTrial
    {
        /// <summary>Posição na sessão (0 = primeiro).</summary>
        public int Index;

        public PlaytestBlock Block;

        /// <summary>Condição experimental (ex.: <c>gen:Prim</c>, <c>level:Hard</c>, <c>adaptive</c>).</summary>
        public string Condition;

        public GeneratorType Generator;
        public FitnessType Fitness = FitnessType.Engagement;
        public int Size = 20;
        public int Seed;
        public float Braid;
        public ExitPlacement Placement = ExitPlacement.OppositeCorners;
        public int Doors;
        public int Guards;

        /// <summary>Perfil de dificuldade fixo (bloco de níveis); null nos outros blocos.</summary>
        public DifficultyLevel? Level;

        /// <summary>O perfil vem da dificuldade adaptativa da sessão.</summary>
        public bool Adaptive;

        public bool IsPractice => Block == PlaytestBlock.Practice;
        public string BlockName => PlaytestPlan.BlockName(Block);
    }

    public class PlaytestOptions
    {
        public bool Practice = true;
        public bool Generators = true;
        public bool Levels = true;
        public bool Adaptive = true;
        public int GeneratorSize = 20;
        public int AdaptiveTrials = 3;

        /// <summary>Limite por labirinto, contado a partir do primeiro movimento (0 = sem limite).</summary>
        public float TimeLimitSeconds = 300f;

        public PlaytestOptions Clone() => (PlaytestOptions)MemberwiseClone();
    }

    /// <summary>
    /// Constrói a sequência de labirintos de um participante (desenho intra-sujeitos):
    /// treino → bloco A (4 geradores, sem portas nem guardas) → bloco B (níveis Fácil/Médio/Difícil) → bloco C (adaptativo).
    /// A ordem dentro dos blocos A e B é contrabalançada com quadrados latinos de Williams, indexados pelo número do
    /// participante, para que os efeitos de aprendizagem e de cansaço não favoreçam sempre a mesma condição.
    /// As seeds dependem do participante: cada condição é vista em labirintos diferentes, o que permite generalizar para
    /// o gerador (e não para um labirinto concreto). Tudo é determinístico: o mesmo ID dá sempre a mesma sessão.
    /// </summary>
    public static class PlaytestPlan
    {
        public const int BaseSeed = 2026;

        public static readonly GeneratorType[] GeneratorConditions =
        {
            GeneratorType.RecursiveBacktracker, GeneratorType.Prim, GeneratorType.RecursiveDivision, GeneratorType.Genetic
        };

        public static readonly DifficultyLevel[] LevelConditions = { DifficultyLevel.Easy, DifficultyLevel.Medium, DifficultyLevel.Hard };

        /// <summary>
        /// Williams 4×4: cada gerador aparece uma vez em cada posição e cada par ordenado (A logo antes de B) aparece uma
        /// vez — equilibra a posição e o efeito de transporte de 1.ª ordem a cada 4 participantes.
        /// </summary>
        public static readonly int[][] GeneratorOrders =
        {
            new[] { 0, 1, 3, 2 }, new[] { 1, 2, 0, 3 }, new[] { 2, 3, 1, 0 }, new[] { 3, 0, 2, 1 }
        };

        /// <summary>Williams para 3 condições (n ímpar ⇒ 6 sequências: um quadrado latino e o seu espelho).</summary>
        public static readonly int[][] LevelOrders =
        {
            new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }
        };

        public static string BlockName(PlaytestBlock block)
        {
            switch (block)
            {
                case PlaytestBlock.Practice: return "practice";
                case PlaytestBlock.Generators: return "generators";
                case PlaytestBlock.Levels: return "levels";
                default: return "adaptive";
            }
        }

        /// <summary>Número do participante a partir do ID ("P07" → 7). Sem dígitos: hash estável (FNV-1a).</summary>
        public static int ParticipantNumber(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return 1;
            var m = Regex.Match(id, @"\d+");
            if (m.Success && int.TryParse(m.Value, out int n) && n > 0) return n;

            uint h = 2166136261;
            foreach (char c in id.Trim().ToUpperInvariant())
            {
                h ^= c;
                h *= 16777619;
            }
            return (int)(h % 1000) + 1;
        }

        public static List<PlaytestTrial> Build(string participantId, PlaytestOptions options)
        {
            var o = options ?? new PlaytestOptions();
            int n = ParticipantNumber(participantId);
            var trials = new List<PlaytestTrial>();

            if (o.Practice)
                trials.Add(new PlaytestTrial
                {
                    Block = PlaytestBlock.Practice, Condition = "practice", Generator = GeneratorType.Kruskal,
                    Size = 10, Seed = BaseSeed + 7, Doors = 1, Guards = 1
                });

            if (o.Generators)
                foreach (int g in GeneratorOrders[(n - 1) % GeneratorOrders.Length])
                    trials.Add(new PlaytestTrial
                    {
                        Block = PlaytestBlock.Generators, Condition = "gen:" + GeneratorConditions[g],
                        Generator = GeneratorConditions[g], Size = o.GeneratorSize, Seed = Seed(n, 1, g)
                    });

            if (o.Levels)
                foreach (int l in LevelOrders[(n - 1) % LevelOrders.Length])
                    trials.Add(new PlaytestTrial
                    {
                        Block = PlaytestBlock.Levels, Condition = "level:" + LevelConditions[l],
                        Generator = GeneratorType.Kruskal, Level = LevelConditions[l], Seed = Seed(n, 2, l)
                    });

            if (o.Adaptive)
                for (int k = 0; k < o.AdaptiveTrials; k++)
                    trials.Add(new PlaytestTrial
                    {
                        Block = PlaytestBlock.Adaptive, Condition = "adaptive",
                        Generator = GeneratorType.Kruskal, Adaptive = true, Seed = Seed(n, 3, k)
                    });

            for (int i = 0; i < trials.Count; i++) trials[i].Index = i;
            return trials;
        }

        private static int Seed(int participant, int block, int k) => unchecked(BaseSeed + participant * 1000 + block * 100 + k);
    }

    // =========================================================================================================
    // Questionários
    // =========================================================================================================

    /// <summary>Pergunta numa escala de Likert de 1 a 5.</summary>
    public class LikertQuestion
    {
        public readonly string Id;
        public readonly string Text;
        public readonly string Low;
        public readonly string High;

        public LikertQuestion(string id, string text, string low, string high)
        {
            Id = id;
            Text = text;
            Low = low;
            High = high;
        }
    }

    /// <summary>
    /// Questionários (secção 9 do enunciado): perceção da dificuldade, satisfação e envolvimento depois de cada labirinto;
    /// experiência prévia e opinião sobre as mecânicas no fim da sessão.
    /// </summary>
    public static class PlaytestQuestions
    {
        public const int Points = 5;
        public const string DoorsId = "doors_keys";
        public const string GuardsId = "guards";
        public const string AdaptiveId = "adaptive_fit";

        public static readonly LikertQuestion[] PerMaze =
        {
            new LikertQuestion("difficulty", "Quão difícil foi este labirinto?", "muito fácil", "muito difícil"),
            new LikertQuestion("enjoyment", "Quanto gostaste de jogar este labirinto?", "nada", "muito"),
            new LikertQuestion("lost", "Quão perdido(a) te sentiste?", "nada", "completamente"),
            new LikertQuestion("frustration", "Quão frustrante foi?", "nada", "muito"),
            new LikertQuestion("replay", "Gostavas de jogar outro labirinto como este?", "de todo", "sem dúvida")
        };

        public static readonly LikertQuestion[] Final =
        {
            new LikertQuestion("games_experience", "Com que frequência jogas videojogos?", "nunca", "todos os dias"),
            new LikertQuestion("puzzle_experience", "Que experiência tens com labirintos ou jogos de puzzle?", "nenhuma", "muita"),
            new LikertQuestion(DoorsId, "As portas e chaves tornaram os labirintos mais interessantes.", "discordo totalmente", "concordo totalmente"),
            new LikertQuestion(GuardsId, "Os guardas tornaram os labirintos mais interessantes.", "discordo totalmente", "concordo totalmente"),
            new LikertQuestion(AdaptiveId, "Nos últimos labirintos, a dificuldade ajustou-se bem ao meu desempenho.", "discordo totalmente", "concordo totalmente"),
            new LikertQuestion("overall", "No geral, gostei da experiência.", "discordo totalmente", "concordo totalmente")
        };
    }

    // =========================================================================================================
    // Sessão
    // =========================================================================================================

    public enum PlaytestPhase { Playing, MazeQuestionnaire, FinalQuestionnaire, Done }

    /// <summary>
    /// Estado de uma sessão de teste com um participante (R12): labirinto atual, respostas e dificuldade adaptativa.
    /// Não depende do Unity; a interface está em <c>MazeApp.Playtest.cs</c>.
    /// </summary>
    public class PlaytestSession
    {
        public readonly string Participant;
        public readonly string SessionId;
        public readonly PlaytestOptions Options;
        public readonly List<PlaytestTrial> Trials;
        public readonly AdaptiveDifficulty Adaptive = new AdaptiveDifficulty();

        public readonly int[] MazeAnswers = new int[PlaytestQuestions.PerMaze.Length];
        public string MazeComment = "";
        public readonly int[] FinalAnswers = new int[PlaytestQuestions.Final.Length];
        public string FinalComment = "";

        /// <summary>Índice (em <see cref="Trials"/>) do labirinto preferido do bloco de geradores; -1 = sem resposta.</summary>
        public int FavouriteTrial = -1;

        public int Current { get; private set; }
        public PlaytestPhase Phase { get; private set; }
        public PlayerRunStats LastRun { get; private set; }
        public int RunsRecorded { get; private set; }
        public bool SawDoors { get; private set; }
        public bool SawGuards { get; private set; }
        public bool PlayedAdaptive { get; private set; }

        public PlaytestSession(string participant, PlaytestOptions options)
        {
            Participant = string.IsNullOrWhiteSpace(participant) ? "P?" : participant.Trim();
            Options = (options ?? new PlaytestOptions()).Clone();
            SessionId = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            Trials = PlaytestPlan.Build(Participant, Options);
            Phase = Trials.Count > 0 ? PlaytestPhase.Playing : PlaytestPhase.FinalQuestionnaire;
        }

        public PlaytestTrial Trial => Current < Trials.Count ? Trials[Current] : null;

        public bool HasNextTrial => Current + 1 < Trials.Count;

        /// <summary>Preenche os campos da sessão no registo da tentativa que vai começar.</summary>
        public void Tag(PlayerRunStats stats)
        {
            var t = Trial;
            if (t == null || stats == null) return;
            stats.Participant = Participant;
            stats.Block = t.BlockName;
            stats.Trial = t.Index + 1;
            stats.Condition = t.Condition;
            stats.Difficulty = t.Adaptive ? "adaptive:" + Adaptive.Level.ToString("0.00", CultureInfo.InvariantCulture)
                : t.Level.HasValue ? t.Level.Value.ToString()
                : "custom";
        }

        /// <summary>A tentativa terminou (saída, desistência, guarda ou tempo): segue-se o questionário do labirinto.</summary>
        public void RunFinished(PlayerRunStats stats)
        {
            if (Phase != PlaytestPhase.Playing || stats == null) return;
            LastRun = stats;
            RunsRecorded++;
            if (stats.Doors > 0) SawDoors = true;
            if (stats.Guards > 0) SawGuards = true;
            if (Trial != null && Trial.Adaptive)
            {
                PlayedAdaptive = true;
                Adaptive.RecordResult(stats);
            }

            Array.Clear(MazeAnswers, 0, MazeAnswers.Length);
            MazeComment = "";
            Phase = PlaytestPhase.MazeQuestionnaire;
        }

        public bool MazeQuestionnaireComplete => MazeAnswers.All(a => a >= 1 && a <= PlaytestQuestions.Points);

        /// <summary>Passa ao labirinto seguinte; depois do último, ao questionário final. Devolve true se há labirinto.</summary>
        public bool NextTrial()
        {
            if (Phase != PlaytestPhase.MazeQuestionnaire) return Phase == PlaytestPhase.Playing;
            Current++;
            Phase = Current < Trials.Count ? PlaytestPhase.Playing : PlaytestPhase.FinalQuestionnaire;
            return Phase == PlaytestPhase.Playing;
        }

        /// <summary>O investigador termina a sessão antes do fim: passa diretamente ao questionário final.</summary>
        public void SkipToFinal() => Phase = PlaytestPhase.FinalQuestionnaire;

        public void Finish() => Phase = PlaytestPhase.Done;

        /// <summary>As perguntas sobre portas, guardas e adaptação só se fazem se o participante as viu.</summary>
        public bool IsApplicable(LikertQuestion q)
        {
            switch (q.Id)
            {
                case PlaytestQuestions.DoorsId: return SawDoors;
                case PlaytestQuestions.GuardsId: return SawGuards;
                case PlaytestQuestions.AdaptiveId: return PlayedAdaptive;
                default: return true;
            }
        }

        /// <summary>Labirintos do bloco de geradores já jogados (candidatos a preferido).</summary>
        public List<PlaytestTrial> FavouriteCandidates =>
            Trials.Where(t => t.Block == PlaytestBlock.Generators && t.Index < Current).ToList();

        public bool FinalQuestionnaireComplete
        {
            get
            {
                for (int i = 0; i < PlaytestQuestions.Final.Length; i++)
                    if (IsApplicable(PlaytestQuestions.Final[i]) && (FinalAnswers[i] < 1 || FinalAnswers[i] > PlaytestQuestions.Points))
                        return false;
                return FavouriteCandidates.Count == 0 || FavouriteTrial >= 0;
            }
        }

        // ---------- CSV ----------

        public static string MazeCsvHeader =>
            "timestamp,session_id,participant,block,trial,condition,run_id," +
            string.Join(",", PlaytestQuestions.PerMaze.Select(q => "q_" + q.Id)) + ",comment";

        public string MazeCsvRow()
        {
            var t = Trial;
            var fields = new List<string>
            {
                Csv.Timestamp(), SessionId, Csv.Escape(Participant), t?.BlockName ?? "", t != null ? Csv.Num(t.Index + 1) : "",
                Csv.Escape(t?.Condition), LastRun?.RunId ?? ""
            };
            fields.AddRange(MazeAnswers.Select(Csv.Answer));
            fields.Add(Csv.Escape(Csv.SingleLine(MazeComment)));
            return string.Join(",", fields);
        }

        public static string FinalCsvHeader =>
            "timestamp,session_id,participant,runs_recorded," +
            string.Join(",", PlaytestQuestions.Final.Select(q => "q_" + q.Id)) + ",favourite_trial,favourite_condition,comment";

        public string FinalCsvRow()
        {
            var favourite = FavouriteTrial >= 0 && FavouriteTrial < Trials.Count ? Trials[FavouriteTrial] : null;
            var fields = new List<string> { Csv.Timestamp(), SessionId, Csv.Escape(Participant), Csv.Num(RunsRecorded) };
            for (int i = 0; i < PlaytestQuestions.Final.Length; i++)
                fields.Add(IsApplicable(PlaytestQuestions.Final[i]) ? Csv.Answer(FinalAnswers[i]) : "");
            fields.Add(favourite != null ? Csv.Num(favourite.Index + 1) : "");
            fields.Add(Csv.Escape(favourite?.Condition));
            fields.Add(Csv.Escape(Csv.SingleLine(FinalComment)));
            return string.Join(",", fields);
        }
    }

    /// <summary>Ficheiros dos testes com jogadores (em <c>Experiments/playtests/</c>).</summary>
    public static class PlaytestFiles
    {
        public const string Runs = "playtests.csv";
        public const string Questionnaire = "questionnaire.csv";
        public const string Participants = "participants.csv";

        /// <summary>Próximo ID livre ("P01", "P02", …), procurando os IDs já usados nos três ficheiros.</summary>
        public static string NextParticipantId(string dir)
        {
            int max = 0;
            foreach (var name in new[] { Runs, Questionnaire, Participants })
            {
                string path = Path.Combine(dir ?? "", name);
                if (!File.Exists(path)) continue;
                try
                {
                    using (var r = new StreamReader(path))
                    {
                        string header = r.ReadLine();
                        if (header == null) continue;
                        int col = Csv.Split(header).IndexOf("participant");
                        if (col < 0) continue;
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            var f = Csv.Split(line);
                            if (col >= f.Count) continue;
                            var m = Regex.Match(f[col], @"^[Pp](\d+)$");
                            if (m.Success && int.TryParse(m.Groups[1].Value, out int n)) max = Math.Max(max, n);
                        }
                    }
                }
                catch (IOException)
                {
                    // ficheiro aberto noutro programa (ex.: Excel): ignora
                }
            }
            return $"P{max + 1:00}";
        }
    }
}
