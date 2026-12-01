using System;
using System.Globalization;

namespace MazePCG.Metrics
{
    /// <summary>Dados de uma tentativa de um jogador (secção 9 do enunciado / R12) e entrada da dificuldade adaptativa.</summary>
    [Serializable]
    public class PlayerRunStats
    {
        public string Generator;
        public string Difficulty;
        public int Width;
        public int Height;
        public int Seed;
        public bool Completed;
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

        /// <summary>Passos ótimos / passos dados (1 = caminho perfeito).</summary>
        public float Efficiency => Moves > 0 ? Math.Min(1f, (float)OptimalSteps / Moves) : 0f;

        public static string CsvHeader =>
            "timestamp,generator,difficulty,width,height,seed,completed,time_s,moves,optimal_steps,efficiency,dead_end_entries,backtracks,unique_cells,doors,keys_collected,locked_door_bumps,guards,times_spotted,caught";

        public string ToCsv()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Join(",",
                DateTime.Now.ToString("s", c), Generator, Difficulty, Width.ToString(c), Height.ToString(c), Seed.ToString(c),
                Completed ? "1" : "0", TimeSeconds.ToString("0.00", c), Moves.ToString(c), OptimalSteps.ToString(c),
                Efficiency.ToString("0.000", c), DeadEndEntries.ToString(c), Backtracks.ToString(c), UniqueCellsVisited.ToString(c),
                Doors.ToString(c), KeysCollected.ToString(c), LockedDoorBumps.ToString(c),
                Guards.ToString(c), TimesSpotted.ToString(c), CaughtByGuard ? "1" : "0");
        }
    }
}
