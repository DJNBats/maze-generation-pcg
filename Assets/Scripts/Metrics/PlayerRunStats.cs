using System;

namespace MazePCG.Metrics
{
    /// <summary>
    /// Dados de uma tentativa de um jogador (secção 9 do enunciado / R12) e entrada da dificuldade adaptativa.
    /// Numa sessão de teste (<c>MazePCG.Playtesting</c>) inclui o participante, o bloco e a condição; as respostas ao
    /// questionário ficam noutro ficheiro, ligadas por <see cref="RunId"/>.
    /// </summary>
    [Serializable]
    public class PlayerRunStats
    {
        /// <summary>Identificador da tentativa (liga o registo ao questionário respondido a seguir).</summary>
        public string RunId = NewRunId();

        // ---------- sessão de teste (vazio em jogo livre) ----------
        public string Participant = "";
        public string Block = "";
        public string Condition = "free";

        /// <summary>Posição do labirinto na sessão (1 = primeiro); -1 em jogo livre.</summary>
        public int Trial = -1;

        // ---------- labirinto ----------
        public string Generator;
        public string Difficulty;
        public int Width;
        public int Height;
        public int Seed;
        public float DifficultyScore;
        public int SolutionLength;
        public int DeadEnds;
        public int DecisionsOnPath;

        // ---------- desempenho ----------
        public bool Completed;

        /// <summary>A tentativa terminou por ter sido atingido o limite de tempo da sessão de teste.</summary>
        public bool TimedOut;

        public float TimeSeconds;
        public int Moves;
        public int OptimalSteps;
        public int DeadEndEntries;
        public int Backtracks;
        public int UniqueCellsVisited;
        public int Doors;
        public int KeysCollected;

        /// <summary>Tentativas de atravessar uma porta sem a chave.</summary>
        public int LockedDoorBumps;

        /// <summary>Guardas no labirinto (R10).</summary>
        public int Guards;

        /// <summary>Vezes que um guarda detetou o jogador.</summary>
        public int TimesSpotted;

        /// <summary>A tentativa terminou porque um guarda apanhou o jogador.</summary>
        public bool CaughtByGuard;

        /// <summary>Passos ótimos / passos dados (1 = caminho perfeito). 0 se o jogador não chegou à saída.</summary>
        public float Efficiency => Completed && Moves > 0 ? Math.Min(1f, (float)OptimalSteps / Moves) : 0f;

        public static string NewRunId() => Guid.NewGuid().ToString("N").Substring(0, 10);

        public static string CsvHeader =>
            "timestamp,run_id,participant,block,trial,condition,generator,difficulty,width,height,seed," +
            "difficulty_score,solution_length,dead_ends,decisions_on_path," +
            "completed,timed_out,caught,time_s,moves,optimal_steps,efficiency,dead_end_entries,backtracks,unique_cells," +
            "doors,keys_collected,locked_door_bumps,guards,times_spotted";

        public string ToCsv() => string.Join(",",
            Csv.Timestamp(), RunId, Csv.Escape(Participant), Block, Trial >= 0 ? Csv.Num(Trial) : "", Csv.Escape(Condition),
            Csv.Escape(Generator), Csv.Escape(Difficulty), Csv.Num(Width), Csv.Num(Height), Csv.Num(Seed),
            Csv.Num(DifficultyScore, "0.000"), Csv.Num(SolutionLength), Csv.Num(DeadEnds), Csv.Num(DecisionsOnPath),
            Csv.Flag(Completed), Csv.Flag(TimedOut), Csv.Flag(CaughtByGuard), Csv.Num(TimeSeconds, "0.00"), Csv.Num(Moves),
            Csv.Num(OptimalSteps), Csv.Num(Efficiency, "0.000"), Csv.Num(DeadEndEntries), Csv.Num(Backtracks),
            Csv.Num(UniqueCellsVisited), Csv.Num(Doors), Csv.Num(KeysCollected), Csv.Num(LockedDoorBumps),
            Csv.Num(Guards), Csv.Num(TimesSpotted));
    }
}
