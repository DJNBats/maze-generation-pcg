using System;
using MazePCG.Core;
using MazePCG.Generation;
using MazePCG.Generation.SearchBased;
using MazePCG.Metrics;
using MazePCG.Npcs;
using MazePCG.Puzzles;
using Random = System.Random;

namespace MazePCG.Difficulty
{
    public enum DifficultyLevel
    {
        Easy,
        Medium,
        Hard,
        Expert
    }

    /// <summary>
    /// Parâmetros de um nível de dificuldade (secção 6 do enunciado): dimensão, caminhos alternativos (braiding),
    /// colocação da saída, valores-alvo das métricas (usados pela fitness do GA) e intervalo aceitável da
    /// pontuação de dificuldade.
    /// </summary>
    [Serializable]
    public class DifficultyProfile
    {
        public string Name;
        public int Width;
        public int Height;

        /// <summary>Fração de becos sem saída removidos (cria caminhos alternativos → mais fácil).</summary>
        public float BraidFraction;

        public ExitPlacement ExitPlacement;

        /// <summary>Número de portas trancadas (cada uma com a sua chave) — R09.</summary>
        public int Doors;

        /// <summary>Número de guardas (NPCs) — R10.</summary>
        public int Guards;

        public float TargetSolutionRatio;
        public float TargetDeadEndRatio;
        public float TargetDecisionDensity;
        public float TargetLoopRatio;

        public float MinScore;
        public float MaxScore;

        public DifficultyProfile Clone() => (DifficultyProfile)MemberwiseClone();
    }

    public static class DifficultyPresets
    {
        // Valores iniciais: devem ser afinados com os resultados das experiências e dos testes com jogadores.
        private static readonly DifficultyProfile[] Presets =
        {
            new DifficultyProfile
            {
                Name = "Easy", Doors = 0, Guards = 0,Width = 10, Height = 10, BraidFraction = 0.6f, ExitPlacement = ExitPlacement.OppositeCorners,
                TargetSolutionRatio = 0.20f, TargetDeadEndRatio = 0.05f, TargetDecisionDensity = 0.15f, TargetLoopRatio = 0.08f,
                MinScore = 0.00f, MaxScore = 0.38f
            },
            new DifficultyProfile
            {
                Name = "Medium", Doors = 1, Guards = 1,Width = 20, Height = 20, BraidFraction = 0.25f, ExitPlacement = ExitPlacement.OppositeCorners,
                TargetSolutionRatio = 0.20f, TargetDeadEndRatio = 0.15f, TargetDecisionDensity = 0.25f, TargetLoopRatio = 0.03f,
                MinScore = 0.38f, MaxScore = 0.55f
            },
            new DifficultyProfile
            {
                Name = "Hard", Doors = 2, Guards = 2,Width = 30, Height = 30, BraidFraction = 0f, ExitPlacement = ExitPlacement.FarthestFromStart,
                TargetSolutionRatio = 0.30f, TargetDeadEndRatio = 0.25f, TargetDecisionDensity = 0.35f, TargetLoopRatio = 0f,
                MinScore = 0.55f, MaxScore = 0.72f
            },
            new DifficultyProfile
            {
                Name = "Expert", Doors = 3, Guards = 3,Width = 40, Height = 40, BraidFraction = 0f, ExitPlacement = ExitPlacement.LongestPath,
                TargetSolutionRatio = 0.40f, TargetDeadEndRatio = 0.30f, TargetDecisionDensity = 0.40f, TargetLoopRatio = 0f,
                MinScore = 0.72f, MaxScore = 1.00f
            }
        };

        public static DifficultyProfile Get(DifficultyLevel level) => Presets[(int)level].Clone();

        /// <summary>Perfil contínuo para t ∈ [0,1] (0 = Easy, 1 = Expert). Usado pela dificuldade adaptativa.</summary>
        public static DifficultyProfile Interpolate(float t)
        {
            t = MazeMetrics.Clamp01(t);
            float scaled = t * (Presets.Length - 1);
            int i = Math.Min((int)scaled, Presets.Length - 2);
            float f = scaled - i;
            var a = Presets[i];
            var b = Presets[i + 1];

            float L(float x, float y) => x + (y - x) * f;
            int size = (int)Math.Round(L(a.Width, b.Width));
            return new DifficultyProfile
            {
                Name = $"Adaptive({t:0.00})",
                Width = size,
                Height = size,
                BraidFraction = L(a.BraidFraction, b.BraidFraction),
                ExitPlacement = f < 0.5f ? a.ExitPlacement : b.ExitPlacement,
                Doors = (int)Math.Round(L(a.Doors, b.Doors)),
                Guards = (int)Math.Round(L(a.Guards, b.Guards)),
                TargetSolutionRatio = L(a.TargetSolutionRatio, b.TargetSolutionRatio),
                TargetDeadEndRatio = L(a.TargetDeadEndRatio, b.TargetDeadEndRatio),
                TargetDecisionDensity = L(a.TargetDecisionDensity, b.TargetDecisionDensity),
                TargetLoopRatio = L(a.TargetLoopRatio, b.TargetLoopRatio),
                MinScore = L(a.MinScore, b.MinScore),
                MaxScore = L(a.MaxScore, b.MaxScore)
            };
        }
    }

