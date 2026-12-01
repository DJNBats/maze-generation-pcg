using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MazePCG.Experiments;
using MazePCG.Generation;
using MazePCG.Generation.SearchBased;
using MazePCG.Puzzles;
using MazePCG.Solving;
using UnityEditor;
using UnityEngine;

namespace MazePCG.EditorTools
{
    /// <summary>Janela do Editor (Tools ▸ Maze PCG ▸ Experiências) para correr as experiências com barra de progresso.</summary>
    public class ExperimentWindow : EditorWindow
    {
        private int seeds = 30;
        private int baseSeed = 1000;
        private string sizes = "10,20,30";
        private readonly Dictionary<GeneratorType, bool> generators = GeneratorFactory.All.ToDictionary(g => g, g => true);
        private readonly Dictionary<FitnessType, bool> fitness = new Dictionary<FitnessType, bool>
        {
            { FitnessType.SolutionLength, true }, { FitnessType.Complexity, true },
            { FitnessType.Engagement, true }, { FitnessType.TargetDifficulty, false }
        };
        private readonly GeneticConfig ga = new GeneticConfig();
        private string lastResult = "";
        private int lockKeyDoors = 2;
        private KeyPlacementStrategy keyPlacement = KeyPlacementStrategy.MaxDetour;
        private int npcGuards = 2;
        private int npcSpeedRatio = 2;

        private static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Experiments", "results"));

        [MenuItem("Tools/Maze PCG/Experiências")]
        private static void Open() => GetWindow<ExperimentWindow>("Maze Experiments");

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Configuração", EditorStyles.boldLabel);
            seeds = EditorGUILayout.IntSlider("Seeds por configuração", seeds, 1, 100);
            baseSeed = EditorGUILayout.IntField("Seed base", baseSeed);
            sizes = EditorGUILayout.TextField("Dimensões (N×N)", sizes);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Geradores", EditorStyles.boldLabel);
            foreach (var g in GeneratorFactory.All) generators[g] = EditorGUILayout.ToggleLeft(g.ToString(), generators[g]);

            if (generators[GeneratorType.Genetic])
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Algoritmo genético", EditorStyles.boldLabel);
                foreach (var f in fitness.Keys.ToList()) fitness[f] = EditorGUILayout.ToggleLeft("Fitness: " + f, fitness[f]);
                ga.PopulationSize = EditorGUILayout.IntSlider("População", ga.PopulationSize, 4, 200);
                ga.Generations = EditorGUILayout.IntSlider("Gerações", ga.Generations, 1, 500);
                ga.TournamentSize = EditorGUILayout.IntSlider("Torneio", ga.TournamentSize, 2, 10);
                ga.CrossoverRate = EditorGUILayout.Slider("Crossover", ga.CrossoverRate, 0f, 1f);
                ga.MutationRate = EditorGUILayout.Slider("Mutação / gene", ga.MutationRate, 0f, 0.2f);
                ga.MutationSigma = EditorGUILayout.Slider("Sigma mutação", ga.MutationSigma, 0.01f, 1f);
                ga.EliteCount = EditorGUILayout.IntSlider("Elitismo", ga.EliteCount, 0, 10);
                ga.LoopThreshold = EditorGUILayout.Slider("Limiar de ciclos", ga.LoopThreshold, 0f, 0.3f);
                ga.Patience = EditorGUILayout.IntSlider("Paciência", ga.Patience, 1, 500);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Portas e chaves (R09)", EditorStyles.boldLabel);
            lockKeyDoors = EditorGUILayout.IntSlider("Portas por labirinto", lockKeyDoors, 0, 6);
            keyPlacement = (KeyPlacementStrategy)EditorGUILayout.EnumPopup("Colocação das chaves", keyPlacement);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Guardas / NPCs (R10)", EditorStyles.boldLabel);
            npcGuards = EditorGUILayout.IntSlider("Guardas por labirinto", npcGuards, 0, 6);
            npcSpeedRatio = EditorGUILayout.IntSlider("Passos do jogador por passo do guarda", npcSpeedRatio, 1, 5);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox($"Os CSV são gravados em:\n{OutputDir}\n\nDepois: python Experiments/analyze.py", MessageType.Info);

            if (GUILayout.Button("Correr experiências", GUILayout.Height(32))) Run();
            if (Directory.Exists(OutputDir) && GUILayout.Button("Abrir pasta de resultados")) EditorUtility.RevealInFinder(OutputDir);
            if (!string.IsNullOrEmpty(lastResult)) EditorGUILayout.HelpBox(lastResult, MessageType.None);
        }

        private void Run()
        {
            int[] sizeList;
            try
            {
                sizeList = sizes.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            }
            catch (FormatException)
            {
                lastResult = "Dimensões inválidas. Exemplo: 10,20,30";
                return;
            }

            var config = new ExperimentConfig
            {
                Generators = generators.Where(kv => kv.Value).Select(kv => kv.Key).ToList(),
                GeneticFitness = fitness.Where(kv => kv.Value).Select(kv => kv.Key).ToList(),
                Solvers = new List<SolverType>(SolverFactory.All),
                Sizes = sizeList,
                SeedsPerConfig = seeds,
                BaseSeed = baseSeed,
                Genetic = ga.Clone(),
                LockKeyDoors = lockKeyDoors,
                KeyPlacement = keyPlacement,
                NpcGuards = npcGuards,
                NpcPlayerSpeedRatio = npcSpeedRatio,
                OutputDirectory = OutputDir
            };

            var runner = new ExperimentRunner(config);
            var start = DateTime.Now;
            try
            {
                foreach (var status in runner.Run())
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Experiências", status, runner.Progress))
                    {
                        lastResult = "Cancelado (nada foi gravado).";
                        return;
                    }
                }
                lastResult = $"{runner.Status}\nDuração: {(DateTime.Now - start).TotalSeconds:0.0} s";
                Debug.Log(lastResult + "\n" + string.Join("\n", runner.WrittenFiles));
            }
            catch (Exception e)
            {
                lastResult = "Erro: " + e.Message;
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
