using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// Histórico do Raio-X numa pasta temporária: partidas inventadas, gravadas e lidas de volta. Nada aqui lê nem grava o
    /// histórico de verdade (%APPDATA%).
    /// </summary>
    public class MatchHistoryTests : IDisposable
    {
        private readonly TempFolder temp = new TempFolder();

        public MatchHistoryTests()
        {
            MatchHistory.FolderOverride = temp.File("history");
        }

        public void Dispose()
        {
            MatchHistory.FolderOverride = null;
            temp.Dispose();
        }

        private static MatchSettings Settings(bool calm = false, int fpsCap = 0)
        {
            return new MatchSettings { PointerSpeed = 10, PowerPlan = PowerPlanOption.AltoDesempenho, FpsCap = fpsCap, CalmBackground = calm };
        }

        private static MatchRecord Match(string game, DateTime ended, double minutes = 30, double fps = 144, int stutters = 6,
                                         int ping = 20, MatchSettings settings = null)
        {
            var report = new MatchReport
            {
                Game = game,
                Duration = TimeSpan.FromMinutes(minutes),
                Culprits = new List<Culprit> { new Culprit { Name = "chrome", AveragePercent = 4, PeakPercent = 30, IoBytes = 1 } },
                Frames = new FrameReport
                {
                    Frames = (int)(fps * minutes * 60), AverageFps = fps, Low1Fps = fps * 0.6, Low01Fps = fps * 0.4, MedianMs = 1000 / fps, StutterCount = stutters,
                    Worst = new List<Stutter> { new Stutter { At = 61, Ms = 85, Cause = "nessa hora o chrome usava 30% do processador" } },
                    FromDriver = true
                },
                Network = new NetworkReport
                {
                    Samples = 1800, InternetMedian = ping, Jitter = 2.5, LossPercent = 0.5, GatewayMedian = 2, Verdict = NetVerdict.Stable,
                    SpikeCount = 1, Spikes = new List<NetSpike> { new NetSpike { At = 120, Seconds = 3, PeakMs = 140, Busy = "steam", BusyBytes = 5 } }
                },
                CpuSpeed = new CpuSpeedReport
                {
                    AveragePerformance = 97, MeasuredSeconds = 1800, LimitedSeconds = 90, LowestLimit = 70,
                    Worst = new List<CpuSlowdown> { new CpuSlowdown { At = 300, Seconds = 90, LowestLimit = 70, OnBattery = false } }
                }
            };
            return MatchRecord.From(report, settings ?? Settings(), ended);
        }

        [Fact]
        public void SavedMatchComesBackWithEverythingTheReportShows()
        {
            var ended = new DateTime(2026, 11, 16, 21, 40, 12, DateTimeKind.Utc);
            MatchRecord saved = Match("cs2", ended, settings: Settings(calm: true, fpsCap: 144));
            string path = MatchHistory.Save(saved);

            Assert.Equal(Path.Combine(MatchHistory.Folder, "20261116-214012-cs2.xml"), path);
            Assert.False(File.Exists(path + ".tmp"));
            MatchRecord back = Assert.Single(MatchHistory.Load());
            Assert.Equal(path, back.FilePath);
            Assert.Equal(ended, back.Ended.ToUniversalTime());
            Assert.Equal(MatchRecord.CurrentSchema, back.Schema);

            MatchReport report = back.ToReport();
            Assert.Equal("cs2", report.Game);
            Assert.Equal(TimeSpan.FromMinutes(30), report.Duration);
            Assert.Equal("chrome", report.Culprits[0].Name);
            Assert.Equal(144, report.Frames.AverageFps);
            Assert.True(report.Frames.FromDriver);
            Assert.Equal(85, report.Frames.Worst[0].Ms);
            Assert.Equal(20, report.Network.InternetMedian);
            Assert.Equal("steam", report.Network.Spikes[0].Busy);
            Assert.Equal(90, report.CpuSpeed.Worst[0].Seconds);
            Assert.NotNull(report.Bursts);
            Assert.NotNull(report.CpuBursts);
            Assert.True(back.Settings.CalmBackground);
            Assert.Equal(144, back.Settings.FpsCap);
            Assert.Equal(PowerPlanOption.AltoDesempenho, back.Settings.PowerPlan);
        }

        [Fact]
        public void ThrottlingOnBatteryStillExplainsItselfWhenReadFromTheHistory()
        {
            MatchRecord saved = Match("cs2", new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc));
            saved.CpuSpeed.LimitedSeconds = 90;
            saved.CpuSpeed.All = new List<CpuSlowdown> { new CpuSlowdown { At = 300, Seconds = 90, LowestLimit = 70, OnBattery = true } };
            string live = saved.CpuSpeed.VerdictText();
            MatchHistory.Save(saved);

            CpuSpeedReport back = Assert.Single(MatchHistory.Load()).ToReport().CpuSpeed;

            Assert.Null(back.All); // os trechos todos não vão para o histórico
            Assert.Equal(90, back.BatterySeconds);
            Assert.Equal(live, back.VerdictText());
        }

        [Fact]
        public void KeepsOnlyTheNewestMatchesAndSkipsBrokenFiles()
        {
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Directory.CreateDirectory(MatchHistory.Folder);
            File.WriteAllText(Path.Combine(MatchHistory.Folder, "99999999-999999-cortado.xml"), "<MatchRecord><Game>cs2"); // cortado no meio
            for (int i = 0; i < MatchHistory.MaxRecords + 3; i++) MatchHistory.Save(Match("cs2", start.AddHours(i)));

            List<MatchRecord> all = MatchHistory.Load();
            Assert.Equal(MatchHistory.MaxRecords - 1, all.Count); // o cortado conta no limite, mas não é lido
            Assert.Equal(start.AddHours(MatchHistory.MaxRecords + 2), all[0].Ended.ToUniversalTime()); // a mais nova primeiro
            Assert.DoesNotContain(all, r => r.Ended.ToUniversalTime() < start.AddHours(4)); // as mais antigas foram apagadas
        }

        [Fact]
        public void TwoMatchesInTheSameSecondGetTheirOwnFiles()
        {
            var ended = new DateTime(2026, 11, 16, 21, 40, 12, DateTimeKind.Utc);
            string a = MatchHistory.Save(Match("Doom: The Dark Ages", ended));
            string b = MatchHistory.Save(Match("Doom: The Dark Ages", ended));

            Assert.Equal("20261116-214012-Doom__The_Dark_Ages.xml", Path.GetFileName(a));
            Assert.Equal("20261116-214012-Doom__The_Dark_Ages-2.xml", Path.GetFileName(b));
            Assert.Equal(2, MatchHistory.Load().Count);
        }

        [Fact]
        public void PreviousIsTheLastMatchOfTheSameGameBeforeThisOne()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord oldCs = Match("cs2", t);
            MatchRecord valorant = Match("VALORANT-Win64-Shipping", t.AddHours(1));
            MatchRecord lastCs = Match("CS2", t.AddHours(2));
            MatchRecord now = Match("cs2", t.AddHours(3));
            var newestFirst = new List<MatchRecord> { now, lastCs, valorant, oldCs };

            Assert.Same(lastCs, MatchHistory.Previous(newestFirst, now));
            Assert.Same(oldCs, MatchHistory.Previous(newestFirst, lastCs));
            Assert.Null(MatchHistory.Previous(newestFirst, oldCs));
            Assert.Null(MatchHistory.Previous(newestFirst, valorant));
            // A partida que acabou de terminar, ainda fora da lista (histórico desligado), também acha a anterior.
            Assert.Same(lastCs, MatchHistory.Previous(new List<MatchRecord> { lastCs, oldCs }, now));
        }

        [Fact]
        public void ClearDeletesEveryMatch()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchHistory.Save(Match("cs2", t.AddHours(1)));

            Assert.Equal(2, MatchHistory.Clear());
            Assert.Empty(MatchHistory.Load());
            Assert.Equal(0, MatchHistory.Clear());
        }

        /// <summary>Um arquivo como o das versões 1.16 a 1.19 gravavam (schema 1, sem a partida no tempo), com dados inventados.</summary>
        private const string Schema1File =
            "<?xml version=\"1.0\"?>\r\n" +
            "<MatchRecord xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n" +
            "  <Schema>1</Schema>\r\n" +
            "  <AppVersion>1.19.0</AppVersion>\r\n" +
            "  <Ended>2026-11-16T21:40:12Z</Ended>\r\n" +
            "  <Game>cs2</Game>\r\n" +
            "  <DurationSeconds>1800</DurationSeconds>\r\n" +
            "  <Culprits>\r\n" +
            "    <Culprit><Name>chrome</Name><AveragePercent>4</AveragePercent><PeakPercent>30</PeakPercent><IoBytes>1</IoBytes></Culprit>\r\n" +
            "  </Culprits>\r\n" +
            "  <Frames>\r\n" +
            "    <Frames>259200</Frames><AverageFps>144</AverageFps><Low1Fps>86.4</Low1Fps><Low01Fps>57.6</Low01Fps>\r\n" +
            "    <MedianMs>6.94</MedianMs><StutterCount>6</StutterCount>\r\n" +
            "    <Worst><Stutter><At>61</At><Ms>85</Ms><Cause>nessa hora o chrome usava 30% do processador</Cause></Stutter></Worst>\r\n" +
            "    <FromDriver>false</FromDriver>\r\n" +
            "  </Frames>\r\n" +
            "  <Network>\r\n" +
            "    <Samples>1800</Samples><Wifi>false</Wifi><Vpn>false</Vpn><InternetMedian>20</InternetMedian><Jitter>2.5</Jitter>\r\n" +
            "    <LossPercent>0.5</LossPercent><GatewayMedian>2</GatewayMedian><Verdict>Stable</Verdict><SpikeCount>1</SpikeCount>\r\n" +
            "    <Spikes><NetSpike><At>120</At><Seconds>3</Seconds><PeakMs>140</PeakMs><Lost>false</Lost><Local>false</Local><Busy>steam</Busy><BusyBytes>5</BusyBytes></NetSpike></Spikes>\r\n" +
            "  </Network>\r\n" +
            "  <CpuSpeed>\r\n" +
            "    <AveragePerformance>97</AveragePerformance><MeasuredSeconds>1800</MeasuredSeconds><LimitedSeconds>90</LimitedSeconds>\r\n" +
            "    <LowestLimit>70</LowestLimit><Worst><CpuSlowdown><At>300</At><Seconds>90</Seconds><LowestLimit>70</LowestLimit><OnBattery>false</OnBattery></CpuSlowdown></Worst>\r\n" +
            "    <BatterySeconds>0</BatterySeconds>\r\n" +
            "  </CpuSpeed>\r\n" +
            "  <Settings><PointerSpeed>10</PointerSpeed><PowerPlan>AltoDesempenho</PowerPlan><FpsCap>0</FpsCap></Settings>\r\n" +
            "</MatchRecord>\r\n";

        [Fact]
        public void OldFileWithoutTheTimelineStillLoadsWithoutOne()
        {
            Directory.CreateDirectory(MatchHistory.Folder);
            File.WriteAllText(Path.Combine(MatchHistory.Folder, "20261116-214012-cs2.xml"), Schema1File);

            MatchRecord back = Assert.Single(MatchHistory.Load());
            MatchReport report = back.ToReport();

            Assert.Equal(1, back.Schema);
            Assert.Null(back.Timeline);
            Assert.Null(report.Timeline);
            Assert.Equal(144, report.Frames.AverageFps);
            Assert.Equal(61, report.Frames.Worst[0].At);
            Assert.Equal("steam", report.Network.Spikes[0].Busy);
            Assert.Equal(90, report.CpuSpeed.Worst[0].Seconds);
            Assert.Equal(PowerPlanOption.AltoDesempenho, back.Settings.PowerPlan);
        }

        [Fact]
        public void FileFromANewerVersionWithUnknownElementsStillLoads()
        {
            string newer = Schema1File
                .Replace("<Schema>1</Schema>", "<Schema>3</Schema>")
                .Replace("</Settings>", "</Settings>\r\n  <Futuro><Coisa>1</Coisa></Futuro>\r\n" +
                         "  <Timeline><BucketSeconds>5</BucketSeconds><Points><P t=\"0\" f=\"NaN\" l=\"NaN\" p=\"20\" x=\"0\" z=\"9\" />" +
                         "<P t=\"5\" f=\"143.6\" l=\"90.1\" p=\"-1\" x=\"5\" /></Points><Novo>sim</Novo></Timeline>");
            Directory.CreateDirectory(MatchHistory.Folder);
            File.WriteAllText(Path.Combine(MatchHistory.Folder, "20261116-214012-cs2.xml"), newer);

            MatchReport report = Assert.Single(MatchHistory.Load()).ToReport();

            Assert.Equal("cs2", report.Game);
            Assert.Equal(2, report.Timeline.Points.Count);
            Assert.Equal(20, report.Timeline.Points[0].Ping);
            Assert.Equal(143.6f, report.Timeline.Points[1].Fps);
            Assert.Empty(report.Timeline.Stutters);
            Assert.Empty(report.Timeline.Slowdowns);
        }

        [Fact]
        public void TwoHourMatchWithItsTimelineStaysASmallFile()
        {
            const int seconds = 2 * 3600;
            var random = new Random(7);
            var frames = new List<FrameSample>();
            for (double t = 0; t < seconds; )
            {
                float ms = 5f + (float)random.NextDouble() * 7f; // 83 a 200 FPS, nada redondo
                if (t > 1800 && t < 1830) ms = 40f;              // um trecho pesado
                t += ms / 1000.0;
                frames.Add(new FrameSample(t, ms));
            }
            var net = new List<NetSample>();
            for (int s = 0; s < seconds + 3; s++) net.Add(new NetSample(s + 0.37, 2, random.Next(50) == 0 ? NetSample.Lost : 18 + random.Next(13)));
            var stutters = new List<Stutter>();
            for (int i = 0; i < 400; i++) stutters.Add(new Stutter { At = 10 + random.NextDouble() * (seconds - 20), Ms = 30 + random.NextDouble() * 200 });
            var slowdowns = new List<CpuSlowdown>();
            for (int i = 0; i < 20; i++) slowdowns.Add(new CpuSlowdown { At = i * 350.123, Seconds = 3.017 * (i + 1), LowestLimit = 70 });

            MatchRecord record = Match("cs2", new DateTime(2026, 11, 16, 23, 0, 0, DateTimeKind.Utc), minutes: 120);
            record.Timeline = MatchTimeline.Build(frames, net, stutters, slowdowns, seconds);
            string path = MatchHistory.Save(record);

            Assert.True(new FileInfo(path).Length < 40 * 1024, "arquivo de " + new FileInfo(path).Length + " bytes");
            MatchTimeline back = Assert.Single(MatchHistory.Load()).ToReport().Timeline;
            Assert.Equal(25, back.BucketSeconds);
            Assert.Equal(289, back.Points.Count); // os pings passam uns segundos das 2 h: um balde a mais, curto
            Assert.Equal(MatchTimeline.MaxStutters, back.Stutters.Count);
            Assert.Equal(20, back.Slowdowns.Count);
        }

        [Fact]
        public void ComparisonSaysWhatGotBetterWorseOrStayedTheSame()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord before = Match("cs2", t, minutes: 60, fps: 120, stutters: 12, ping: 20);
            MatchRecord now = Match("cs2", t.AddHours(2), minutes: 30, fps: 150, stutters: 2, ping: 21);

            List<ComparisonLine> lines = MatchComparison.Results(now, before);

            ComparisonLine fps = lines[0];
            Assert.StartsWith("120 → 150 (+25%)", fps.Text.Substring(fps.Text.IndexOf(':') + 2));
            Assert.Equal(1, fps.Better);
            ComparisonLine stutters = lines[2]; // por hora: 12 em 1 h contra 2 em 30 min (4 por hora)
            Assert.Contains("12 → 4 (-67%)", stutters.Text);
            Assert.Equal(1, stutters.Better);
            ComparisonLine ping = lines[3];
            Assert.Contains("20 ms → 21 ms", ping.Text);
            Assert.Equal(0, ping.Better); // 5% de diferença é variação de servidor, não mudança
            Assert.DoesNotContain("%)", ping.Text);

            ComparisonLine worse = MatchComparison.Number("Ping", 20, 40, false, "0", " ms");
            Assert.Equal(-1, worse.Better);
            Assert.Equal(0, MatchComparison.Number("x", 0, 0, true, "0", "").Better);
        }

        [Fact]
        public void ChangingTheFpsLimitMakesTheAverageFpsNeitherBetterNorWorse()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord before = Match("cs2", t, fps: 280, settings: Settings(fpsCap: 0));
            MatchRecord now = Match("cs2", t.AddHours(1), fps: 141, settings: Settings(fpsCap: FpsCap.Auto));

            ComparisonLine fps = MatchComparison.Results(now, before)[0];

            Assert.Equal(0, fps.Better);
            Assert.EndsWith(L.T(" (o limite de FPS mudou)", " (the FPS limit changed)"), fps.Text);
            // Com o mesmo limite, a queda volta a contar.
            MatchRecord sameCap = Match("cs2", t.AddHours(2), fps: 141, settings: Settings(fpsCap: 0));
            Assert.Equal(-1, MatchComparison.Results(sameCap, before)[0].Better);
        }

        [Fact]
        public void SmallDifferencesAreNoiseNotChange()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord before = Match("cs2", t, ping: 8);
            MatchRecord now = Match("cs2", t.AddHours(1), ping: 9);
            before.Network.LossPercent = 0;
            now.Network.LossPercent = 0.06; // 1 ping perdido em 1800

            List<ComparisonLine> lines = MatchComparison.Results(now, before);

            Assert.Equal(0, lines[3].Better); // ping 8 → 9 ms
            Assert.Equal(0, lines[4].Better); // perda 0 → 0,1%: a rede segue estável para o Raio-X
        }

        [Fact]
        public void StuttersPerHourNeedEnoughFramesOnBothSides()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord before = Match("cs2", t, minutes: 30, stutters: 6);   // 12 por hora
            MatchRecord shortOne = Match("cs2", t.AddHours(1), minutes: 2, stutters: 1); // 30 por hora, de um só evento

            ComparisonLine stutters = MatchComparison.Results(shortOne, before)[2];

            Assert.Contains("12 → 30", stutters.Text);
            Assert.Equal(0, stutters.Better);
            // Por hora de quadros medidos: 10 min de quadros numa partida de 60 min (o resto em menu ou pausa).
            MatchRecord paused = Match("cs2", t.AddHours(2), minutes: 60, stutters: 5);
            paused.Frames.Frames = (int)(paused.Frames.AverageFps * 10 * 60);
            Assert.Contains("12 → 30", MatchComparison.Results(paused, before)[2].Text);
        }

        [Fact]
        public void PercentageMatchesTheNumbersAsShown()
        {
            ComparisonLine fromZero = MatchComparison.Number("x", 0.4, 0.6, false, "0", "");
            Assert.Equal("x: 0 → 1", fromZero.Text); // sem "(+50%)" ao lado de 0 → 1
            ComparisonLine rounded = MatchComparison.Number("x", 10.4, 12.6, true, "0", "");
            Assert.Equal("x: 10 → 13 (+30%)", rounded.Text);
            Assert.Equal(0, MatchComparison.Number("x", 100, 101.5, true, "0", "", 2).Better);
        }

        [Fact]
        public void ComparisonOnlyUsesWhatBothMatchesMeasured()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord before = Match("cs2", t);
            MatchRecord now = Match("cs2", t.AddHours(1));
            now.Frames = null;   // sem a permissão nesta
            before.Network = null; // rede desligada na anterior

            List<ComparisonLine> lines = MatchComparison.Results(now, before);

            Assert.Equal(2, lines.Count); // processador freado e programas em segundo plano
            Assert.Empty(MatchComparison.Results(now, null));
        }

        [Fact]
        public void SettingChangesListOnlyWhatChanged()
        {
            MatchSettings before = Settings(calm: false, fpsCap: 0);
            MatchSettings now = Settings(calm: true, fpsCap: FpsCap.Auto);
            now.PowerPlan = PowerPlanOption.DesempenhoMaximo;
            now.Resolution = "1280x960";

            List<string> changes = MatchComparison.SettingChanges(now, before);

            Assert.Equal(4, changes.Count);
            Assert.Contains(changes, c => c.EndsWith(" → 1280×960"));
            Assert.Empty(MatchComparison.SettingChanges(Settings(), Settings()));
            Assert.Empty(MatchComparison.SettingChanges(now, null));
        }

        [Fact]
        public void SettingsComeFromTheGamesOwnProfileWhenItHasOne()
        {
            var cfg = new AppConfig { CalmBackground = true };
            cfg.Performance = new MouseProfile { PointerSpeed = 10, FpsCap = 0 };
            cfg.GameProfiles.Add(new GameProfile { Process = "cs2", Profile = new MouseProfile { PointerSpeed = 6, FpsCap = 240 } });

            MatchSettings own = MatchSettings.From(cfg, "cs2");
            MatchSettings shared = MatchSettings.From(cfg, "r5apex");

            Assert.True(own.OwnProfile);
            Assert.Equal(240, own.FpsCap);
            Assert.Equal(6, own.PointerSpeed);
            Assert.False(shared.OwnProfile);
            Assert.Equal(10, shared.PointerSpeed);
            Assert.True(shared.CalmBackground);
        }

        [Fact]
        public void HistoryIsOnForOldConfigsWithoutTheSetting()
        {
            string path = temp.Text("config.xml", "<?xml version=\"1.0\"?><AppConfig><MeasureNetwork>false</MeasureNetwork></AppConfig>");
            AppConfig cfg = AppConfig.LoadOrCreate(path);
            Assert.True(cfg.KeepMatchHistory);
            Assert.False(cfg.MeasureNetwork);
        }

        [Fact]
        public void HistoryWindowListsMatchesAndDeletesThemAfterAsking()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchRecord withoutFrames = Match("r5apex", t.AddHours(1));
            withoutFrames.Frames = null;
            MatchHistory.Save(withoutFrames);
            bool cleared = false;

            using (var form = new MatchHistoryForm(new AppConfig(), null, () => cleared = true))
            {
                var list = (ListBox)typeof(MatchHistoryForm).GetField("list", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(form);
                Assert.Equal(2, list.Items.Count);
                var newest = (MatchRecord)list.Items[0];
                Assert.Equal("r5apex", newest.Game);
                Assert.Null(MatchHistoryForm.ItemTag(newest));
                Assert.Equal("144 FPS", MatchHistoryForm.ItemTag((MatchRecord)list.Items[1]));
                Assert.Contains("cs2", MatchHistoryForm.ItemText((MatchRecord)list.Items[1]));

                var clear = typeof(MatchHistoryForm).GetMethod("ClearAll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                form.ConfirmClear = question => false; // cancelou
                clear.Invoke(form, null);
                Assert.Equal(2, MatchHistory.Load().Count);
                Assert.False(cleared);

                form.ConfirmClear = question => true;
                clear.Invoke(form, null);
                Assert.Empty(MatchHistory.Load());
                Assert.Empty(list.Items);
                Assert.True(cleared);
            }
        }

        [Fact]
        public void ExportSavesAllMatchesWhereThePersonChose()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchHistory.Save(Match("r5apex", t.AddHours(1)));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            FormAction export = form => typeof(MatchHistoryForm).GetMethod("ExportAll", any).Invoke(form, null);

            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var button = (Control)typeof(MatchHistoryForm).GetField("export", any).GetValue(form);
                var status = (Label)typeof(MatchHistoryForm).GetField("status", any).GetValue(form);
                Assert.True(button.Enabled);

                // Cancelou a janela de salvar: nada gravado, nada muda.
                string suggested = null;
                form.PickExportPath = name => { suggested = name; return null; };
                string before = status.Text;
                export(form);
                Assert.Equal(MatchCsv.DefaultFileName(DateTime.Now), suggested);
                Assert.Equal(before, status.Text);

                string path = temp.File("export\\partidas.csv");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                form.PickExportPath = name => path;
                export(form);
                string[] lines = File.ReadAllLines(path);
                Assert.Equal(3, lines.Length); // cabeçalho e as duas partidas, da mais antiga para a mais nova
                Assert.Contains("cs2", lines[1]);
                Assert.Contains("r5apex", lines[2]);
                Assert.Contains("partidas.csv", status.Text);
                Assert.Contains("2", status.Text);
                Assert.Equal(2, MatchHistory.Load().Count); // exportar não mexe no histórico

                // Pasta que não existe: a linha de baixo diz que não deu, sem derrubar a janela.
                form.PickExportPath = name => temp.File("nao-existe\\partidas.csv");
                export(form);
                Assert.StartsWith(L.T("Não deu para salvar a planilha", "Could not save the spreadsheet"), status.Text);

                // Sem partidas, o botão fica desligado.
                form.Fill(new List<MatchRecord>());
                Assert.False(button.Enabled);
            }
        }

        private delegate void FormAction(MatchHistoryForm form);

        [Fact]
        public void GamesComeFromTheMostRecentlyPlayedWithTheirCounts()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            var newestFirst = new List<MatchRecord>
            {
                Match("r5apex", t.AddHours(3)), Match("CS2", t.AddHours(2)), Match("cs2", t.AddHours(1)), Match("valorant", t)
            };
            List<MatchHistoryForm.GameCount> games = MatchHistoryForm.Games(newestFirst);
            Assert.Equal(new[] { "r5apex", "CS2", "valorant" }, games.ConvertAll(g => g.Game).ToArray()); // maiúsculas não separam
            Assert.Equal(new[] { 1, 2, 1 }, games.ConvertAll(g => g.Count).ToArray());

            Assert.Equal(4, MatchHistoryForm.Filter(newestFirst, null).Count);
            List<MatchRecord> cs2 = MatchHistoryForm.Filter(newestFirst, "cs2");
            Assert.Equal(2, cs2.Count);
            Assert.True(cs2[0].Ended > cs2[1].Ended); // mesma ordem, da mais nova para a mais antiga
            Assert.Empty(MatchHistoryForm.Filter(newestFirst, "fortnite"));
            Assert.Empty(MatchHistoryForm.Games(null));
        }

        [Fact]
        public void FilterButtonKeepsTheArrowVisible()
        {
            Assert.Equal(L.T("Todos os jogos", "All games") + "  ▾", MatchHistoryForm.FilterText(null));
            Assert.Equal("cs2  ▾", MatchHistoryForm.FilterText("cs2"));
            string longName = MatchHistoryForm.FilterText("VALORANT-Win64-Shipping-Extra-Long");
            Assert.EndsWith("…  ▾", longName);
            Assert.True(longName.Length <= MatchHistoryForm.FilterMaxChars + 3);
        }

        [Fact]
        public void FilterShowsOneGameAndExportsOnlyIt()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchHistory.Save(Match("r5apex", t.AddHours(1)));
            MatchHistory.Save(Match("cs2", t.AddHours(2)));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var list = (ListBox)typeof(MatchHistoryForm).GetField("list", any).GetValue(form);
                var status = (Label)typeof(MatchHistoryForm).GetField("status", any).GetValue(form);
                var filter = (NeonButton)typeof(MatchHistoryForm).GetField("filter", any).GetValue(form);
                Assert.True(filter.Enabled);
                Assert.Equal(3, list.Items.Count);
                Assert.Null(form.GameFilter);

                // O menu: todos, separador e um item por jogo, com o atual marcado.
                using (ContextMenuStrip menu = form.BuildFilterMenu())
                {
                    Assert.Equal(4, menu.Items.Count);
                    Assert.Equal(L.T("Todos os jogos", "All games") + " (3)", menu.Items[0].Text);
                    Assert.True(((ToolStripMenuItem)menu.Items[0]).Checked);
                    Assert.Equal("cs2 (2)", menu.Items[2].Text);
                    Assert.Equal("r5apex (1)", menu.Items[3].Text);
                    menu.Items[2].PerformClick();
                }
                Assert.Equal("cs2", form.GameFilter);
                Assert.Equal(2, list.Items.Count);
                foreach (MatchRecord r in list.Items) Assert.Equal("cs2", r.Game);
                Assert.Equal("cs2  ▾", filter.Text);
                Assert.Contains(L.T("2 de 3", "2 of 3"), status.Text);
                using (ContextMenuStrip menu = form.BuildFilterMenu())
                    Assert.True(((ToolStripMenuItem)menu.Items[2]).Checked);

                // Exportar salva só o jogo filtrado, com ele no nome sugerido.
                string suggested = null, path = temp.File("filtro.csv");
                form.PickExportPath = name => { suggested = name; return path; };
                typeof(MatchHistoryForm).GetMethod("ExportAll", any).Invoke(form, null);
                Assert.Contains("-cs2-", suggested);
                string[] lines = File.ReadAllLines(path);
                Assert.Equal(3, lines.Length); // cabeçalho e as duas do cs2
                Assert.DoesNotContain(lines, l => l.Contains("r5apex"));

                // Apagar continua sendo tudo, e a pergunta diz isso.
                string asked = null;
                form.ConfirmClear = question => { asked = question; return false; };
                typeof(MatchHistoryForm).GetMethod("ClearAll", any).Invoke(form, null);
                Assert.Contains("3", asked);
                Assert.Contains(L.T("todos os jogos", "every game"), asked);
                Assert.Equal(3, MatchHistory.Load().Count);

                // O jogo do filtro sumiu do histórico (apagado por fora): volta para todos.
                form.Fill(MatchHistory.Load().FindAll(r => r.Game != "cs2"));
                Assert.Null(form.GameFilter);
                Assert.Equal(L.T("Todos os jogos", "All games") + "  ▾", filter.Text);
                Assert.False(filter.Enabled); // um jogo só: nada para filtrar
                Assert.Single(list.Items);

                // Voltar para todos pelo método do menu.
                form.Fill(MatchHistory.Load());
                form.SetGameFilter("r5apex");
                form.SetGameFilter(null);
                Assert.Equal(3, list.Items.Count);
            }
        }

        [Fact]
        public void NewMatchArrivingKeepsTheSelectedMatchSelected()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchHistory.Save(Match("r5apex", t.AddHours(1)));
            MatchHistory.Save(Match("cs2", t.AddHours(2)));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var list = (ListBox)typeof(MatchHistoryForm).GetField("list", any).GetValue(form);
                Assert.Equal(0, list.SelectedIndex); // abre na mais nova
                list.ClearSelected(); // um clique sem Ctrl troca a seleção (a lista aceita duas, para comparar)
                list.SelectedIndex = 2;
                string chosen = ((MatchRecord)list.SelectedItem).FilePath;

                // Uma partida termina com a janela aberta: o TrayApp relê o histórico do disco (objetos novos).
                MatchHistory.Save(Match("valorant", t.AddHours(3)));
                form.Fill(MatchHistory.Load());
                Assert.Equal(4, list.Items.Count);
                Assert.Equal(chosen, ((MatchRecord)list.SelectedItem).FilePath);
                Assert.Equal(3, list.SelectedIndex);

                // Filtrando por um jogo em que ela está, continua selecionada; senão, a primeira da lista.
                form.SetGameFilter("cs2");
                Assert.Equal(chosen, ((MatchRecord)list.SelectedItem).FilePath);
                form.SetGameFilter("valorant");
                Assert.Equal(0, list.SelectedIndex);
            }
        }

        [Fact]
        public void FindsTheSameMatchByFileOrByTimeAndGame()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            var list = new List<MatchRecord> { Match("cs2", t), Match("cs2", t.AddHours(1)) };
            list[1].FilePath = "C:\\h\\b.xml";
            Assert.Equal(1, MatchHistoryForm.IndexOf(list, new MatchRecord { FilePath = "c:\\H\\B.XML" }));
            Assert.Equal(0, MatchHistoryForm.IndexOf(list, new MatchRecord { Game = "CS2", Ended = t }));
            Assert.Equal(-1, MatchHistoryForm.IndexOf(list, new MatchRecord { Game = "cs2", Ended = t.AddDays(1) }));
            Assert.Equal(-1, MatchHistoryForm.IndexOf(list, null));
        }

        [Fact]
        public void FilteringAGameShowsItsTrendAboveAShorterList()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t, fps: 130));
            MatchHistory.Save(Match("cs2", t.AddHours(1), fps: 150));
            MatchHistory.Save(Match("r5apex", t.AddHours(2), fps: 140));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var host = (Control)typeof(MatchHistoryForm).GetField("listHost", any).GetValue(form);
                var legend = (Control)typeof(MatchHistoryForm).GetField("trendLegend", any).GetValue(form);
                var filter = (Control)typeof(MatchHistoryForm).GetField("filter", any).GetValue(form);
                Rectangle full = host.Bounds;
                Assert.False(form.TrendVisible); // todos os jogos: sem tendência

                form.SetGameFilter("cs2");
                Assert.True(form.TrendVisible);
                Assert.Equal(2, form.Trend.Count);
                Assert.True(form.Trend.Top > filter.Bottom);
                Assert.True(legend.Top >= form.Trend.Bottom);
                Assert.True(host.Top > legend.Bottom, "a lista encosta na tendência");
                Assert.Equal(full.Bottom, host.Bottom); // a lista encolhe por cima; a janela não muda
                Assert.Equal(full.Left, host.Left);

                form.SetGameFilter("r5apex"); // uma partida só: nada para ver em tendência
                Assert.False(form.TrendVisible);
                Assert.Equal(full, host.Bounds);

                form.SetGameFilter("cs2");
                form.SetGameFilter(null);
                Assert.False(form.TrendVisible);
                Assert.Equal(full, host.Bounds);
            }
        }

        [Fact]
        public void OpenBecomesCompareWithTwoSelected()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchHistory.Save(Match("r5apex", t.AddHours(1)));
            MatchHistory.Save(Match("cs2", t.AddHours(2)));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var list = (ListBox)typeof(MatchHistoryForm).GetField("list", any).GetValue(form);
                var open = (NeonButton)typeof(MatchHistoryForm).GetField("open", any).GetValue(form);
                Action update = () => typeof(MatchHistoryForm).GetMethod("UpdateOpenButton", any).Invoke(form, null);
                Assert.Equal(SelectionMode.MultiExtended, list.SelectionMode);

                list.ClearSelected();
                list.SetSelected(0, true);
                update();
                Assert.True(open.Enabled);
                Assert.Equal(L.T("Abrir", "Open"), open.Text);

                list.SetSelected(2, true);
                update();
                Assert.True(open.Enabled);
                Assert.Equal(L.T("Comparar", "Compare"), open.Text);
                Assert.Equal(open.Text, open.AccessibleName);

                // Uma partida nova chegando com as duas escolhidas: as duas continuam escolhidas.
                List<string> chosen = form.SelectedRecords().ConvertAll(r => r.FilePath);
                MatchHistory.Save(Match("valorant", t.AddHours(3)));
                form.Fill(MatchHistory.Load());
                Assert.Equal(chosen, form.SelectedRecords().ConvertAll(r => r.FilePath));
                Assert.Equal(L.T("Comparar", "Compare"), open.Text);

                list.SetSelected(0, true); // três: nada para fazer
                update();
                Assert.False(open.Enabled);

                list.ClearSelected();
                update();
                Assert.False(open.Enabled);
                Assert.Equal(L.T("Abrir", "Open"), open.Text);
            }
        }

        [Fact]
        public void ComparingShowsTheNewerAgainstTheOther()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord oldCs2 = Match("cs2", t), apex = Match("r5apex", t.AddHours(1)), newCs2 = Match("cs2", t.AddHours(2));
            var all = new List<MatchRecord> { newCs2, apex, oldCs2 };
            MatchRecord shown, other;

            // Uma: ela e a anterior do mesmo jogo (como antes).
            Assert.True(MatchHistoryForm.Pair(new List<MatchRecord> { newCs2 }, all, out shown, out other));
            Assert.Same(newCs2, shown);
            Assert.Same(oldCs2, other);

            // Duas, em qualquer ordem: a mais nova é mostrada, comparada com a outra (até de outro jogo).
            Assert.True(MatchHistoryForm.Pair(new List<MatchRecord> { oldCs2, apex }, all, out shown, out other));
            Assert.Same(apex, shown);
            Assert.Same(oldCs2, other);
            Assert.True(MatchHistoryForm.Pair(new List<MatchRecord> { newCs2, apex }, all, out shown, out other));
            Assert.Same(newCs2, shown);
            Assert.Same(apex, other);

            Assert.False(MatchHistoryForm.Pair(new List<MatchRecord>(), all, out shown, out other));
            Assert.False(MatchHistoryForm.Pair(all, all, out shown, out other)); // três
            Assert.False(MatchHistoryForm.Pair(null, all, out shown, out other));
        }

        [Fact]
        public void ComparisonHeaderNamesTheOtherGameOnlyWhenItDiffers()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord cs2 = Match("cs2", t.AddHours(2)), before = Match("cs2", t, minutes: 22), apex = Match("r5apex", t, minutes: 22);
            string same = MatchReportForm.ComparedWith(cs2, before);
            Assert.Equal(L.T("anterior: ", "previous: ") + before.When() + " · 22 min", same);
            // Outro jogo: o nome no lugar da duração (as duas não cabem na linha do cabeçalho).
            Assert.Equal(L.T("anterior: ", "previous: ") + "r5apex · " + apex.When(), MatchReportForm.ComparedWith(cs2, apex));
            Assert.Equal(L.T("anterior: ", "previous: ") + "cs2 · " + before.When(), MatchReportForm.ComparedWith(apex, before));

            MatchRecord longName = Match("VALORANT-Win64-Shipping", t, minutes: 22);
            string text = MatchReportForm.ComparedWith(cs2, longName);
            Assert.Contains("VALORANT-Wi…", text);
            Assert.DoesNotContain("Shipping", text);

            // No cartão, e sem nenhum texto cortado.
            using (var form = new MatchReportForm(cs2.ToReport(), new AppConfig(), null, cs2, apex))
            {
                // O cabeçalho do cartão leva o texto à direita (RightText), não no Text.
                var headers = new List<string>();
                var pending = new Stack<Control>();
                pending.Push(form);
                while (pending.Count > 0)
                {
                    Control c = pending.Pop();
                    var section = c as SectionLabel;
                    if (section != null && section.RightText != null) headers.Add(section.RightText);
                    foreach (Control child in c.Controls) pending.Push(child);
                }
                Assert.Contains(MatchReportForm.ComparedWith(cs2, apex), headers);
                foreach (Control c in form.Controls)
                {
                    if (!(c is Label) || string.IsNullOrEmpty(c.Text)) continue;
                    Size needed = TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, int.MaxValue), TextFormatFlags.WordBreak);
                    Assert.True(needed.Height <= c.Height + 2, "cortado: " + c.Text);
                }
            }
        }

        [Fact]
        public void NoteIsSavedInTheMatchFileAsOneShortLine()
        {
            MatchHistory.Save(Match("cs2", new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc)));
            MatchRecord r = Assert.Single(MatchHistory.Load());
            Assert.Null(r.Note); // partida sem anotação (e as gravadas antes dela existir)

            Assert.True(MatchHistory.SaveNote(r, "  troquei\r\no   mouse\t "));
            Assert.Equal("troquei o mouse", r.Note);
            Assert.Equal("troquei o mouse", Assert.Single(MatchHistory.Load()).Note); // está no arquivo
            Assert.Empty(Directory.GetFiles(MatchHistory.Folder, "*.tmp"));

            Assert.True(MatchHistory.SaveNote(r, new string('x', 300)));
            Assert.Equal(MatchRecord.NoteMaxLength, Assert.Single(MatchHistory.Load()).Note.Length);

            Assert.True(MatchHistory.SaveNote(r, "   "));
            Assert.Null(Assert.Single(MatchHistory.Load()).Note); // vazia: sem anotação

            // Partida que não está no histórico (gravação que falhou, histórico apagado): não grava nada.
            MatchRecord unsaved = Match("cs2", new DateTime(2026, 11, 17, 12, 0, 0, DateTimeKind.Utc));
            Assert.False(MatchHistory.SaveNote(unsaved, "algo"));
            Assert.Null(unsaved.Note);
        }

        [Fact]
        public void NoteShowsInTheListTheComparisonAndTheReportField()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t, fps: 120));
            MatchHistory.Save(Match("cs2", t.AddHours(2), fps: 150));
            List<MatchRecord> all = MatchHistory.Load();
            MatchRecord now = all[0], before = all[1];
            Assert.True(MatchHistory.SaveNote(before, "mouse antigo"));

            Assert.EndsWith("·  “mouse antigo”", MatchHistoryForm.ItemText(before));
            Assert.DoesNotContain("“", MatchHistoryForm.ItemText(now));

            Assert.Equal(L.T("Anotações: anterior “mouse antigo”.", "Notes: previous “mouse antigo”."), MatchReportForm.NotesLine(now, before));
            Assert.Null(MatchReportForm.NotesLine(now, null));

            bool saved = false;
            using (var form = new MatchReportForm(now.ToReport(), new AppConfig(), null, now, before))
            {
                form.NoteSaved += () => saved = true;
                Assert.NotNull(form.NoteBox);
                Assert.Equal("", form.NoteBox.Text);
                Assert.Contains(L.T("Anotações: anterior “mouse antigo”.", "Notes: previous “mouse antigo”."), Texts(form));

                Assert.True(form.SaveNote()); // nada mudou: não grava nem avisa
                Assert.False(saved);

                form.NoteBox.Text = "troquei o mouse";
                Assert.True(form.SaveNote());
                Assert.True(saved);
            }
            Assert.Equal("troquei o mouse", MatchHistory.Load()[0].Note);

            // Partida fora do histórico: sem campo de anotação.
            MatchRecord unsaved = Match("cs2", t.AddHours(5));
            using (var form = new MatchReportForm(unsaved.ToReport(), new AppConfig(), null, unsaved, null))
                Assert.Null(form.NoteBox);
            using (var form = new MatchReportForm(unsaved.ToReport(), new AppConfig(), null))
                Assert.Null(form.NoteBox);
        }

        [Fact]
        public void FilterButtonSitsBetweenTheIntroAndTheList()
        {
            MatchHistory.Save(Match("cs2", new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc)));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var filter = (NeonButton)typeof(MatchHistoryForm).GetField("filter", any).GetValue(form);
                var list = (ListBox)typeof(MatchHistoryForm).GetField("list", any).GetValue(form);
                Control host = list.Parent;
                Assert.True(filter.Bottom < host.Top, "o filtro encosta na lista");
                Assert.Equal(host.Left, filter.Left);
                Assert.Equal(AccessibleRole.ButtonDropDown, filter.AccessibleRole);
                Assert.False(string.IsNullOrEmpty(filter.AccessibleName));
            }
        }

        [Fact]
        public void HistoryButtonsFitSideBySide()
        {
            MatchHistory.Save(Match("cs2", new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc)));
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            using (var form = new MatchHistoryForm(new AppConfig(), null, null))
            {
                var clear = (NeonButton)typeof(MatchHistoryForm).GetField("clear", any).GetValue(form);
                var export = (NeonButton)typeof(MatchHistoryForm).GetField("export", any).GetValue(form);
                var open = (NeonButton)typeof(MatchHistoryForm).GetField("open", any).GetValue(form);
                Assert.Equal(open.Top, export.Top);
                Assert.Equal(open.Top, clear.Top);
                Assert.True(clear.Right < export.Left, "Apagar encosta no Exportar");
                Assert.True(export.Right < open.Left, "Exportar encosta no Abrir");
                Assert.True(open.Right <= open.Parent.ClientSize.Width);
                foreach (NeonButton b in new[] { clear, export, open })
                {
                    Size needed = TextRenderer.MeasureText(b.Text, b.Font);
                    Assert.True(needed.Width < b.Width, "texto cortado: " + b.Text);
                }
            }
        }

        [Fact]
        public void HistoryStatusLineFitsItsTextAndOnlyGrowsWhileOpen()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchHistory.Save(Match("cs2", t));
            MatchHistory.Save(Match("cs2", t.AddHours(1)));
            var cfg = new AppConfig { KeepMatchHistory = true };
            const System.Reflection.BindingFlags field = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            using (var form = new MatchHistoryForm(cfg, null, null))
            {
                var status = (Label)typeof(MatchHistoryForm).GetField("status", field).GetValue(form);
                var open = (Control)typeof(MatchHistoryForm).GetField("open", field).GetValue(form);
                var clear = (Control)typeof(MatchHistoryForm).GetField("clear", field).GetValue(form);
                float k = status.Width / 480f;
                Func<string, int> needed = text => (int)Math.Ceiling(Theme.TextHeight(text, status.Font, 480) * k);
                List<MatchRecord> two = MatchHistory.Load();

                // "2 partidas guardadas.": a linha tem a altura do texto (não a das 3 linhas do caso mais longo).
                Assert.Equal(needed(status.Text), status.Height);
                int gap = open.Top - status.Bottom, oneLine = status.Height, formHeight = form.Height;
                Assert.True(gap > 0);

                // Vazio com o histórico desligado (o texto mais longo): cresce e empurra os botões e a janela juntos.
                cfg.KeepMatchHistory = false;
                form.Fill(new List<MatchRecord>());
                Assert.True(status.Height >= needed(status.Text));
                Assert.True(status.Height > oneLine);
                Assert.Equal(gap, open.Top - status.Bottom);
                Assert.Equal(open.Top, clear.Top);
                Assert.False(open.Enabled); // sem partida, nada para abrir
                Assert.Equal(formHeight + status.Height - oneLine, form.Height);

                // De volta a uma linha: com a janela aberta não encolhe (nada de sobe-e-desce).
                int grown = status.Height, grownForm = form.Height;
                cfg.KeepMatchHistory = true;
                form.Fill(two);
                Assert.Equal(grown, status.Height);
                Assert.Equal(grownForm, form.Height);
                Assert.Equal(gap, open.Top - status.Bottom);
            }
        }

        [Fact]
        public void ReportWindowShowsTheComparisonWithThePreviousMatch()
        {
            var t = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
            MatchRecord before = Match("cs2", t, fps: 120);
            MatchRecord now = Match("cs2", t.AddHours(2), fps: 150, settings: Settings(calm: true));

            using (var form = new MatchReportForm(now.ToReport(), new AppConfig(), null, now, before))
            {
                string all = Texts(form);
                Assert.Contains("120 → 150", all);
                Assert.Contains(MatchComparison.SettingChanges(now.Settings, before.Settings)[0], all);
            }
            using (var form = new MatchReportForm(now.ToReport(), new AppConfig(), null))
                Assert.DoesNotContain("120 → 150", Texts(form)); // sem o histórico, sem comparação
        }

        [Fact]
        public void FirstMatchNoteOnlyForAMatchThatIsReallySaved()
        {
            string note = L.T("Primeira partida deste jogo no histórico", "First match of this game in the history");
            MatchRecord unsaved = Match("cs2", new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc));
            using (var form = new MatchReportForm(unsaved.ToReport(), new AppConfig(), null, unsaved, null))
                Assert.DoesNotContain(note, Texts(form)); // gravação que falhou, ou histórico apagado

            MatchHistory.Save(unsaved);
            using (var form = new MatchReportForm(unsaved.ToReport(), new AppConfig(), null, unsaved, null))
                Assert.Contains(note, Texts(form));
        }

        [Fact]
        public void ReportTitleKeepsLongGameNamesAndTheDateGoesBelow()
        {
            MatchRecord record = Match("VALORANT-Win64-Shipping", new DateTime(2026, 11, 16, 21, 40, 0, DateTimeKind.Utc), minutes: 65);
            using (var form = new MatchReportForm(record.ToReport(), new AppConfig(), null, record, null))
            {
                foreach (Control c in form.Controls)
                {
                    if (!(c is Label) || string.IsNullOrEmpty(c.Text)) continue;
                    Size needed = TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, int.MaxValue), TextFormatFlags.WordBreak);
                    Assert.True(needed.Height <= c.Height + 2, "cortado: " + c.Text);
                }
                Assert.Contains(record.When(), Texts(form));
            }
        }

        private static string Texts(Control root)
        {
            var text = new System.Text.StringBuilder();
            foreach (Control c in root.Controls)
            {
                text.Append(c.Text).Append('\n');
                text.Append(Texts(c));
            }
            return text.ToString();
        }
    }
}
