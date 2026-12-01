using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MazePCG.Core;
using MazePCG.Generation;
using MazePCG.Generation.SearchBased;
using MazePCG.Metrics;
using MazePCG.Npcs;
using MazePCG.Puzzles;
using MazePCG.Solving;

namespace MazePCG.Experiments
{
    [Serializable]
    public class ExperimentConfig
    {
        public List<GeneratorType> Generators = new List<GeneratorType>(GeneratorFactory.All);

        /// <summary>Funções de fitness a testar com o GA (cada uma conta como um "algoritmo" nas tabelas).</summary>
        public List<FitnessType> GeneticFitness = new List<FitnessType> { FitnessType.Complexity, FitnessType.SolutionLength, FitnessType.Engagement };

        public List<SolverType> Solvers = new List<SolverType>(SolverFactory.All);
        public int[] Sizes = { 10, 20, 30 };
        public int SeedsPerConfig = 30;
        public int BaseSeed = 1000;
        public GeneticConfig Genetic = new GeneticConfig();
        public string OutputDirectory = "Experiments/results";

        /// <summary>Portas colocadas em cada labirinto para a experiência de portas e chaves (0 = desligada).</summary>
        public int LockKeyDoors = 2;

        public KeyPlacementStrategy KeyPlacement = KeyPlacementStrategy.MaxDetour;

        /// <summary>Guardas por labirinto na experiência de NPCs (0 = desligada) — R10.</summary>
        public int NpcGuards = 2;

        /// <summary>Passos do jogador-robô por cada passo dos guardas.</summary>
        public int NpcPlayerSpeedRatio = 2;
    }

    /// <summary>
    /// Executa as experiências da secção 8 do enunciado (R06): para cada algoritmo × dimensão gera N labirintos com
    /// seeds diferentes, mede o tempo de geração e as métricas estruturais, resolve cada um com todos os solvers e
    /// calcula a diversidade. Escreve CSVs (formato invariante, ponto decimal) para análise em Python/Excel.
    ///
    /// <see cref="Run"/> é um iterador: cada passo gera um labirinto, o que permite correr num coroutine do Unity
    /// ou numa janela do Editor com barra de progresso sem bloquear.
    /// </summary>
    public class ExperimentRunner
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public readonly ExperimentConfig Config;
        public float Progress { get; private set; }
        public string Status { get; private set; } = "";
        public readonly List<string> WrittenFiles = new List<string>();

        private readonly StringBuilder generationCsv = new StringBuilder();
        private readonly StringBuilder solvingCsv = new StringBuilder();
        private readonly StringBuilder convergenceCsv = new StringBuilder();
        private readonly StringBuilder diversityCsv = new StringBuilder();
        private readonly StringBuilder lockKeyCsv = new StringBuilder();
        private readonly StringBuilder npcCsv = new StringBuilder();

        private readonly Dictionary<string, List<double>> genSamples = new Dictionary<string, List<double>>();
        private readonly Dictionary<string, List<double>> solveSamples = new Dictionary<string, List<double>>();
        private readonly List<string> genKeys = new List<string>();
        private readonly List<string> solveKeys = new List<string>();

        public ExperimentRunner(ExperimentConfig config)
        {
            Config = config;
        }

        private struct Variant
        {
            public GeneratorType Type;
            public FitnessType Fitness;
        }

        private List<Variant> Variants()
        {
            var list = new List<Variant>();
            foreach (var g in Config.Generators)
            {
                if (g != GeneratorType.Genetic) list.Add(new Variant { Type = g });
                else foreach (var f in Config.GeneticFitness) list.Add(new Variant { Type = g, Fitness = f });
            }
            return list;
        }

