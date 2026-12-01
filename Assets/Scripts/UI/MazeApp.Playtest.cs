using System;
using System.IO;
using System.Linq;
using MazePCG.Difficulty;
using MazePCG.Generation.SearchBased;
using MazePCG.Metrics;
using MazePCG.Playtesting;
using UnityEngine;

namespace MazePCG.UI
{
    /// <summary>
    /// Testes com jogadores (R12): sessão guiada para um participante. O investigador escolhe o ID e os blocos; a partir
    /// daí o painel só mostra o labirinto atual, o questionário depois de cada labirinto e o questionário final.
    /// Os nomes dos geradores e as métricas ficam escondidos para não influenciar as respostas.
    /// Registos em Experiments/playtests: playtests.csv (desempenho), questionnaire.csv e participants.csv.
    /// </summary>
    public partial class MazeApp
    {
        private static readonly string[] LikertLabels = { "1", "2", "3", "4", "5" };

        private PlaytestSession session;
        private readonly PlaytestOptions playtestOptions = new PlaytestOptions();
        private string participantId = "P01";
        private string playtestDir;
        private bool confirmEndSession;

        /// <summary>
        /// Ações que mudam o que o painel desenha correm no Update seguinte, para o IMGUI não ver um número diferente
        /// de controlos entre o evento de Layout e o de Repaint.
        /// </summary>
        private Action deferred;

        private string QuestionnairePath => Path.Combine(playtestDir, PlaytestFiles.Questionnaire);
        private string ParticipantsPath => Path.Combine(playtestDir, PlaytestFiles.Participants);

        private void InitPlaytest()
        {
            playtestDir = Path.GetDirectoryName(playLogPath);
            participantId = PlaytestFiles.NextParticipantId(playtestDir);
        }

        private void RunDeferred()
        {
            var action = deferred;
            deferred = null;
            action?.Invoke();
        }

        // =====================================================================================================
        // Fluxo da sessão
        // =====================================================================================================

        private void StartSession()
        {
            if (generationTask != null || session != null) return;
            StopAnimation();
            StopPlaying();
            adaptiveMode = false;
            lastRun = null;
            message = "";
            confirmEndSession = false;
            scroll = Vector2.zero;

            session = new PlaytestSession(participantId, playtestOptions);
            if (session.Phase == PlaytestPhase.Playing) StartTrialGeneration();
        }

        private void StartTrialGeneration()
        {
            var t = session?.Trial;
            if (t == null) return;

            // os parâmetros vêm do plano da sessão (sobrepõem-se aos do painel principal)
            generatorType = t.Generator;
            fitnessType = t.Fitness;
            width = height = t.Size;
            seedText = t.Seed.ToString();
            braid = t.Braid;
            placement = t.Placement;
            doors = t.Doors;
            guardCount = t.Guards;
            keysFarFromPath = true;
            useDifficulty = false;

            DifficultyProfile profile = t.Adaptive ? session.Adaptive.CurrentProfile()
                : t.Level.HasValue ? DifficultyPresets.Get(t.Level.Value)
                : null;
            // configuração do GA por omissão: igual para todos os participantes
            StartGeneration(profile, new GeneticConfig());
        }

        private void UpdatePlaytest()
        {
            if (session == null || session.Phase != PlaytestPhase.Playing || player == null || !player.Running) return;
            float limit = session.Options.TimeLimitSeconds;
            if (limit > 0f && player.Elapsed >= limit) player.TimeOut();
        }

        private void SubmitMazeQuestionnaire()
        {
            if (session == null || !session.MazeQuestionnaireComplete) return;
            AppendPlaytestRow(QuestionnairePath, PlaytestSession.MazeCsvHeader, session.MazeCsvRow());
            scroll = Vector2.zero;
            if (session.NextTrial()) StartTrialGeneration();
            else StopPlaying();
        }

        private void SubmitFinalQuestionnaire()
        {
            if (session == null || !session.FinalQuestionnaireComplete) return;
            AppendPlaytestRow(ParticipantsPath, PlaytestSession.FinalCsvHeader, session.FinalCsvRow());
            session.Finish();
            scroll = Vector2.zero;
        }

        /// <summary>O investigador termina mais cedo: a tentativa em curso não conta e passa-se ao questionário final.</summary>
        private void EndSessionEarly()
        {
            if (session == null) return;
            confirmEndSession = false;
            var s = session;
            session = null; // a desistência gravada a seguir fica sem questionário (não entra na análise)
            StopPlaying();
            session = s;
            session.SkipToFinal();
            scroll = Vector2.zero;
        }

        private void CloseSession()
        {
            session = null;
            confirmEndSession = false;
            scroll = Vector2.zero;
            message = "";
            participantId = PlaytestFiles.NextParticipantId(playtestDir);
        }

        private void AppendPlaytestRow(string path, string header, string row)
        {
            try
            {
                Csv.AppendRow(path, header, row);
            }
            catch (Exception e)
            {
                message = "Não foi possível gravar as respostas: " + e.Message;
                Debug.LogWarning(message);
            }
        }

