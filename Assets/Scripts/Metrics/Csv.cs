using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MazePCG.Metrics
{
    /// <summary>Escrita e leitura simples de CSV (registos do jogo e dos testes com jogadores).</summary>
    public static class Csv
    {
        private static readonly char[] Special = { ',', '"', '\n', '\r' };

        /// <summary>Põe o campo entre aspas se tiver vírgulas, aspas ou mudanças de linha (RFC 4180).</summary>
        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            if (value.IndexOfAny(Special) < 0) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>Texto livre numa só linha (os comentários dos questionários não podem partir a linha do CSV).</summary>
        public static string SingleLine(string value) =>
            string.IsNullOrEmpty(value) ? "" : value.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();

        public static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

        public static string Num(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        public static string Flag(bool value) => value ? "1" : "0";

        /// <summary>Resposta Likert: 1..5, ou vazio se não foi respondida / não se aplica.</summary>
        public static string Answer(int value) => value > 0 ? Num(value) : "";

        public static string Timestamp() => DateTime.Now.ToString("s", CultureInfo.InvariantCulture);

        /// <summary>
        /// Acrescenta uma linha a <paramref name="path"/>. Se o ficheiro já existir com outro cabeçalho (formato antigo),
        /// é guardado à parte (<c>.old-AAAAMMDDhhmmss.csv</c>) e começa-se um ficheiro novo.
        /// </summary>
        public static void AppendRow(string path, string header, string row)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(path))
            {
                string first;
                using (var r = new StreamReader(path)) first = r.ReadLine();
                if (first != header)
                    File.Move(path, Path.ChangeExtension(path, $".old-{DateTime.Now:yyyyMMddHHmmss}.csv"));
            }

            bool writeHeader = !File.Exists(path);
            using (var w = new StreamWriter(path, true, new UTF8Encoding(false)))
            {
                if (writeHeader) w.WriteLine(header);
                w.WriteLine(row);
            }
        }

        /// <summary>Divide uma linha de CSV respeitando campos entre aspas.</summary>
        public static List<string> Split(string line)
        {
            var fields = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch != '"') sb.Append(ch);
                    else if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else quoted = false;
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { fields.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            fields.Add(sb.ToString());
            return fields;
        }
    }
}
