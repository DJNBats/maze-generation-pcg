using System;
using System.Collections.Generic;
using MazePCG.Core;
using MazePCG.Metrics;
using Random = System.Random;

namespace MazePCG.Generation.SearchBased
{
    [Serializable]
    public class GeneticConfig
    {
        public int PopulationSize = 40;
        public int Generations = 80;
        public int TournamentSize = 3;
        public float CrossoverRate = 0.9f;

        /// <summary>Probabilidade de mutação por gene.</summary>
        public float MutationRate = 0.02f;

        /// <summary>Desvio-padrão da mutação gaussiana.</summary>
        public float MutationSigma = 0.25f;

        public int EliteCount = 2;

        /// <summary>Paredes fora da árvore com peso abaixo deste valor também são abertas (criam ciclos).</summary>
        public float LoopThreshold = 0.03f;

        /// <summary>Paragem antecipada: gerações seguidas sem melhoria do melhor indivíduo.</summary>
        public int Patience = 30;

        public GeneticConfig Clone() => (GeneticConfig)MemberwiseClone();
    }

    /// <summary>Evolução da última execução (para os gráficos de convergência).</summary>
    public class GeneticRunStats
    {
        public readonly List<double> BestPerGeneration = new List<double>();
        public readonly List<double> AveragePerGeneration = new List<double>();
        public int Evaluations;
        public int GenerationsRun;
        public double BestFitness;
    }

    /// <summary>
    /// PCG baseado em pesquisa: Algoritmo Genético.
    ///
    /// Representação (indireta): o genoma é um vetor de pesos reais em [0,1], um por parede interna.
    /// Descodificação: Kruskal pelos pesos (árvore de cobertura mínima) → labirinto perfeito; depois, as paredes que
    /// ficaram fechadas mas têm peso &lt; LoopThreshold também são abertas, criando ciclos.
    /// Vantagens: TODO o genoma descodifica num labirinto válido e totalmente ligado (R03 garantido pela
    /// representação, sem reparação nem penalizações), e os operadores genéticos continuam a fazer sentido.
    ///
    /// Operadores: seleção por torneio, crossover de dois pontos (preserva blocos de linhas vizinhas),
    /// mutação gaussiana por gene e elitismo.
    /// </summary>
    public sealed class GeneticMazeGenerator : IMazeGenerator
    {
        public readonly GeneticConfig Config;
        public readonly IMazeFitness Fitness;

        /// <summary>Chamado no fim de cada geração com (geração, melhor fitness). Pode ser chamado fora da main thread.</summary>
        public Action<int, double> OnGeneration;

        public GeneticRunStats LastRun { get; private set; }
        public MazeMetrics LastBestMetrics { get; private set; }

        public GeneticMazeGenerator(IMazeFitness fitness, GeneticConfig config = null)
        {
            Fitness = fitness ?? throw new ArgumentNullException(nameof(fitness));
            Config = config ?? new GeneticConfig();
        }

        public string Name => $"Genetic [{Fitness.Name}]";
        public string Family => "Search-based";

        public MazeGrid Generate(int width, int height, int seed)
        {
            var cfg = Config;
            var rng = new Random(seed);
            var decoder = new Decoder(width, height, cfg.LoopThreshold);
            int genes = decoder.GeneCount;
            int popSize = Math.Max(2, cfg.PopulationSize);
            int elite = Math.Min(cfg.EliteCount, popSize);

            var population = new float[popSize][];
            var fitness = new double[popSize];
            for (int i = 0; i < popSize; i++)
            {
                population[i] = new float[genes];
                for (int g = 0; g < genes; g++) population[i][g] = (float)rng.NextDouble();
            }

            var stats = new GeneticRunStats();
            for (int i = 0; i < popSize; i++) fitness[i] = Evaluate(decoder, population[i], stats);

            var order = new int[popSize];
            double bestEver = double.MinValue;
            float[] bestGenome = null;
            int stale = 0;

            for (int gen = 0; gen < cfg.Generations; gen++)
            {
                SortByFitness(fitness, order);
                RecordGeneration(fitness, order, stats);
                OnGeneration?.Invoke(gen, fitness[order[0]]);

                if (fitness[order[0]] > bestEver + 1e-9)
                {
                    bestEver = fitness[order[0]];
                    bestGenome = (float[])population[order[0]].Clone();
                    stale = 0;
                }
                else if (++stale >= cfg.Patience) break;

                var next = new float[popSize][];
                for (int e = 0; e < elite; e++) next[e] = (float[])population[order[e]].Clone();

                for (int i = elite; i < popSize; i++)
                {
                    var p1 = population[Tournament(fitness, rng, cfg.TournamentSize)];
                    var p2 = population[Tournament(fitness, rng, cfg.TournamentSize)];
                    var child = rng.NextDouble() < cfg.CrossoverRate ? TwoPointCrossover(p1, p2, rng) : (float[])p1.Clone();
                    Mutate(child, rng, cfg.MutationRate, cfg.MutationSigma);
                    next[i] = child;
                }

                var nextFitness = new double[popSize];
                for (int i = 0; i < popSize; i++)
                    nextFitness[i] = i < elite ? fitness[order[i]] : Evaluate(decoder, next[i], stats);
                population = next;
                fitness = nextFitness;
                stats.GenerationsRun = gen + 1;
            }

            // avaliação final (a última geração pode ter produzido um indivíduo melhor)
            SortByFitness(fitness, order);
            if (bestGenome == null || fitness[order[0]] > bestEver)
            {
                bestEver = fitness[order[0]];
                bestGenome = population[order[0]];
            }

            var best = decoder.Decode(bestGenome);
            stats.BestFitness = bestEver;
            LastRun = stats;
            LastBestMetrics = MazeMetrics.Compute(best);
            return best;
        }