        // =====================================================================================================
        // Interface
        // =====================================================================================================

        /// <summary>Secção do painel principal para preparar e iniciar uma sessão.</summary>
        private void DrawPlaytestSetup()
        {
            Header("Teste com jogadores (R12)");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Participante", GUILayout.Width(90));
            participantId = GUILayout.TextField(participantId, 12, GUILayout.Width(80));
            GUILayout.EndHorizontal();

            playtestOptions.Practice = GUILayout.Toggle(playtestOptions.Practice, " Labirinto de treino (não conta)");
            playtestOptions.Generators = GUILayout.Toggle(playtestOptions.Generators, " A: 4 geradores, 20×20, sem portas nem guardas");
            playtestOptions.Levels = GUILayout.Toggle(playtestOptions.Levels, " B: níveis Fácil, Médio e Difícil");
            playtestOptions.Adaptive = GUILayout.Toggle(playtestOptions.Adaptive, $" C: {playtestOptions.AdaptiveTrials} labirintos com dificuldade adaptativa");

            int count = PlaytestPlan.Build(participantId, playtestOptions).Count;
            GUILayout.Label($"{count} labirintos (ordem contrabalançada pelo nº do participante), máx. " +
                            $"{playtestOptions.TimeLimitSeconds / 60f:0} min cada, questionário depois de cada um e no fim.", Small());

            GUI.enabled = generationTask == null && experimentTask == null && count > 0 && !string.IsNullOrWhiteSpace(participantId);
            if (GUILayout.Button("Iniciar sessão", GUILayout.Height(28))) deferred = StartSession;
            GUI.enabled = true;
            GUILayout.Label("Durante a sessão o painel mostra só o jogo e os questionários. Protocolo em docs/playtests/PROTOCOLO.md.", Small());
        }

