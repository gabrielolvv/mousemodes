using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MouseModes
{
    /// <summary>
    /// As partidas do histórico numa planilha (CSV), uma por linha, da mais antiga para a mais nova, para comparar fora do
    /// app. Separador e vírgula decimal da região do Windows (";" e "," no Brasil), para o Excel abrir certo com dois
    /// cliques; UTF-8 com BOM, para os acentos. Célula vazia = não medido.
    /// </summary>
    public static class MatchCsv
    {
        /// <summary>"MouseModes-partidas-2026-11-30.csv" ou, filtrado por um jogo, "MouseModes-partidas-cs2-2026-11-30.csv".</summary>
        internal static string DefaultFileName(DateTime now, string game = null)
        {
            var safe = new StringBuilder();
            foreach (char c in game ?? "")
            {
                if (safe.Length >= 40) break;
                safe.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            }
            return L.T("MouseModes-partidas-", "MouseModes-matches-") + (safe.Length > 0 ? safe + "-" : "") +
                   now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv";
        }

        internal static string[] Header()
        {
            return new[]
            {
                L.T("Data", "Date"), L.T("Jogo", "Game"), L.T("Duração (min)", "Duration (min)"),
                L.T("FPS médio", "Average FPS"), "1% low", L.T("0,1% low", "0.1% low"), L.T("Travadinhas", "Stutters"), L.T("Travadinhas por hora", "Stutters per hour"),
                L.T("Ping (ms)", "Ping (ms)"), L.T("Jitter (ms)", "Jitter (ms)"), L.T("Perda (%)", "Loss (%)"), "Wi-Fi",
                L.T("Velocidade do processador (%)", "CPU speed (%)"), L.T("Processador freado (% do tempo)", "CPU throttled (% of the time)"),
                L.T("Programas pesando", "Programs weighing"),
                L.T("Limite de FPS", "FPS limit"), L.T("Resolução", "Resolution"), L.T("Plano de energia", "Power plan"),
                L.T("Segundo plano calmo", "Calm background"), L.T("Prioridade alta do jogo", "High game priority"),
                L.T("Configurações próprias do jogo", "Game's own settings"), L.T("Versão do app", "App version"),
                L.T("Anotação", "Note")
            };
        }

        /// <summary>A planilha inteira, com o cabeçalho, no formato da região <paramref name="culture"/>.</summary>
        public static string Build(IList<MatchRecord> records, CultureInfo culture)
        {
            string sep = Separator(culture);
            var text = new StringBuilder();
            AppendRow(text, Header(), sep);
            var ordered = new List<MatchRecord>();
            if (records != null)
                foreach (MatchRecord r in records)
                    if (r != null) ordered.Add(r);
            ordered.Sort((a, b) => a.Ended.CompareTo(b.Ended)); // duas partidas com a mesma data são raras, e a ordem entre elas não importa
            foreach (MatchRecord r in ordered) AppendRow(text, Row(r, culture), sep);
            return text.ToString();
        }

        /// <summary>
        /// Grava a planilha em UTF-8 com BOM. Primeiro num .tmp ao lado, que depois toma o lugar do arquivo de uma vez
        /// (File.Replace): um erro no meio (disco cheio, o arquivo antigo aberto no Excel) deixa o antigo como estava e
        /// não deixa o .tmp para trás.
        /// </summary>
        public static void Save(string path, IList<MatchRecord> records, CultureInfo culture)
        {
            string tmp = path + ".tmp";
            try
            {
                File.WriteAllText(tmp, Build(records, culture), new UTF8Encoding(true));
                if (File.Exists(path)) File.Replace(tmp, path, null, true);
                else File.Move(tmp, path);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>
        /// O separador de lista da região, que é o que o Excel usa para abrir o CSV com dois cliques ("," se vier vazio).
        /// Quando ele é igual à vírgula decimal, os números com vírgula saem entre aspas (Cell) e o Excel lê certo.
        /// </summary>
        internal static string Separator(CultureInfo culture)
        {
            string list = culture.TextInfo.ListSeparator;
            return string.IsNullOrEmpty(list) || list.Trim().Length == 0 ? "," : list;
        }

        internal static string[] Row(MatchRecord r, CultureInfo culture)
        {
            FrameReport f = r.Frames;
            NetworkReport n = r.Network;
            CpuSpeedReport c = r.CpuSpeed;
            MatchSettings s = r.Settings;
            return new[]
            {
                r.Ended.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                r.Game ?? "",
                Number(r.DurationSeconds / 60, "0.#", culture),
                f != null ? Number(f.AverageFps, "0", culture) : "",
                f != null ? Number(f.Low1Fps, "0", culture) : "",
                f != null ? Number(f.Low01Fps, "0", culture) : "",
                f != null ? f.StutterCount.ToString(CultureInfo.InvariantCulture) : "",
                f != null && MatchComparison.FrameSeconds(f) > 0
                    ? Number(MatchComparison.PerHour(f.StutterCount, MatchComparison.FrameSeconds(f)), "0.#", culture) : "",
                n != null && n.InternetMedian >= 0 ? n.InternetMedian.ToString(CultureInfo.InvariantCulture) : "",
                n != null ? Number(n.Jitter, "0.#", culture) : "",
                n != null ? Number(n.LossPercent, "0.#", culture) : "",
                n != null ? YesNo(n.Wifi) : "",
                c != null && c.MeasuredSeconds > 0 ? Number(c.AveragePerformance, "0", culture) : "",
                c != null && c.MeasuredSeconds > 0 ? Number(MatchComparison.LimitedPercent(c), "0", culture) : "",
                (r.Culprits != null ? r.Culprits.Count : 0).ToString(CultureInfo.InvariantCulture),
                s != null ? MatchComparison.Fps(s.FpsCap) : "",
                s != null ? MatchComparison.Resolution(s.Resolution) : "",
                s != null ? MatchComparison.Plan(s.PowerPlan) : "",
                s != null ? YesNo(s.CalmBackground) : "",
                s != null ? YesNo(s.BoostGamePriority) : "",
                s != null ? YesNo(s.OwnProfile) : "",
                r.AppVersion ?? "",
                r.Note ?? ""
            };
        }

        private static string Number(double value, string format, CultureInfo culture)
        {
            return double.IsNaN(value) || double.IsInfinity(value) ? "" : value.ToString(format, culture);
        }

        private static string YesNo(bool value)
        {
            return value ? L.T("sim", "yes") : L.T("não", "no");
        }

        private static void AppendRow(StringBuilder text, string[] cells, string sep)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) text.Append(sep);
                text.Append(Cell(cells[i], sep));
            }
            text.Append("\r\n");
        }

        /// <summary>
        /// Uma célula: entre aspas quando tem o separador, aspas ou quebra de linha. Texto que começa com = + - @ ganha um
        /// apóstrofo antes, para a planilha não o ler como fórmula (o nome do jogo vem do processo, não do app).
        /// </summary>
        internal static string Cell(string value, string sep)
        {
            if (string.IsNullOrEmpty(value)) return "";
            char first = value[0];
            if (first == '=' || first == '+' || first == '@' || (first == '-' && !IsNumber(value))) value = "'" + value;
            if (value.Contains(sep) || value.IndexOf('"') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0)
                value = "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        private static bool IsNumber(string value)
        {
            double ignored;
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out ignored) ||
                   double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out ignored);
        }
    }
}
