using MazePCG.Core;
using MazePCG.Generation.SearchBased;

namespace MazePCG.Generation
{
    public enum GeneratorType
    {
        RecursiveBacktracker,
        Prim,
        Kruskal,
        RecursiveDivision,
        Genetic
    }

    public static class GeneratorFactory
    {
        public static readonly GeneratorType[] All =
        {
            GeneratorType.RecursiveBacktracker, GeneratorType.Prim, GeneratorType.Kruskal,
            GeneratorType.RecursiveDivision, GeneratorType.Genetic
        };

        public static IMazeGenerator Create(GeneratorType type, IMazeFitness fitness = null, GeneticConfig config = null)
        {
            switch (type)
            {
                case GeneratorType.RecursiveBacktracker: return new RecursiveBacktrackerGenerator();
                case GeneratorType.Prim: return new PrimGenerator();
                case GeneratorType.Kruskal: return new KruskalGenerator();
                case GeneratorType.RecursiveDivision: return new RecursiveDivisionGenerator();
                default: return new GeneticMazeGenerator(fitness ?? new ComplexityFitness(), config);
            }
        }
    }
}