    public class DifficultyResult
    {
        public MazeGrid Maze;
        public MazeMetrics Metrics;
        public LockKeyLayout Locks = new LockKeyLayout();
        public GuardLayout Guards = new GuardLayout();
        public DifficultyProfile Profile;
        public int Attempts;
        public int SeedUsed;
        public bool WithinRange;
    }

    /// <summary>
    /// Gera um labirinto para um perfil de dificuldade.
    /// Construtivos: gerar → braiding → colocar entrada/saída → testar a pontuação ("generate-and-test").
    /// Genético: a própria fitness procura o perfil-alvo (<see cref="TargetDifficultyFitness"/>).
    /// </summary>
    public static class DifficultyMazeFactory
    {
        public static DifficultyResult Generate(DifficultyProfile profile, GeneratorType type, int seed,
            int maxAttempts = 10, GeneticConfig gaConfig = null)
        {
            DifficultyResult best = null;
            float bestDistance = float.MaxValue;
            int attempts = type == GeneratorType.Genetic ? Math.Min(2, maxAttempts) : maxAttempts;

            for (int a = 0; a < attempts; a++)
            {
                int s = unchecked(seed + a * 7919);
                MazeGrid maze;
                if (type == GeneratorType.Genetic)
                {
                    var ga = new GeneticMazeGenerator(new TargetDifficultyFitness(profile), gaConfig);
                    maze = ga.Generate(profile.Width, profile.Height, s);
                    MazePostProcessing.PlaceStartExit(maze, ExitPlacement.OppositeCorners, new Random(s));
                }
                else
                {
                    maze = GeneratorFactory.Create(type).Generate(profile.Width, profile.Height, s);
                    var rng = new Random(unchecked(s * 31 + 17));
                    MazePostProcessing.Braid(maze, rng, profile.BraidFraction);
                    MazePostProcessing.PlaceStartExit(maze, profile.ExitPlacement, rng);
                }

                var metrics = MazeMetrics.Compute(maze);
                float score = metrics.DifficultyScore;
                float distance = score < profile.MinScore ? profile.MinScore - score
                    : score > profile.MaxScore ? score - profile.MaxScore : 0f;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = new DifficultyResult
                    {
                        Maze = maze, Metrics = metrics, Profile = profile, SeedUsed = s, WithinRange = distance <= 0f
                    };
                }
                if (best != null) best.Attempts = a + 1;
                if (distance <= 0f) break;
            }

            if (best != null && profile.Doors > 0)
                best.Locks = LockKeyGenerator.Place(best.Maze, profile.Doors, best.SeedUsed);
            if (best != null && profile.Guards > 0)
                best.Guards = GuardPlacer.Place(best.Maze, profile.Guards, best.SeedUsed, best.Locks);
            return best;
        }
    }

    /// <summary>
    /// Dificuldade adaptativa (R11): ajusta um nível contínuo t ∈ [0,1] em função do desempenho do jogador
    /// (eficiência do percurso e tempo por passo ótimo).
    /// </summary>
    [Serializable]
    public class AdaptiveDifficulty
    {
        public float Level = 0.25f;
        public float Step = 0.12f;

        /// <summary>Segundos por passo ótimo abaixo dos quais o jogador é considerado rápido.</summary>
        public float FastSecondsPerStep = 0.45f;

        public float SlowSecondsPerStep = 1.2f;

        public DifficultyProfile CurrentProfile() => DifficultyPresets.Interpolate(Level);

        /// <summary>Atualiza o nível e devolve a variação aplicada.</summary>
        public float RecordResult(PlayerRunStats run)
        {
            float delta;
            if (!run.Completed)
            {
                delta = -Step;
            }
            else
            {
                float secondsPerStep = run.OptimalSteps > 0 ? run.TimeSeconds / run.OptimalSteps : 1f;
                bool efficient = run.Efficiency >= 0.7f;
                bool fast = secondsPerStep <= FastSecondsPerStep;
                bool struggling = run.Efficiency < 0.4f || secondsPerStep >= SlowSecondsPerStep;

                if (efficient && fast) delta = Step;
                else if (struggling) delta = -Step;
                else if (efficient) delta = Step * 0.5f;
                else delta = 0f;
            }

            Level = MazeMetrics.Clamp01(Level + delta);
            return delta;
        }
    }
}