        private double Evaluate(Decoder decoder, float[] genome, GeneticRunStats stats)
        {
            stats.Evaluations++;
            var maze = decoder.Decode(genome);
            return Fitness.Evaluate(MazeMetrics.Compute(maze));
        }

        private static void SortByFitness(double[] fitness, int[] order)
        {
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int c = fitness[b].CompareTo(fitness[a]);
                return c != 0 ? c : a.CompareTo(b);
            });
        }

        private static void RecordGeneration(double[] fitness, int[] order, GeneticRunStats stats)
        {
            double sum = 0;
            foreach (var f in fitness) sum += f;
            stats.BestPerGeneration.Add(fitness[order[0]]);
            stats.AveragePerGeneration.Add(sum / fitness.Length);
        }

        private static int Tournament(double[] fitness, Random rng, int size)
        {
            int best = rng.Next(fitness.Length);
            for (int k = 1; k < size; k++)
            {
                int c = rng.Next(fitness.Length);
                if (fitness[c] > fitness[best]) best = c;
            }
            return best;
        }

        private static float[] TwoPointCrossover(float[] a, float[] b, Random rng)
        {
            int n = a.Length;
            int i = rng.Next(n), j = rng.Next(n);
            if (i > j) (i, j) = (j, i);
            var child = (float[])a.Clone();
            Array.Copy(b, i, child, i, j - i);
            return child;
        }

        private static void Mutate(float[] genome, Random rng, float rate, float sigma)
        {
            for (int g = 0; g < genome.Length; g++)
            {
                if (rng.NextDouble() >= rate) continue;
                float v = genome[g] + (float)(rng.NextGaussian() * sigma);
                genome[g] = v < 0f ? 0f : (v > 1f ? 1f : v);
            }
        }

        /// <summary>Descodificador genoma → labirinto (reutiliza buffers entre avaliações).</summary>
        private sealed class Decoder
        {
            private readonly int width, height;
            private readonly float loopThreshold;
            private readonly List<Edge> edges;
            private readonly int[] edgeA, edgeB;
            private readonly float[] keys;
            private readonly int[] order;
            private readonly UnionFind sets;

            public Decoder(int width, int height, float loopThreshold)
            {
                this.width = width;
                this.height = height;
                this.loopThreshold = loopThreshold;
                var template = new MazeGrid(width, height);
                edges = template.InternalEdges();
                edgeA = new int[edges.Count];
                edgeB = new int[edges.Count];
                for (int i = 0; i < edges.Count; i++)
                {
                    edgeA[i] = template.Index(edges[i].A);
                    edgeB[i] = template.Index(edges[i].B);
                }
                keys = new float[edges.Count];
                order = new int[edges.Count];
                sets = new UnionFind(template.CellCount);
            }

            public int GeneCount => edges.Count;

            public MazeGrid Decode(float[] genome)
            {
                var maze = new MazeGrid(width, height);
                Array.Copy(genome, keys, keys.Length);
                for (int i = 0; i < order.Length; i++) order[i] = i;
                Array.Sort(keys, order);
                sets.Reset();

                foreach (int e in order)
                {
                    if (sets.Union(edgeA[e], edgeB[e]) || genome[e] < loopThreshold)
                        maze.Carve(edges[e].A, edges[e].B);
                }
                return maze;
            }
        }
    }
}