        public IEnumerable<string> Run()
        {
            generationCsv.AppendLine("algorithm,family,size,seed,gen_time_ms,solvable,components,solution_length,solution_ratio,tortuosity," +
                                     "dead_ends,dead_end_ratio,junctions,junction_ratio,branching_factor,loops,decisions_on_path," +
                                     "decision_density,turns_on_path,mean_dead_end_depth,max_dead_end_depth,difficulty_score,ga_generations,ga_evaluations,ga_best_fitness");
            solvingCsv.AppendLine("algorithm,size,seed,solver,success,path_length,optimal_length,nodes_explored,nodes_generated,iterations,max_frontier,time_ms,explored_ratio");
            convergenceCsv.AppendLine("algorithm,size,seed,generation,best_fitness,avg_fitness");
            diversityCsv.AppendLine("algorithm,size,mazes,mean_pairwise_distance");
            lockKeyCsv.AppendLine("algorithm,size,seed,doors_requested,doors_placed,solvable,base_steps,steps_with_keys,detour,detour_ratio,states_explored,place_ms,solve_ms");
            npcCsv.AppendLine("algorithm,size,seed,guards,speed_ratio,player_steps,caught,capture_step,times_spotted,min_distance");

            var variants = Variants();
            int total = variants.Count * Config.Sizes.Length * Config.SeedsPerConfig;
            int done = 0;

            // aquecimento do JIT para que a primeira medição não seja penalizada
            foreach (var v in variants) Warmup(v);

            foreach (var v in variants)
            foreach (int size in Config.Sizes)
            {
                var mazes = new List<MazeGrid>();
                string name = null;
                for (int s = 0; s < Config.SeedsPerConfig; s++)
                {
                    int seed = Config.BaseSeed + s;
                    var generator = Create(v);
                    name = generator.Name;

                    var sw = Stopwatch.StartNew();
                    var maze = generator.Generate(size, size, seed);
                    sw.Stop();

                    var m = MazeMetrics.Compute(maze);
                    mazes.Add(maze);
                    RecordGeneration(generator, size, seed, sw.Elapsed.TotalMilliseconds, m);

                    if (Config.LockKeyDoors > 0) RecordLockKey(name, size, seed, maze);
                    if (Config.NpcGuards > 0) RecordNpc(name, size, seed, maze, m);

                    foreach (var st in Config.Solvers)
                    {
                        var solver = SolverFactory.Create(st);
                        solver.RecordVisitOrder = false;
                        var r = solver.Solve(maze, maze.Start, maze.Exit);
                        RecordSolve(name, size, seed, r, m);
                    }

                    done++;
                    Progress = (float)done / total;
                    Status = $"{name} {size}x{size} seed {seed} ({done}/{total})";
                    yield return Status;
                }

                diversityCsv.AppendLine(string.Join(",", Q(name), I(size), I(mazes.Count), F(MazeDiversity.MeanPairwise(mazes))));
                AddSample(genSamples, genKeys, $"{name}|{size}", "diversity", MazeDiversity.MeanPairwise(mazes));
            }

            WriteAll();
            Status = $"Concluído: {done} labirintos. Resultados em {Path.GetFullPath(Config.OutputDirectory)}";
            yield return Status;
        }

        /// <summary>Executa tudo de uma vez (para Editor/linha de comandos).</summary>
        public void RunAll()
        {
            foreach (var _ in Run()) { }
        }

        private IMazeGenerator Create(Variant v) =>
            GeneratorFactory.Create(v.Type, FitnessFactory.Create(v.Fitness), Config.Genetic.Clone());

        private void Warmup(Variant v)
        {
            var cfg = Config.Genetic.Clone();
            cfg.Generations = 2;
            var gen = GeneratorFactory.Create(v.Type, FitnessFactory.Create(v.Fitness), cfg);
            var maze = gen.Generate(8, 8, 1);
            MazeMetrics.Compute(maze);
            foreach (var st in Config.Solvers) SolverFactory.Create(st).Solve(maze, maze.Start, maze.Exit);
        }

