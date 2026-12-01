using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using MazePCG.Core;
using MazePCG.Difficulty;
using MazePCG.Experiments;
using MazePCG.Gameplay;
using MazePCG.Generation;
using MazePCG.Generation.SearchBased;
using MazePCG.Metrics;
using MazePCG.Npcs;
using MazePCG.Playtesting;
using MazePCG.Puzzles;
using MazePCG.Solving;
using MazePCG.Visualization;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Random = System.Random;

namespace MazePCG.UI
{
    /// <summary>
    /// Aplicação principal (R08): painel para gerar labirintos, ver métricas, animar os solvers, comparar algoritmos,
    /// jogar (com registo das tentativas e dificuldade adaptativa) e correr as experiências.
    /// Criada automaticamente ao abrir a cena MazeScene (não é preciso configurar nada na cena).
    /// A geração e as experiências correm numa thread separada para a interface não bloquear.
    /// </summary>
    public partial class MazeApp : MonoBehaviour
    {
        private const float PanelWidth = 360f;
        private const string SceneName = "MazeScene";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != SceneName) return;
            if (FindAnyObjectByType<MazeApp>() == null) new GameObject("MazeApp").AddComponent<MazeApp>();
        }

        // ---------- parâmetros de geração ----------
        private GeneratorType generatorType = GeneratorType.RecursiveBacktracker;
        private FitnessType fitnessType = FitnessType.Complexity;
        private int width = 20, height = 20;
        private string seedText = "1";
        private float braid;
        private ExitPlacement placement = ExitPlacement.OppositeCorners;
        private bool useDifficulty;
        private DifficultyLevel level = DifficultyLevel.Medium;
        private readonly GeneticConfig gaConfig = new GeneticConfig();
        private int doors = 2;
        private bool keysFarFromPath = true;
        private int guardCount = 1;

        // ---------- estado ----------
        private MazeView view;
        private Camera cam;
        private MazeGrid maze;
        private MazeMetrics metrics;
        private string generatorName = "";
        private double generationMs;
        private GeneticRunStats gaStats;
        private LockKeyLayout locks = new LockKeyLayout();
        private LockKeyMetrics lockMetrics;
        private GuardLayout guardLayout = new GuardLayout();
        private int currentSeed;
        private Texture2D gaChart;
        private Task<GenerationOutput> generationTask;
        private volatile int gaGeneration;
        private double gaBest;
        private string message = "";

        // ---------- resolução ----------
        private SolverType solverType = SolverType.AStar;
        private float animationCellsPerSecond = 150f;
        private SolveResult lastSolve;
        private readonly List<SolveResult> comparison = new List<SolveResult>();
        private Coroutine animation;

        // ---------- jogo ----------
        private PlayerController player;
        private PlayerRunStats lastRun;
        private bool adaptiveMode;
        private readonly AdaptiveDifficulty adaptive = new AdaptiveDifficulty();
        private string playLogPath;

        // ---------- NPCs (R10) ----------
        private readonly List<GuardController> guards = new List<GuardController>();
        private Transform guardRoot;
        private float guardStepsPerSecond = 3f;
        private float guardTimer;
        private PassFunc guardPass = GuardNavigation.AlwaysPass;

        // ---------- experiências ----------
        private int experimentSeeds = 30;
        private ExperimentRunner experiment;
        private Task experimentTask;
        private string experimentDir;

        private Vector2 scroll;
        private Vector2Int lastScreen;
        private float uiScale = 1f;

        private static readonly string[] GeneratorLabels = { "Backtracker (DFS)", "Prim", "Kruskal", "Rec. Division", "Genético (GA)" };
        private static readonly string[] FitnessLabels = { "Comprimento", "Complexidade", "Engagement", "Alvo dificuldade" };
        private static readonly string[] SolverLabels = { "BFS", "DFS", "Dijkstra", "A*" };
        private static readonly string[] PlacementLabels = { "Cantos", "Mais distante", "Diâmetro" };
        private static readonly string[] LevelLabels = { "Fácil", "Médio", "Difícil", "Expert" };

        private void Awake()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.15f, 0.16f, 0.19f);

            view = new GameObject("Maze").AddComponent<MazeView>();

            string projectRoot = Application.isEditor ? Path.GetFullPath(Path.Combine(Application.dataPath, "..")) : Application.persistentDataPath;
            experimentDir = Path.Combine(projectRoot, "Experiments", "results");
            playLogPath = Path.Combine(projectRoot, "Experiments", "playtests", PlaytestFiles.Runs);
            InitPlaytest();
        }

        private void Start() => StartGeneration();

        private void Update()
        {
            RunDeferred();
            if (generationTask != null && generationTask.IsCompleted) FinishGeneration();
            UpdateGuards();
            UpdatePlaytest();

            var screen = new Vector2Int(Screen.width, Screen.height);
            if (screen != lastScreen)
            {
                lastScreen = screen;
                uiScale = Mathf.Max(1f, Screen.height / 1000f);
                view.FitCamera(cam, (PanelWidth + 20f) * uiScale);
            }

            if (experimentTask != null && experimentTask.IsCompleted)
            {
                message = experimentTask.IsFaulted ? "Erro nas experiências: " + experimentTask.Exception?.GetBaseException().Message : experiment.Status;
                if (experimentTask.IsFaulted) Debug.LogException(experimentTask.Exception);
                experimentTask = null;
            }
        }

        // =====================================================================================================
        // Geração
        // =====================================================================================================

        private class GenerationOutput
        {
            public MazeGrid Maze;
            public MazeMetrics Metrics;
            public string Name;
            public double Ms;
            public GeneticRunStats Ga;
            public string Note;
            public LockKeyLayout Locks = new LockKeyLayout();
            public LockKeyMetrics LockMetrics;
            public GuardLayout Guards = new GuardLayout();
        }

        private void StartGeneration(DifficultyProfile forcedProfile = null, GeneticConfig forcedGa = null)
        {
            if (generationTask != null) return;
            StopAnimation();
            StopPlaying();

            if (!int.TryParse(seedText, out int seed)) seed = seedText.GetHashCode();
            currentSeed = seed;
            var type = generatorType;
            var fitness = fitnessType;
            var ga = (forcedGa ?? gaConfig).Clone();
            int w = width, h = height;
            float braidFraction = braid;
            var place = placement;
            var profile = forcedProfile ?? (useDifficulty ? DifficultyPresets.Get(level) : null);
            int doorCount = doors;
            var keyStrategy = keysFarFromPath ? KeyPlacementStrategy.MaxDetour : KeyPlacementStrategy.Random;
            int guardN = guardCount;

            gaGeneration = 0;
            gaBest = 0;
            message = "A gerar…";
            generationTask = Task.Run(() =>
                Generate(type, fitness, ga, w, h, seed, braidFraction, place, profile, doorCount, keyStrategy, guardN,
                    (g, f) => { gaGeneration = g + 1; gaBest = f; }));
        }

        private static GenerationOutput Generate(GeneratorType type, FitnessType fitness, GeneticConfig ga, int w, int h, int seed,
            float braidFraction, ExitPlacement place, DifficultyProfile profile, int doorCount, KeyPlacementStrategy keyStrategy,
            int guardN, Action<int, double> progress)
        {
            var output = new GenerationOutput();
            var sw = Stopwatch.StartNew();

            if (profile != null)
            {
                var result = DifficultyMazeFactory.Generate(profile, type, seed, 10, ga);
                output.Maze = result.Maze;
                output.Metrics = result.Metrics;
                output.Locks = result.Locks;
                output.Guards = result.Guards;
                string baseName = type == GeneratorType.Genetic ? $"Genetic [Target({profile.Name})]" : GeneratorFactory.Create(type).Name;
                output.Name = $"{baseName} · {profile.Name}";
                output.Note = $"{profile.Name}: {result.Attempts} tentativa(s), seed {result.SeedUsed}, " +
                              (result.WithinRange ? "dentro do intervalo" : "fora do intervalo (melhor encontrado)") +
                              $" [{profile.MinScore:0.00}–{profile.MaxScore:0.00}]";
            }
            else
            {
                var generator = GeneratorFactory.Create(type, FitnessFactory.Create(fitness), ga);
                if (generator is GeneticMazeGenerator gen) gen.OnGeneration = progress;
                output.Maze = generator.Generate(w, h, seed);
                var rng = new Random(unchecked(seed * 31 + 17));
                MazePostProcessing.Braid(output.Maze, rng, braidFraction);
                MazePostProcessing.PlaceStartExit(output.Maze, place, rng);
                output.Metrics = MazeMetrics.Compute(output.Maze);
                output.Name = generator.Name;
                output.Ga = (generator as GeneticMazeGenerator)?.LastRun;
                output.Locks = LockKeyGenerator.Place(output.Maze, doorCount, seed, keyStrategy);
                output.Guards = GuardPlacer.Place(output.Maze, guardN, seed, output.Locks);
            }

            if (output.Locks.Count > 0) output.LockMetrics = LockKeyMetrics.Compute(output.Maze, output.Locks);

            output.Ms = sw.Elapsed.TotalMilliseconds;
            return output;
        }

        private void FinishGeneration()
        {
            var task = generationTask;
            generationTask = null;
            if (task.IsFaulted)
            {
                message = "Erro na geração: " + task.Exception?.GetBaseException().Message;
                Debug.LogException(task.Exception);
                return;
            }

            var o = task.Result;
            maze = o.Maze;
            metrics = o.Metrics;
            generatorName = o.Name;
            generationMs = o.Ms;
            gaStats = o.Ga;
            locks = o.Locks;
            lockMetrics = o.LockMetrics;
            guardLayout = o.Guards;
            BuildGaChart();
            lastSolve = null;
            comparison.Clear();
            message = o.Note ?? "";

            view.Build(maze);
            view.BuildLocks(locks);
            BuildGuards();
            view.FitCamera(cam, (PanelWidth + 20f) * uiScale);
            if (adaptiveMode || (session != null && session.Phase == PlaytestPhase.Playing)) StartPlaying();
        }

        // =====================================================================================================
        // Resolução
        // =====================================================================================================

        private void Solve(bool animated)
        {
            if (maze == null) return;
            StopAnimation();
            StopPlaying();
            var solver = SolverFactory.Create(solverType);
            lastSolve = solver.Solve(maze, maze.Start, maze.Exit);
            view.ClearOverlay();
            if (animated) animation = StartCoroutine(Animate(lastSolve));
            else ShowResult(lastSolve);
        }

        private void SolveWithKeys()
        {
            if (maze == null) return;
            StopAnimation();
            StopPlaying();
            view.ResetLocks();
            lastSolve = KeyDoorSolver.Solve(maze, locks);
            view.ClearOverlay();
            animation = StartCoroutine(Animate(lastSolve));
        }

        private void ShowResult(SolveResult r)
        {
            view.PaintCells(r.VisitOrder, view.VisitedColor);
            view.PaintCells(r.Path, view.PathColor);
        }

        private IEnumerator Animate(SolveResult r)
        {
            float budget = 0f;
            int i = 0;
            while (i < r.VisitOrder.Count)
            {
                budget += animationCellsPerSecond * Time.deltaTime;
                while (budget >= 1f && i < r.VisitOrder.Count)
                {
                    view.SetCell(r.VisitOrder[i++], view.VisitedColor);
                    budget -= 1f;
                }
                view.PaintEndpoints();
                yield return null;
            }

            budget = 0f;
            i = 0;
            while (i < r.Path.Count)
            {
                budget += animationCellsPerSecond * 0.5f * Time.deltaTime;
                while (budget >= 1f && i < r.Path.Count)
                {
                    view.SetCell(r.Path[i++], view.PathColor);
                    budget -= 1f;
                }
                view.PaintEndpoints();
                yield return null;
            }
            animation = null;
        }

        private void StopAnimation()
        {
            if (animation != null) StopCoroutine(animation);
            animation = null;
        }

        private void CompareSolvers()
        {
            if (maze == null) return;
            comparison.Clear();
            foreach (var t in SolverFactory.All)
            {
                var s = SolverFactory.Create(t);
                s.RecordVisitOrder = false;
                comparison.Add(s.Solve(maze, maze.Start, maze.Exit));
            }
        }

        // =====================================================================================================
        // Jogo
        // =====================================================================================================

        private void StartPlaying()
        {
            if (maze == null) return;
            StopAnimation();
            view.ClearOverlay();
            GUIUtility.keyboardControl = 0;

            if (player == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Player";
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = Vector3.one * 0.6f;
                var r = go.GetComponent<MeshRenderer>();
                r.material.color = new Color(0.55f, 0.30f, 0.85f);
                player = go.AddComponent<PlayerController>();
                player.Finished += OnPlayerFinished;
            }

            player.gameObject.SetActive(true);
            int.TryParse(seedText, out int seed);
            player.Begin(maze, view, new PlayerRunStats
            {
                Generator = generatorName,
                Difficulty = adaptiveMode ? $"adaptive:{adaptive.Level:0.00}" : useDifficulty ? level.ToString() : "custom",
                Width = maze.Width,
                Height = maze.Height,
                Seed = seed,
                Condition = adaptiveMode ? "adaptive" : useDifficulty ? "level:" + level : "free",
                DifficultyScore = metrics.DifficultyScore,
                SolutionLength = metrics.SolutionLength,
                DeadEnds = metrics.DeadEnds,
                DecisionsOnPath = metrics.DecisionsOnPath,
                OptimalSteps = lockMetrics != null && lockMetrics.Solvable ? lockMetrics.StepsWithKeys : metrics.SolutionSteps
            }, locks);
            player.Stats.Guards = guardLayout.Count;
            session?.Tag(player.Stats);
            lastRun = null;

            // os guardas recomeçam nas rotas; só atravessam portas que o jogador já abriu
            BuildGuards();
            var p = player;
            guardPass = GuardNavigation.WithDoors(maze, locks, id => p.HasKey(id));
            guardTimer = 0f;
        }

        // ---------- NPCs (R10) ----------

        private void BuildGuards()
        {
            foreach (var g in guards)
                if (g != null) Destroy(g.gameObject);
            guards.Clear();
            if (maze == null) return;
            if (guardRoot == null) guardRoot = new GameObject("Guards").transform;

            for (int i = 0; i < guardLayout.Count; i++)
            {
                var g = GuardController.Create(guardRoot);
                g.Init(new GuardAgent(maze, guardLayout.Guards[i], i, currentSeed), maze, view);
                guards.Add(g);
            }
        }

        private void UpdateGuards()
        {
            if (player == null || !player.Running || guards.Count == 0 || maze == null) return;

            int playerCell = maze.Index(player.Cell);
            if (CheckCapture(playerCell)) return; // o jogador entrou na célula de um guarda

            guardTimer += Time.deltaTime;
            float interval = 1f / Mathf.Max(0.1f, guardStepsPerSecond);
            while (guardTimer >= interval)
            {
                guardTimer -= interval;
                foreach (var g in guards) g.Tick(playerCell, guardPass);

                int spotted = 0;
                foreach (var g in guards) spotted += g.Agent.TimesSpotted;
                player.Stats.TimesSpotted = spotted;

                if (CheckCapture(playerCell)) return;
            }
        }

        private bool CheckCapture(int playerCell)
        {
            foreach (var g in guards)
            {
                if (g.Agent.Cell != playerCell) continue;
                message = "Foste apanhado por um guarda!";
                player.Caught();
                return true;
            }
            return false;
        }

        private void StopPlaying()
        {
            if (player != null && player.Running) player.GiveUp();
            if (player != null) player.gameObject.SetActive(false);
        }

        private void OnPlayerFinished(PlayerRunStats stats)
        {
            lastRun = stats;
            AppendPlayLog(stats);
            if (session != null)
            {
                session.RunFinished(stats);
                scroll = Vector2.zero;
                return;
            }
            if (!adaptiveMode) return;

            float before = adaptive.Level;
            adaptive.RecordResult(stats);
            message = $"Dificuldade adaptativa: {before:0.00} → {adaptive.Level:0.00}";
        }

        private void AppendPlayLog(PlayerRunStats stats)
        {
            try
            {
                // um ficheiro com o cabeçalho antigo é guardado à parte e começa-se um novo
                Csv.AppendRow(playLogPath, PlayerRunStats.CsvHeader, stats.ToCsv());
            }
            catch (Exception e)
            {
                Debug.LogWarning("Não foi possível gravar o registo do jogo: " + e.Message);
            }
        }

        private void NextAdaptiveMaze()
        {
            seedText = (Environment.TickCount & 0xFFFFF).ToString();
            StartGeneration(adaptive.CurrentProfile());
        }

        // =====================================================================================================
        // Experiências
        // =====================================================================================================

        private void RunExperiments()
        {
            if (experimentTask != null) return;
            experiment = new ExperimentRunner(new ExperimentConfig
            {
                SeedsPerConfig = experimentSeeds,
                Genetic = gaConfig.Clone(),
                OutputDirectory = experimentDir
            });
            experimentTask = Task.Run(() => experiment.RunAll());
        }

        // =====================================================================================================
        // Interface (IMGUI)
        // =====================================================================================================

        private void OnGUI()
        {
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            float screenH = Screen.height / uiScale;

            if (session != null)
            {
                // durante uma sessão de teste o participante só vê o jogo e os questionários (sem nomes nem métricas)
                DrawPlaytestPanel(screenH);
                DrawLegend(screenH);
                return;
            }

            GUI.Box(new Rect(10, 10, PanelWidth, screenH - 20), GUIContent.none);
            GUILayout.BeginArea(new Rect(18, 16, PanelWidth - 16, screenH - 32));
            scroll = GUILayout.BeginScrollView(scroll);

            bool busy = generationTask != null;
            GUI.enabled = !busy;

            DrawGenerationSection();
            GUI.enabled = true;
            DrawMetricsSection();
            GUI.enabled = !busy && maze != null;
            DrawSolverSection();
            DrawPlaySection();
            GUI.enabled = true;
            DrawPlaytestSetup();
            DrawExperimentSection();

            GUILayout.EndScrollView();
            GUILayout.EndArea();

            DrawLegend(screenH);
        }

        private void DrawGenerationSection()
        {
            Header("Geração");
            generatorType = (GeneratorType)GUILayout.SelectionGrid((int)generatorType, GeneratorLabels, 2);

            if (generatorType == GeneratorType.Genetic && !useDifficulty)
            {
                GUILayout.Label("Função de fitness");
                fitnessType = (FitnessType)GUILayout.SelectionGrid((int)fitnessType, FitnessLabels, 2);
                gaConfig.PopulationSize = IntSlider("População", gaConfig.PopulationSize, 10, 120);
                gaConfig.Generations = IntSlider("Gerações", gaConfig.Generations, 5, 300);
                gaConfig.MutationRate = FloatSlider("Mutação/gene", gaConfig.MutationRate, 0f, 0.1f);
            }

            useDifficulty = GUILayout.Toggle(useDifficulty, " Usar nível de dificuldade");
            if (useDifficulty)
            {
                level = (DifficultyLevel)GUILayout.Toolbar((int)level, LevelLabels);
                var p = DifficultyPresets.Get(level);
                GUILayout.Label($"{p.Width}×{p.Height}, braid {p.BraidFraction:0.00}, saída: {p.ExitPlacement}, portas: {p.Doors}, guardas: {p.Guards}", Small());
            }
            else
            {
                GUILayout.BeginHorizontal();
                foreach (int s in new[] { 10, 20, 30, 40 })
                    if (GUILayout.Button($"{s}×{s}")) width = height = s;
                GUILayout.EndHorizontal();
                width = IntSlider("Largura", width, 4, 60);
                height = IntSlider("Altura", height, 4, 60);
                braid = FloatSlider("Braid (ciclos)", braid, 0f, 1f);
                GUILayout.Label("Entrada / saída");
                placement = (ExitPlacement)GUILayout.Toolbar((int)placement, PlacementLabels);
                doors = IntSlider("Portas e chaves", doors, 0, 6);
                if (doors > 0) keysFarFromPath = GUILayout.Toggle(keysFarFromPath, " Chaves longe do caminho (máx. desvio)");
                guardCount = IntSlider("Guardas (NPCs)", guardCount, 0, 6);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed", GUILayout.Width(40));
            seedText = GUILayout.TextField(seedText, GUILayout.Width(110));
            if (GUILayout.Button("Aleatória")) seedText = UnityEngine.Random.Range(0, 1000000).ToString();
            GUILayout.EndHorizontal();

            if (GUILayout.Button(generationTask != null ? "A gerar…" : "Gerar labirinto", GUILayout.Height(30)))
                StartGeneration();

            if (generationTask != null && generatorType == GeneratorType.Genetic && !useDifficulty)
                GUILayout.Label($"GA: geração {gaGeneration}/{gaConfig.Generations}, melhor fitness {gaBest:0.000}");
        }

        private void DrawMetricsSection()
        {
            if (metrics == null) return;
            Header("Métricas");
            GUILayout.Label($"<b>{generatorName}</b>  ({maze.Width}×{maze.Height}, {generationMs:0.0} ms)", Rich());
            Row("Solúvel", metrics.Solvable ? "sim" : "NÃO");
            Row("Comprimento da solução", $"{metrics.SolutionLength} células ({metrics.SolutionRatio:P0})");
            Row("Tortuosidade", $"{metrics.Tortuosity:0.00}");
            Row("Becos sem saída", $"{metrics.DeadEnds} ({metrics.DeadEndRatio:P0})");
            Row("Interseções", $"{metrics.Junctions} ({metrics.JunctionRatio:P0})");
            Row("Fator de ramificação", $"{metrics.BranchingFactor:0.00}");
            Row("Ciclos (caminhos alternativos)", metrics.Loops.ToString());
            Row("Decisões no caminho", $"{metrics.DecisionsOnPath} ({metrics.DecisionDensity:P0})");
            Row("Viragens no caminho", metrics.TurnsOnPath.ToString());
            Row("Profundidade média dos becos", $"{metrics.MeanDeadEndDepth:0.00} (máx {metrics.MaxDeadEndDepth})");
            Row("Pontuação de dificuldade", $"{metrics.DifficultyScore:0.000}");
            if (lockMetrics != null)
            {
                Row("Portas / chaves", $"{lockMetrics.Doors} ({(lockMetrics.Solvable ? "solúvel" : "SEM SOLUÇÃO")})");
                Row("Passos com chaves", $"{lockMetrics.StepsWithKeys} (+{lockMetrics.Detour}, ×{lockMetrics.DetourRatio:0.00})");
            }
            if (guardLayout.Count > 0) Row("Guardas (NPCs)", guardLayout.Count.ToString());

            if (gaStats != null)
            {
                GUILayout.Label($"GA: {gaStats.GenerationsRun} gerações, {gaStats.Evaluations} avaliações, melhor {gaStats.BestFitness:0.000}", Small());
                if (gaChart != null)
                {
                    GUILayout.Label(gaChart, GUILayout.Width(PanelWidth - 40), GUILayout.Height(70));
                    GUILayout.Label("<color=#ffc83c>■ melhor</color>   <color=#78aaff>■ média</color>   (fitness por geração)", Small());
                }
            }

            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message, Small());
        }

        private void DrawSolverSection()
        {
            Header("Resolução");
            solverType = (SolverType)GUILayout.Toolbar((int)solverType, SolverLabels);
            animationCellsPerSecond = FloatSlider("Velocidade (cél/s)", animationCellsPerSecond, 10f, 2000f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Animar")) Solve(true);
            if (GUILayout.Button("Instantâneo")) Solve(false);
            if (GUILayout.Button("Limpar")) { StopAnimation(); view.ClearOverlay(); }
            GUILayout.EndHorizontal();

            if (lastSolve != null)
                GUILayout.Label($"{lastSolve.Solver}: caminho {lastSolve.PathLength}, explorados {lastSolve.NodesExplored}, " +
                                $"fronteira máx {lastSolve.MaxFrontierSize}, {lastSolve.ElapsedMs:0.000} ms", Small());

            if (locks.Count > 0)
            {
                GUILayout.Label("BFS/DFS/Dijkstra/A* ignoram as portas. O agente abaixo procura no espaço (célula, chaves).", Small());
                if (GUILayout.Button("Resolver com chaves (animar)")) SolveWithKeys();
            }

            if (GUILayout.Button("Comparar todos os solvers")) CompareSolvers();
            if (comparison.Count > 0)
            {
                GUILayout.Label("<b>Solver   Caminho  Explorados  Fronteira  ms</b>", Rich());
                foreach (var r in comparison)
                    GUILayout.Label($"{r.Solver,-9} {r.PathLength,7} {r.NodesExplored,10} {r.MaxFrontierSize,10}  {r.ElapsedMs:0.000}", Mono());
            }
        }

        private void DrawPlaySection()
        {
            Header("Jogar");
            bool playing = player != null && player.Running;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(playing ? "Recomeçar" : "Jogar (setas / WASD)")) StartPlaying();
            if (playing && GUILayout.Button("Desistir")) player.GiveUp();
            GUILayout.EndHorizontal();

            bool newAdaptive = GUILayout.Toggle(adaptiveMode, $" Dificuldade adaptativa (nível {adaptive.Level:0.00})");
            if (newAdaptive && !adaptiveMode) message = "Modo adaptativo: carrega em \"Próximo labirinto\" para começar.";
            adaptiveMode = newAdaptive;
            if (adaptiveMode && !playing && GUILayout.Button("Próximo labirinto adaptativo")) NextAdaptiveMaze();

            if (guardLayout.Count > 0)
            {
                guardStepsPerSecond = FloatSlider("Velocidade dos guardas (cél/s)", guardStepsPerSecond, 1f, 8f);
                if (playing)
                {
                    var states = new List<string>();
                    foreach (var g in guards) states.Add(GuardStateLabel(g.Agent.State));
                    GUILayout.Label("Guardas: " + string.Join(", ", states), Small());
                }
            }

            var s = playing ? player.Stats : lastRun;
            if (s != null)
            {
                string state = playing ? "a jogar"
                    : s.Completed ? "<color=#7f7>SAÍDA ENCONTRADA</color>"
                    : s.CaughtByGuard ? "<color=#f66>APANHADO PELO GUARDA</color>"
                    : "desistiu";
                GUILayout.Label($"{state} · {s.TimeSeconds:0.0}s · {s.Moves} movimentos (ótimo {s.OptimalSteps}) · " +
                                $"becos {s.DeadEndEntries} · recuos {s.Backtracks}" +
                                (s.Doors > 0 ? $" · chaves {s.KeysCollected}/{s.Doors} · portas trancadas {s.LockedDoorBumps}" : "") +
                                (s.Guards > 0 ? $" · visto {s.TimesSpotted}×" : "") +
                                (playing ? "" : $" · eficiência {s.Efficiency:P0}"), Rich());
            }
            GUILayout.Label("Tentativas gravadas em Experiments/playtests/playtests.csv", Small());
        }

        private void DrawExperimentSection()
        {
            Header("Experiências");
            experimentSeeds = IntSlider("Seeds por configuração", experimentSeeds, 5, 100);
            GUILayout.Label("Todos os geradores (GA com 3 fitness) × 10/20/30 × seeds, 4 solvers.", Small());
            GUI.enabled = experimentTask == null;
            if (GUILayout.Button(experimentTask != null ? "A correr…" : "Correr experiências")) RunExperiments();
            GUI.enabled = true;
            if (experimentTask != null && experiment != null)
            {
                var r = GUILayoutUtility.GetRect(PanelWidth - 40, 16);
                GUI.Box(r, GUIContent.none);
                GUI.Box(new Rect(r.x, r.y, r.width * experiment.Progress, r.height), GUIContent.none);
                GUILayout.Label(experiment.Status, Small());
            }
            GUILayout.Label($"CSV em: {experimentDir}", Small());
        }

        private void DrawLegend(float screenH)
        {
            if (maze == null) return;
            var items = new[]
            {
                (view.StartColor, "Entrada"), (view.ExitColor, "Saída"), (view.VisitedColor, "Explorado"),
                (view.PathColor, "Caminho"), (view.TrailColor, "Rasto do jogador"),
                (GuardController.PatrolColor, "Guarda: patrulha"), (GuardController.ChaseColor, "perseguição"),
                (GuardController.SearchColor, "busca")
            };
            float x = PanelWidth + 30f, y = screenH - 34f;
            var old = GUI.color;
            foreach (var (color, label) in items)
            {
                GUI.color = color;
                GUI.DrawTexture(new Rect(x, y + 3, 14, 14), Texture2D.whiteTexture);
                GUI.color = old;
                GUI.Label(new Rect(x + 18, y, 120, 22), label);
                x += 24 + label.Length * 7.5f;
            }
        }

        // ---------- helpers de UI ----------

        private static string GuardStateLabel(GuardState state)
        {
            switch (state)
            {
                case GuardState.Chase: return "<color=#f55>persegue</color>";
                case GuardState.Search: return "<color=#fa5>procura</color>";
                case GuardState.Return: return "regressa";
                default: return "patrulha";
            }
        }

        private static void Header(string text)
        {
            GUILayout.Space(8);
            GUILayout.Label($"<b><size=15>{text}</size></b>", Rich());
        }

        private static void Row(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, Small(), GUILayout.Width(190));
            GUILayout.Label(value, Small());
            GUILayout.EndHorizontal();
        }

        private static int IntSlider(string label, int value, int min, int max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value}", GUILayout.Width(150));
            value = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max));
            GUILayout.EndHorizontal();
            return value;
        }

        private static float FloatSlider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value:0.###}", GUILayout.Width(150));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return value;
        }

        private static GUIStyle rich, small, mono;

        private static GUIStyle Rich() => rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
        private static GUIStyle Small() => small ??= new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, richText = true };
        private static GUIStyle Mono() => mono ??= new GUIStyle(GUI.skin.label) { fontSize = 11, font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New", "Menlo" }, 11) };

        private void BuildGaChart()
        {
            if (gaStats == null || gaStats.BestPerGeneration.Count < 2) return;
            const int w = 320, h = 70;
            if (gaChart == null) gaChart = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(30, 32, 38, 255);

            double min = double.MaxValue, max = double.MinValue;
            foreach (var v in gaStats.AveragePerGeneration) { min = Math.Min(min, v); max = Math.Max(max, v); }
            foreach (var v in gaStats.BestPerGeneration) { min = Math.Min(min, v); max = Math.Max(max, v); }
            if (max - min < 1e-6) max = min + 1e-6;

            void Plot(List<double> series, Color32 c)
            {
                int n = series.Count;
                int prevY = -1;
                for (int x = 0; x < w; x++)
                {
                    double v = series[Math.Min(n - 1, (int)((float)x / (w - 1) * (n - 1)))];
                    int y = (int)((v - min) / (max - min) * (h - 3)) + 1;
                    int from = prevY < 0 ? y : Math.Min(prevY, y), to = prevY < 0 ? y : Math.Max(prevY, y);
                    for (int yy = from; yy <= to; yy++) px[yy * w + x] = c;
                    prevY = y;
                }
            }

            Plot(gaStats.AveragePerGeneration, new Color32(120, 170, 255, 255));
            Plot(gaStats.BestPerGeneration, new Color32(255, 200, 60, 255));
            gaChart.SetPixels32(px);
            gaChart.Apply();
        }

        private void OnDestroy()
        {
            if (gaChart != null) Destroy(gaChart);
        }
    }
}