        private void DrawPlaytestPanel(float screenH)
        {
            GUI.Box(new Rect(10, 10, PanelWidth, screenH - 20), GUIContent.none);
            GUILayout.BeginArea(new Rect(18, 16, PanelWidth - 16, screenH - 32));
            scroll = GUILayout.BeginScrollView(scroll);

            Header("Teste com jogadores");
            GUILayout.Label($"Participante {session.Participant}", Small());

            switch (session.Phase)
            {
                case PlaytestPhase.Playing: DrawSessionPlaying(); break;
                case PlaytestPhase.MazeQuestionnaire: DrawMazeQuestionnaire(); break;
                case PlaytestPhase.FinalQuestionnaire: DrawFinalQuestionnaire(); break;
                default: DrawSessionDone(); break;
            }

            if (!string.IsNullOrEmpty(message) && message.StartsWith("Não foi possível")) GUILayout.Label($"<color=#f66>{message}</color>", Small());

            if (session.Phase == PlaytestPhase.Playing || session.Phase == PlaytestPhase.MazeQuestionnaire)
            {
                GUILayout.Space(24);
                DrawEndSessionButton();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawSessionPlaying()
        {
            var t = session.Trial;
            GUILayout.Label($"<b>Labirinto {t.Index + 1} de {session.Trials.Count}</b>" + (t.IsPractice ? "  (treino)" : ""), Rich());
            GUILayout.Label("Leva a esfera roxa da entrada (verde) até à saída (vermelha) com as setas ou WASD. " +
                            "O tempo começa no primeiro movimento.", Small());

            if (generationTask != null)
            {
                GUILayout.Label("A preparar o labirinto…");
                return;
            }

            if (locks.Count > 0) GUILayout.Label("Há portas trancadas: cada chave (losango) abre a porta da mesma cor.", Small());
            if (guardLayout.Count > 0) GUILayout.Label("Há guardas: ficam vermelhos quando te veem e, se te apanharem, o labirinto termina.", Small());

            if (player != null && player.Running)
            {
                var s = player.Stats;
                float limit = session.Options.TimeLimitSeconds;
                GUILayout.Label($"Tempo {s.TimeSeconds:0} s" + (limit > 0f ? $" (máx. {limit:0} s)" : "") +
                                $" · movimentos {s.Moves}" + (s.Doors > 0 ? $" · chaves {s.KeysCollected}/{s.Doors}" : ""), Rich());
                GUILayout.Space(8);
                if (GUILayout.Button("Desistir deste labirinto")) deferred = () => player.GiveUp();
            }
            else
            {
                // a geração falhou (ver a Console): permite tentar outra vez
                if (!string.IsNullOrEmpty(message)) GUILayout.Label(message, Small());
                if (GUILayout.Button("Gerar o labirinto outra vez")) deferred = StartTrialGeneration;
            }
        }

        private void DrawMazeQuestionnaire()
        {
            var t = session.Trial;
            var s = session.LastRun;
            GUILayout.Label($"<b>Labirinto {t.Index + 1} de {session.Trials.Count}</b>" + (t.IsPractice ? "  (treino)" : ""), Rich());
            if (s != null)
            {
                string result = s.Completed ? "<color=#7f7>Saída encontrada!</color>"
                    : s.CaughtByGuard ? "<color=#f66>Apanhado por um guarda</color>"
                    : s.TimedOut ? "<color=#fa5>Tempo esgotado</color>"
                    : "Desististe";
                GUILayout.Label($"{result} · {s.TimeSeconds:0} s · {s.Moves} movimentos", Rich());
            }

            GUILayout.Space(6);
            GUILayout.Label("Sobre este labirinto, responde de 1 a 5:", Rich());
            for (int i = 0; i < PlaytestQuestions.PerMaze.Length; i++)
                session.MazeAnswers[i] = Likert(PlaytestQuestions.PerMaze[i], session.MazeAnswers[i]);

            GUILayout.Space(4);
            GUILayout.Label("Comentário (opcional)", Small());
            session.MazeComment = GUILayout.TextArea(session.MazeComment, 400, GUILayout.Height(48));

            GUI.enabled = session.MazeQuestionnaireComplete;
            if (GUILayout.Button(session.HasNextTrial ? "Seguinte labirinto" : "Questionário final", GUILayout.Height(30)))
                deferred = SubmitMazeQuestionnaire;
            GUI.enabled = true;
            if (!session.MazeQuestionnaireComplete) GUILayout.Label("Responde a todas as perguntas para continuar.", Small());
        }

        private void DrawFinalQuestionnaire()
        {
            GUILayout.Label("<b>Questionário final</b>", Rich());
            GUILayout.Label("Para terminar, responde de 1 a 5:", Small());
            for (int i = 0; i < PlaytestQuestions.Final.Length; i++)
            {
                var q = PlaytestQuestions.Final[i];
                if (session.IsApplicable(q)) session.FinalAnswers[i] = Likert(q, session.FinalAnswers[i]);
            }

            var candidates = session.FavouriteCandidates;
            if (candidates.Count > 0)
            {
                GUILayout.Space(6);
                GUILayout.Label($"Dos labirintos sem portas nem guardas ({candidates[0].Index + 1} a {candidates[candidates.Count - 1].Index + 1}), " +
                                "de qual gostaste mais?", Rich());
                var labels = candidates.Select(c => $"Nº {c.Index + 1}").ToArray();
                int selected = candidates.FindIndex(c => c.Index == session.FavouriteTrial);
                selected = GUILayout.Toolbar(selected, labels);
                if (selected >= 0) session.FavouriteTrial = candidates[selected].Index;
            }

            GUILayout.Space(4);
            GUILayout.Label("Comentários ou sugestões (opcional)", Small());
            session.FinalComment = GUILayout.TextArea(session.FinalComment, 600, GUILayout.Height(60));

            GUI.enabled = session.FinalQuestionnaireComplete;
            if (GUILayout.Button("Concluir", GUILayout.Height(30))) deferred = SubmitFinalQuestionnaire;
            GUI.enabled = true;
            if (!session.FinalQuestionnaireComplete) GUILayout.Label("Responde a todas as perguntas para concluir.", Small());
        }

        private void DrawSessionDone()
        {
            GUILayout.Space(8);
            GUILayout.Label("<b><size=15>Obrigado pela participação!</size></b>", Rich());
            GUILayout.Label($"{session.RunsRecorded} labirintos registados. Respostas em:\n{playtestDir}", Small());
            if (GUILayout.Button("Abrir pasta dos registos"))
            {
                try
                {
                    Application.OpenURL(new Uri(playtestDir).AbsoluteUri);
                }
                catch (Exception e)
                {
                    Debug.LogWarning(e.Message);
                }
            }
            if (GUILayout.Button("Voltar ao painel principal", GUILayout.Height(28))) deferred = CloseSession;
        }

        private void DrawEndSessionButton()
        {
            if (!confirmEndSession)
            {
                if (GUILayout.Button("Terminar a sessão mais cedo (investigador)")) deferred = () => confirmEndSession = true;
                return;
            }

            GUILayout.Label("Terminar já? As respostas dadas ficam gravadas e segue-se o questionário final.", Small());
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Sim, terminar")) deferred = EndSessionEarly;
            if (GUILayout.Button("Continuar")) deferred = () => confirmEndSession = false;
            GUILayout.EndHorizontal();
        }

        /// <summary>Pergunta de Likert: botões 1–5 (nenhum selecionado enquanto não houver resposta).</summary>
        private static int Likert(LikertQuestion q, int answer)
        {
            GUILayout.Space(4);
            GUILayout.Label(q.Text, Rich());
            int selected = GUILayout.Toolbar(answer - 1, LikertLabels);
            GUILayout.Label($"1 = {q.Low}   ·   5 = {q.High}", Small());
            return selected + 1;
        }
    }
}