        private void RecordGeneration(IMazeGenerator gen, int size, int seed, double ms, MazeMetrics m)
        {
            var ga = gen as GeneticMazeGenerator;
            var run = ga?.LastRun;
            generationCsv.AppendLine(string.Join(",",
                Q(gen.Name), gen.Family, I(size), I(seed), F(ms), m.Solvable ? "1" : "0", I(m.Components),
                I(m.SolutionLength), F(m.SolutionRatio), F(m.Tortuosity), I(m.DeadEnds), F(m.DeadEndRatio),
                I(m.Junctions), F(m.JunctionRatio), F(m.BranchingFactor), I(m.Loops), I(m.DecisionsOnPath),
                F(m.DecisionDensity), I(m.TurnsOnPath), F(m.MeanDeadEndDepth), I(m.MaxDeadEndDepth), F(m.DifficultyScore),
                run != null ? I(run.GenerationsRun) : "", run != null ? I(run.Evaluations) : "", run != null ? F(run.BestFitness) : ""));

            if (run != null)
                for (int g = 0; g < run.BestPerGeneration.Count; g++)
                    convergenceCsv.AppendLine(string.Join(",", Q(gen.Name), I(size), I(seed), I(g),
                        F(run.BestPerGeneration[g]), F(run.AveragePerGeneration[g])));

            string key = $"{gen.Name}|{size}";
            AddSample(genSamples, genKeys, key, "gen_time_ms", ms);
            AddSample(genSamples, genKeys, key, "success_rate", m.Solvable ? 1 : 0);
            AddSample(genSamples, genKeys, key, "solution_length", m.SolutionLength);
            AddSample(genSamples, genKeys, key, "solution_ratio", m.SolutionRatio);
            AddSample(genSamples, genKeys, key, "tortuosity", m.Tortuosity);
            AddSample(genSamples, genKeys, key, "dead_end_ratio", m.DeadEndRatio);
            AddSample(genSamples, genKeys, key, "junction_ratio", m.JunctionRatio);
            AddSample(genSamples, genKeys, key, "branching_factor", m.BranchingFactor);
            AddSample(genSamples, genKeys, key, "loops", m.Loops);
            AddSample(genSamples, genKeys, key, "decisions_on_path", m.DecisionsOnPath);
            AddSample(genSamples, genKeys, key, "mean_dead_end_depth", m.MeanDeadEndDepth);
            AddSample(genSamples, genKeys, key, "difficulty_score", m.DifficultyScore);
        }

        private void RecordLockKey(string algorithm, int size, int seed, MazeGrid maze)
        {
            var sw = Stopwatch.StartNew();
            var layout = LockKeyGenerator.Place(maze, Config.LockKeyDoors, seed, Config.KeyPlacement);
            sw.Stop();
            var lk = LockKeyMetrics.Compute(maze, layout);
            lockKeyCsv.AppendLine(string.Join(",", Q(algorithm), I(size), I(seed), I(Config.LockKeyDoors), I(lk.Doors),
                lk.Solvable ? "1" : "0", I(lk.BaseSteps), I(lk.StepsWithKeys), I(lk.Detour), F(lk.DetourRatio),
                I(lk.StatesExplored), F(sw.Elapsed.TotalMilliseconds), F(lk.SolveMs)));

            string key = $"{algorithm}|{size}";
            AddSample(genSamples, genKeys, key, "lk_solvable", lk.Solvable ? 1 : 0);
            AddSample(genSamples, genKeys, key, "lk_detour", lk.Detour);
            AddSample(genSamples, genKeys, key, "lk_detour_ratio", lk.DetourRatio);
        }

        private void RecordNpc(string algorithm, int size, int seed, MazeGrid maze, MazeMetrics m)
        {
            var layout = GuardPlacer.Place(maze, Config.NpcGuards, seed);
            var sim = GuardSimulation.Run(maze, layout, m.SolutionPath, seed, Config.NpcPlayerSpeedRatio);
            npcCsv.AppendLine(string.Join(",", Q(algorithm), I(size), I(seed), I(sim.Guards), I(Config.NpcPlayerSpeedRatio),
                I(sim.PlayerSteps), sim.Caught ? "1" : "0", I(sim.CaptureStep), I(sim.TimesSpotted), I(sim.MinDistance)));

            string key = $"{algorithm}|{size}";
            AddSample(genSamples, genKeys, key, "npc_caught", sim.Caught ? 1 : 0);
            AddSample(genSamples, genKeys, key, "npc_times_spotted", sim.TimesSpotted);
        }

