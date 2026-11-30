using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// A planilha das partidas: colunas, ordem, formato da região, células vazias, aspas e o arquivo gravado. Partidas
    /// inventadas; nada lê nem grava o histórico de verdade.
    /// </summary>
    public class MatchCsvTests
    {
        private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");
        private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

        private static MatchRecord Full(DateTime ended, string game = "cs2", double fps = 143.6)
        {
            var report = new MatchReport
            {
                Game = game,
                Duration = TimeSpan.FromMinutes(32.5),
                Culprits = new List<Culprit> { new Culprit { Name = "programa-a" }, new Culprit { Name = "programa-b" } },
                Frames = new FrameReport { Frames = (int)(fps * 1800), AverageFps = fps, Low1Fps = 92.4, Low01Fps = 61.2, MedianMs = 7, StutterCount = 6, Worst = new List<Stutter>() },
                Network = new NetworkReport { Samples = 1900, InternetMedian = 21, Jitter = 2.46, LossPercent = 0.5, GatewayMedian = 2, Wifi = true, Spikes = new List<NetSpike>() },
                CpuSpeed = new CpuSpeedReport { AveragePerformance = 97.2, MeasuredSeconds = 1900, LimitedSeconds = 95, Worst = new List<CpuSlowdown>() }
            };
            var settings = new MatchSettings { PointerSpeed = 10, PowerPlan = PowerPlanOption.AltoDesempenho, FpsCap = 141, CalmBackground = true, Resolution = "1280x960" };
            MatchRecord r = MatchRecord.From(report, settings, ended);
            r.AppVersion = "1.25.0";
            return r;
        }

        private static string[] Lines(string csv)
        {
            return csv.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        [Fact]
        public void OneLinePerMatchFromTheOldestWithTheHeaderFirst()
        {
            var t = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
            var newestFirst = new List<MatchRecord> { Full(t.AddHours(2), "r5apex"), Full(t.AddHours(1), "valorant"), Full(t, "cs2") };
            string[] lines = Lines(MatchCsv.Build(newestFirst, Brazil));
            Assert.Equal(4, lines.Length);
            Assert.StartsWith(L.T("Data;Jogo;Duração (min);FPS médio", "Date;Game;Duration (min);Average FPS"), lines[0]);
            Assert.Contains(";cs2;", lines[1]);
            Assert.Contains(";valorant;", lines[2]);
            Assert.Contains(";r5apex;", lines[3]);
            int columns = MatchCsv.Header().Length;
            foreach (string line in lines) Assert.Equal(columns, line.Split(';').Length);
        }

        [Fact]
        public void NumbersFollowTheWindowsRegion()
        {
            var r = Full(new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc));
            string[] br = MatchCsv.Row(r, Brazil), us = MatchCsv.Row(r, Us);
            Assert.Equal("32,5", br[2]);
            Assert.Equal("32.5", us[2]);
            Assert.Equal("144", br[3]);   // FPS médio arredondado
            Assert.Equal("92", br[4]);
            Assert.Equal("61", br[5]);
            Assert.Equal("6", br[6]);
            Assert.Equal("2,5", br[9]);  // jitter com uma casa
            Assert.Equal("0,5", br[10]);
            Assert.Equal(";", MatchCsv.Separator(Brazil));
            Assert.Equal(",", MatchCsv.Separator(Us));
            Assert.Contains(",cs2,", Lines(MatchCsv.Build(new[] { r }, Us))[1]);
        }

        [Fact]
        public void EveryColumnHasTheValueOfTheMatch()
        {
            var ended = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
            string[] row = MatchCsv.Row(Full(ended), Us);
            string[] header = MatchCsv.Header();
            Assert.Equal(header.Length, row.Length);
            Func<string, string> cell = name => row[Array.IndexOf(header, name)];
            Assert.Equal(ended.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), row[0]);
            Assert.Equal("cs2", cell(L.T("Jogo", "Game")));
            Assert.Equal("21", cell(L.T("Ping (ms)", "Ping (ms)")));
            Assert.Equal(L.T("sim", "yes"), cell("Wi-Fi"));
            Assert.Equal("97", cell(L.T("Velocidade do processador (%)", "CPU speed (%)")));
            Assert.Equal("5", cell(L.T("Processador freado (% do tempo)", "CPU throttled (% of the time)")));
            Assert.Equal("2", cell(L.T("Programas pesando", "Programs weighing")));
            Assert.Equal("141", cell(L.T("Limite de FPS", "FPS limit")));
            Assert.Equal(MatchComparison.Resolution("1280x960"), cell(L.T("Resolução", "Resolution")));
            Assert.Equal(MatchComparison.Plan(PowerPlanOption.AltoDesempenho), cell(L.T("Plano de energia", "Power plan")));
            Assert.Equal(L.T("sim", "yes"), cell(L.T("Segundo plano calmo", "Calm background")));
            Assert.Equal(L.T("não", "no"), cell(L.T("Prioridade alta do jogo", "High game priority")));
            Assert.Equal("1.25.0", cell(L.T("Versão do app", "App version")));
            Assert.Equal("", cell(L.T("Anotação", "Note")));

            // A anotação vai na última coluna, com aspas quando tem o separador.
            MatchRecord noted = Full(ended);
            noted.Note = "troquei o mouse, servidor SP";
            string[] usRow = MatchCsv.Row(noted, Us);
            Assert.Equal("troquei o mouse, servidor SP", usRow[usRow.Length - 1]);
            Assert.EndsWith(",\"troquei o mouse, servidor SP\"", Lines(MatchCsv.Build(new[] { noted }, Us))[1]);
            // Travadinhas por hora, pelo tempo dos quadros medidos (como no Antes e depois).
            Assert.Equal("12", cell(L.T("Travadinhas por hora", "Stutters per hour")));
        }

        [Fact]
        public void WhatWasNotMeasuredStaysEmpty()
        {
            var r = new MatchRecord { Game = "cs2", Ended = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc), DurationSeconds = 600 };
            string[] row = MatchCsv.Row(r, Brazil);
            Assert.Equal("cs2", row[1]);
            Assert.Equal("10", row[2]);
            for (int i = 3; i < row.Length; i++)
                if (i != 14) Assert.True(row[i] == "", MatchCsv.Header()[i] + " deveria estar vazio: " + row[i]);
            Assert.Equal("0", row[14]); // nenhum programa pesou

            // Rede medida sem nenhuma resposta: ping vazio, não -1.
            r.Network = new NetworkReport { InternetMedian = -1, Spikes = new List<NetSpike>() };
            Assert.Equal("", MatchCsv.Row(r, Brazil)[8]);
        }

        [Fact]
        public void CellsWithTheSeparatorQuotesOrFormulasAreSafe()
        {
            Assert.Equal("cs2", MatchCsv.Cell("cs2", ";"));
            Assert.Equal("\"jogo;com;ponto\"", MatchCsv.Cell("jogo;com;ponto", ";"));
            Assert.Equal("jogo,com,vírgula", MatchCsv.Cell("jogo,com,vírgula", ";"));
            Assert.Equal("\"jogo,com,vírgula\"", MatchCsv.Cell("jogo,com,vírgula", ","));
            Assert.Equal("\"diz \"\"oi\"\"\"", MatchCsv.Cell("diz \"oi\"", ";"));
            Assert.Equal("'=cmd()", MatchCsv.Cell("=cmd()", ";"));
            Assert.Equal("'+x", MatchCsv.Cell("+x", ";"));
            Assert.Equal("'@x", MatchCsv.Cell("@x", ";"));
            Assert.Equal("'-jogo", MatchCsv.Cell("-jogo", ";"));
            Assert.Equal("-3", MatchCsv.Cell("-3", ";")); // número negativo continua número
            Assert.Equal("", MatchCsv.Cell(null, ";"));
        }

        [Fact]
        public void SeparatorIsTheRegionsEvenWhenItIsAlsoTheDecimalComma()
        {
            // O Excel abre o CSV pelo separador de lista do Windows: trocar por outro deslocaria as colunas. Os números
            // com vírgula vão entre aspas, e o Excel os lê inteiros.
            var odd = (CultureInfo)CultureInfo.GetCultureInfo("pt-BR").Clone();
            odd.TextInfo.ListSeparator = ",";
            Assert.Equal(",", MatchCsv.Separator(odd));
            string[] lines = Lines(MatchCsv.Build(new[] { Full(new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc)) }, odd));
            Assert.Contains(",cs2,\"32,5\",144,", lines[1]);
            Assert.Contains("\"0,1% low\"", lines[0]); // o cabeçalho com vírgula também
            odd.TextInfo.ListSeparator = " "; // em branco: vírgula
            Assert.Equal(",", MatchCsv.Separator(odd));
        }

        [Fact]
        public void FailedSaveKeepsTheOldFileAndLeavesNoTmp()
        {
            using (var temp = new TempFolder())
            {
                string path = temp.File("partidas.csv");
                File.WriteAllText(path, "antigo");
                var r = Full(new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc));
                // Como o Excel com o arquivo aberto: ninguém mais pode trocá-lo.
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Assert.ThrowsAny<IOException>(() => MatchCsv.Save(path, new[] { r }, Brazil));
                Assert.Equal("antigo", File.ReadAllText(path));
                Assert.False(File.Exists(path + ".tmp"), "sobrou o .tmp");

                // Solto, grava normalmente por cima.
                MatchCsv.Save(path, new[] { r }, Brazil);
                Assert.Contains("cs2", File.ReadAllText(path));
                Assert.False(File.Exists(path + ".tmp"));
            }
        }

        [Fact]
        public void SavedFileIsUtf8WithBomAndReplacesAnOldOne()
        {
            using (var temp = new TempFolder())
            {
                string path = temp.File("partidas.csv");
                File.WriteAllText(path, "antigo");
                var r = Full(new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc), "Jogo Ação");
                MatchCsv.Save(path, new[] { r }, Brazil);
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "sem BOM");
                string text = File.ReadAllText(path, Encoding.UTF8);
                Assert.DoesNotContain("antigo", text);
                Assert.Contains("Jogo Ação", text);
                Assert.False(File.Exists(path + ".tmp"));
            }
        }

        [Fact]
        public void SuggestedFileNameHasTheDate()
        {
            string name = MatchCsv.DefaultFileName(new DateTime(2026, 11, 30, 15, 0, 0));
            Assert.EndsWith("-2026-11-30.csv", name);
            Assert.StartsWith("MouseModes-", name);
            Assert.Equal(-1, name.IndexOfAny(Path.GetInvalidFileNameChars()));

            // Filtrado por um jogo: ele vai no nome, sem caracteres que o Windows não aceita.
            string filtered = MatchCsv.DefaultFileName(new DateTime(2026, 11, 30), "jogo: com/barra?");
            Assert.EndsWith("-jogo__com_barra_-2026-11-30.csv", filtered);
            Assert.Equal(-1, filtered.IndexOfAny(Path.GetInvalidFileNameChars()));
            Assert.Contains("-cs2-2026-11-30", MatchCsv.DefaultFileName(new DateTime(2026, 11, 30), "cs2"));
        }
    }
}
