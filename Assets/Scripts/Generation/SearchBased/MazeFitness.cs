using System;
using MazePCG.Difficulty;
using MazePCG.Metrics;

namespace MazePCG.Generation.SearchBased
{
    /// <summary>Função de avaliação usada pela pesquisa (R07). Valores mais altos = labirinto melhor; intervalo [0,1].</summary>
    public interface IMazeFitness
    {
        string Name { get; }
        double Evaluate(MazeMetrics m);
    }

    public enum FitnessType
    {
        SolutionLength,
        Complexity,
        Engagement,
        TargetDifficulty
    }

    public static class FitnessFactory
    {
        public static IMazeFitness Create(FitnessType type, DifficultyProfile target = null)
        {
            switch (type)
            {
                case FitnessType.SolutionLength: return new SolutionLengthFitness();
                case FitnessType.Complexity: return new ComplexityFitness();
                case FitnessType.Engagement: return new EngagementFitness();
                default: return new TargetDifficultyFitness(target ?? DifficultyPresets.Get(DifficultyLevel.Hard));
            }
        }
    }

    /// <summary>
    /// F1 — maximizar o comprimento do caminho de solução (fração de células percorridas).
    /// Tende a produzir uma "serpente": solução muito longa, mas poucas decisões e poucos becos (pouco interessante).
    /// </summary>
    public sealed class SolutionLengthFitness : IMazeFitness
    {
        public string Name => "SolutionLength";

        public double Evaluate(MazeMetrics m) => m.Solvable ? m.SolutionRatio : 0.0;
    }

    /// <summary>
    /// F2 — complexidade estrutural: solução longa + muitos becos sem saída + muitas decisões no caminho.
    /// </summary>
    public sealed class ComplexityFitness : IMazeFitness
    {
        public string Name => "Complexity";

        public double Evaluate(MazeMetrics m)
        {
            if (!m.Solvable) return 0.0;
            return 0.4 * MazeMetrics.Clamp01(m.SolutionRatio / 0.5f)
                 + 0.3 * MazeMetrics.Clamp01(m.DeadEndRatio / 0.3f)
                 + 0.3 * MazeMetrics.Clamp01(m.DecisionDensity / 0.4f);
        }
    }

    /// <summary>
    /// F3 — "engagement" da navegação espacial: recompensa decisões frequentes, armadilhas profundas (ramos sem saída
    /// longos que obrigam a voltar atrás), viragens frequentes e uma solução de comprimento razoável;
    /// penaliza corredores longos e retos.
    /// </summary>
    public sealed class EngagementFitness : IMazeFitness
    {
        public string Name => "Engagement";

        public double Evaluate(MazeMetrics m)
        {
            if (!m.Solvable) return 0.0;
            return 0.35 * MazeMetrics.Clamp01(m.DecisionDensity / 0.4f)
                 + 0.25 * MazeMetrics.Clamp01(m.MeanDeadEndDepth / 6f)
                 + 0.25 * MazeMetrics.Clamp01(m.TurnRatio / 0.7f)
                 + 0.15 * MazeMetrics.Clamp01(m.SolutionRatio / 0.4f);
        }
    }

    /// <summary>
    /// F4 — aproximar um perfil-alvo de dificuldade (usado nos níveis de dificuldade, R11).
    /// fitness = 1 − erro médio ponderado normalizado entre as métricas e os alvos do perfil.
    /// </summary>
    public sealed class TargetDifficultyFitness : IMazeFitness
    {
        private readonly DifficultyProfile target;

        public TargetDifficultyFitness(DifficultyProfile target)
        {
            this.target = target;
        }

        public string Name => $"Target({target.Name})";

        public double Evaluate(MazeMetrics m)
        {
            if (!m.Solvable) return 0.0;
            double err =
                0.35 * Err(m.SolutionRatio, target.TargetSolutionRatio, 0.5) +
                0.25 * Err(m.DeadEndRatio, target.TargetDeadEndRatio, 0.3) +
                0.25 * Err(m.DecisionDensity, target.TargetDecisionDensity, 0.4) +
                0.15 * Err(m.LoopRatio, target.TargetLoopRatio, 0.1);
            return 1.0 - err;
        }

        private static double Err(double value, double target, double scale) => Math.Min(1.0, Math.Abs(value - target) / scale);
    }
}