        private void RecordSolve(string algorithm, int size, int seed, SolveResult r, MazeMetrics m)
        {
            float exploredRatio = (float)r.NodesExplored / (size * size);
            solvingCsv.AppendLine(string.Join(",", Q(algorithm), I(size), I(seed), r.Solver, r.Success ? "1" : "0",
                I(r.PathLength), I(m.SolutionLength), I(r.NodesExplored), I(r.NodesGenerated), I(r.Iterations),
                I(r.MaxFrontierSize), F(r.ElapsedMs), F(exploredRatio)));

            string key = $"{algorithm}|{size}|{r.Solver}";
            AddSample(solveSamples, solveKeys, key, "success_rate", r.Success ? 1 : 0);
            AddSample(solveSamples, solveKeys, key, "optimal_rate", r.Success && r.PathLength == m.SolutionLength ? 1 : 0);
            AddSample(solveSamples, solveKeys, key, "path_length", r.PathLength);
            AddSample(solveSamples, solveKeys, key, "nodes_explored", r.NodesExplored);
            AddSample(solveSamples, solveKeys, key, "explored_ratio", exploredRatio);
            AddSample(solveSamples, solveKeys, key, "iterations", r.Iterations);
            AddSample(solveSamples, solveKeys, key, "max_frontier", r.MaxFrontierSize);
            AddSample(solveSamples, solveKeys, key, "time_ms", r.ElapsedMs);
        }

        private static void AddSample(Dictionary<string, List<double>> dict, List<string> keys, string group, string metric, double value)
        {
            string k = group + "#" + metric;
            if (!dict.TryGetValue(k, out var list))
            {
                list = new List<double>();
                dict[k] = list;
                keys.Add(k);
            }
            list.Add(value);
        }

        private static string Summary(Dictionary<string, List<double>> dict, List<string> keys, string groupHeader)
        {
            var sb = new StringBuilder();
            sb.AppendLine(groupHeader + ",metric,n,mean,std,min,max");
            foreach (var k in keys)
            {
                var parts = k.Split('#');
                var group = parts[0].Split('|');
                var v = dict[k];
                sb.AppendLine(string.Join(",", string.Join(",", group.Select((g, i) => i == 0 ? Q(g) : g)), parts[1], I(v.Count),
                    F(Stats.Mean(v)), F(Stats.StdDev(v)), F(v.Min()), F(v.Max())));
            }
            return sb.ToString();
        }

        private void WriteAll()
        {
            Directory.CreateDirectory(Config.OutputDirectory);
            Write("generation.csv", generationCsv.ToString());
            Write("solving.csv", solvingCsv.ToString());
            Write("ga_convergence.csv", convergenceCsv.ToString());
            Write("diversity.csv", diversityCsv.ToString());
            if (Config.LockKeyDoors > 0) Write("lock_key.csv", lockKeyCsv.ToString());
            if (Config.NpcGuards > 0) Write("npc.csv", npcCsv.ToString());
            Write("summary_generation.csv", Summary(genSamples, genKeys, "algorithm,size"));
            Write("summary_solving.csv", Summary(solveSamples, solveKeys, "algorithm,size,solver"));
        }

        private void Write(string file, string content)
        {
            string path = Path.Combine(Config.OutputDirectory, file);
            File.WriteAllText(path, content, new UTF8Encoding(false));
            WrittenFiles.Add(path);
        }

        private static string I(int v) => v.ToString(Inv);
        private static string F(double v) => v.ToString("0.######", Inv);
        private static string Q(string s) => s.Contains(",") || s.Contains("\"") ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
