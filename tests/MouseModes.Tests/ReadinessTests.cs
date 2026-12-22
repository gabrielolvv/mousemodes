using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// Checagem antes de jogar: as regras com fatos inventados, a linha da tela inicial e a janela. O último teste lê o
    /// driver de vídeo de verdade; nada aqui muda o Windows nem usa a rede.
    /// </summary>
    public class ReadinessTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 22, 15, 0, 0);
        private const string Nvidia = @"PCI\VEN_10DE&DEV_0001", Amd = @"PCI\VEN_1002&DEV_0001", Intel = @"PCI\VEN_8086&DEV_0001";

        private static MonitorStatus Monitor(int hz, int max, int number = 1)
        {
            return new MonitorStatus { Label = "Monitor " + number, CurrentHz = hz, MaxHz = max };
        }

        private static GpuDriver Gpu(string id, int year, int month, int day = 1)
        {
            return new GpuDriver { Name = "Placa Inventada", HardwareId = id, Date = new DateTime(year, month, day) };
        }

        /// <summary>Tudo em ordem: monitor no máximo, tomada, cabo, nada pesando e driver do mês passado.</summary>
        private static ReadinessFacts Good()
        {
            return new ReadinessFacts
            {
                Monitors = new List<MonitorStatus> { Monitor(144, 144) },
                Wifi = false,
                Heavy = new List<HeavyProgram>(),
                Drivers = new List<GpuDriver> { Gpu(Nvidia, 2026, 11) },
                Now = Now
            };
        }

        private static ReadinessItem Item(ReadinessFacts facts, ReadinessKind kind)
        {
            return Readiness.Evaluate(facts).Find(i => i.Kind == kind);
        }

        [Fact]
        public void EverythingFineIsAllGreen()
        {
            List<ReadinessItem> items = Readiness.Evaluate(Good());
            Assert.Equal(new[] { ReadinessKind.Monitor, ReadinessKind.Power, ReadinessKind.Network, ReadinessKind.Programs, ReadinessKind.Driver },
                         items.ConvertAll(i => i.Kind).ToArray());
            Assert.All(items, i => Assert.True(i.Ok == true, i.Name));
            Assert.All(items, i => Assert.False(string.IsNullOrEmpty(i.Short) || string.IsNullOrEmpty(i.State), i.Name));
        }

        [Fact]
        public void WhatCanBeFixedNowIsAProblemAndTheRestIsATip()
        {
            ReadinessFacts f = Good();
            f.Monitors = new List<MonitorStatus> { Monitor(144, 144), Monitor(60, 165, 2) };
            f.OnBattery = true;
            f.BatteryPercent = 62;
            f.Wifi = true;
            f.Heavy = new List<HeavyProgram> { new HeavyProgram { Name = "programa-a", Percent = 23.4 }, new HeavyProgram { Name = "programa-b", Percent = 7 } };
            f.Drivers = new List<GpuDriver> { Gpu(Nvidia, 2025, 6) };

            Assert.Equal(false, Item(f, ReadinessKind.Monitor).Ok);
            Assert.Contains("Monitor 2", Item(f, ReadinessKind.Monitor).Advice);
            Assert.Contains("165 Hz", Item(f, ReadinessKind.Monitor).Advice);
            Assert.Equal(false, Item(f, ReadinessKind.Power).Ok);
            Assert.Contains("62%", Item(f, ReadinessKind.Power).State);
            Assert.Equal(false, Item(f, ReadinessKind.Programs).Ok);
            Assert.Contains("programa-a (23%)", Item(f, ReadinessKind.Programs).Advice);
            Assert.Contains("(+1)", Item(f, ReadinessKind.Programs).Short);
            // Nem todo mundo tem cabo ou driver novo: dica, sem alerta.
            Assert.Null(Item(f, ReadinessKind.Network).Ok);
            Assert.Null(Item(f, ReadinessKind.Driver).Ok);
            Assert.Contains("18", Item(f, ReadinessKind.Driver).Advice); // junho de 2025 a dezembro de 2026
        }

        [Fact]
        public void WhatWasNotReadStaysOut()
        {
            // Aviso do monitor desligado, sem rede conhecida, jogo aberto (programas) e placa sem data.
            List<ReadinessItem> items = Readiness.Evaluate(new ReadinessFacts { Now = Now });
            Assert.Equal(ReadinessKind.Power, Assert.Single(items).Kind);
        }

        [Theory]
        [InlineData(2025, 12, 22, false)] // 12 meses completos hoje
        [InlineData(2025, 12, 23, true)]  // faltando um dia
        [InlineData(2027, 1, 1, true)]    // data no futuro: relógio errado, não é driver velho
        public void DriverGetsOldAtTwelveMonths(int year, int month, int day, bool recent)
        {
            ReadinessFacts f = Good();
            f.Drivers = new List<GpuDriver> { Gpu(Nvidia, year, month, day) };
            Assert.Equal(recent ? true : (bool?)null, Item(f, ReadinessKind.Driver).Ok);
        }

        [Fact]
        public void DriverIsTheOneOfTheCardThatRunsTheGames()
        {
            GpuDriver intel = Gpu(Intel, 2023, 1), nvidia = Gpu(Nvidia, 2026, 10), amd = Gpu(Amd, 2026, 9), basic = Gpu(Nvidia, 2006, 6, 21);
            Assert.Same(nvidia, Readiness.GamingDriver(new List<GpuDriver> { intel, nvidia, amd }));
            Assert.Same(amd, Readiness.GamingDriver(new List<GpuDriver> { intel, amd }));
            Assert.Same(intel, Readiness.GamingDriver(new List<GpuDriver> { intel }));
            Assert.Null(Readiness.GamingDriver(new List<GpuDriver> { basic })); // driver básico do Windows: a data não diz nada
            Assert.Null(Readiness.GamingDriver(null));
        }

        [Fact]
        public void DriverDateIsMonthFirst()
        {
            DateTime date;
            Assert.True(Readiness.TryParseDriverDate("8-19-2024", out date));
            Assert.Equal(new DateTime(2024, 8, 19), date);
            Assert.False(Readiness.TryParseDriverDate("19/08/2024", out date));
            Assert.False(Readiness.TryParseDriverDate(null, out date));
        }

        private static ProcessSample Sample(int pid, string name, double cpuSeconds, long start = 1)
        {
            return new ProcessSample { Pid = pid, Name = name, StartTime = start, CpuTicks = (long)(cpuSeconds * TimeSpan.TicksPerSecond) };
        }

        [Fact]
        public void HeavyProgramsAddUpTheirProcessesOverTheWholeCpu()
        {
            // 2 s em 4 processadores = 8 s disponíveis; 5% = 0,4 s.
            var before = new[] { Sample(1, "navegador", 100), Sample(2, "navegador", 50), Sample(3, "leve", 5), Sample(4, "render", 0), Sample(5, "velho", 9), Sample(7, "x", 0), Sample(8, "y", 0) };
            var after = new[]
            {
                Sample(1, "navegador", 100.3), Sample(2, "Navegador", 50.3), // 0,6 s juntos: 7,5%
                Sample(3, "leve", 5.1),                                      // 1,25%
                Sample(4, "render", 4),                                      // 50%
                Sample(5, "outro", 9, start: 2),                             // o PID foi reaproveitado: não conta
                Sample(6, "novo", 8),                                        // abriu agora: não conta
                Sample(7, "x", 1), Sample(8, "y", 2)
            };
            List<HeavyProgram> heavy = Readiness.HeavyPrograms(before, after, 2, 4);
            Assert.Equal(new[] { "render", "y", "x" }, heavy.ConvertAll(h => h.Name).ToArray()); // só os 3 mais pesados
            Assert.Equal(50, heavy[0].Percent, 6);

            HeavyProgram browser = Assert.Single(Readiness.HeavyPrograms(new[] { before[0], before[1], before[2] }, new[] { after[0], after[1], after[2] }, 2, 4));
            Assert.Equal(7.5, browser.Percent, 6);
            Assert.Empty(Readiness.HeavyPrograms(before, after, 0, 4));
        }

        // ---------------- Telas ----------------

        private static StatusRow Row(MainForm form)
        {
            return (StatusRow)typeof(MainForm).GetField("readyRow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
        }

        private static NeonButton Action(StatusRow row)
        {
            return (NeonButton)typeof(StatusRow).GetField("action", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(row);
        }

        [Fact]
        public void MainScreenRowSaysReadyOrWhatIsInTheWay()
        {
            using (var form = new MainForm())
            {
                bool fix = false, view = false;
                form.MonitorFixRequested += () => fix = true;
                form.ReadinessRequested += () => view = true;
                StatusRow row = Row(form);
                Action<ReadinessFacts> show = f => form.ShowReadiness(Readiness.Evaluate(f), f.Monitors);
                Action click = () => typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Action(row), new object[] { EventArgs.Empty });
                Assert.Equal(StatusTone.Neutral, row.Tone); // ainda verificando

                ReadinessFacts facts = Good();
                show(facts);
                Assert.Equal(StatusTone.Ok, row.Tone);
                Assert.Equal(L.T("Pronto para jogar", "Ready to play"), row.Title);
                Assert.Contains("144 Hz", row.Subtitle);

                facts.Wifi = true; // só uma dica: continua pronto
                show(facts);
                Assert.Equal(StatusTone.Ok, row.Tone);
                Assert.Equal(L.T("Dica: ", "Tip: ") + "Wi-Fi", row.Subtitle);

                // Só o monitor: o aviso dele, e o botão ajusta direto.
                facts.Monitors = new List<MonitorStatus> { Monitor(60, 144) };
                show(facts);
                Assert.Equal(StatusTone.Warning, row.Tone);
                Assert.Equal("144 Hz", Action(row).Text);
                click();
                Assert.True(fix && !view);

                // Mais de um: quantos, quais e o botão que abre os detalhes.
                fix = false;
                facts.OnBattery = true;
                show(facts);
                Assert.StartsWith("2 ", row.Title);
                Assert.Contains("60 Hz", row.Subtitle);
                Assert.Contains(L.T("na bateria", "on battery"), row.Subtitle);
                click();
                Assert.True(view && !fix);
            }
        }

        private static List<T> Find<T>(Control root) where T : Control
        {
            var found = new List<T>();
            foreach (Control c in root.Controls)
            {
                if (c is T) found.Add((T)c);
                found.AddRange(Find<T>(c));
            }
            return found;
        }

        [Fact]
        public void WindowListsEveryItemWithoutCutOrOverlappingText()
        {
            ReadinessFacts f = Good();
            f.Monitors = new List<MonitorStatus> { Monitor(60, 165), Monitor(75, 144, 2) };
            f.OnBattery = true;
            f.BatteryPercent = 100;
            f.Wifi = true;
            f.Heavy = new List<HeavyProgram>
            {
                new HeavyProgram { Name = "programa-de-nome-bem-comprido", Percent = 40 }, new HeavyProgram { Name = "outro-programa-comprido", Percent = 22 },
                new HeavyProgram { Name = "mais-um-programa", Percent = 9 }
            };
            f.Drivers = new List<GpuDriver> { Gpu(Intel, 2024, 8) };
            List<ReadinessItem> items = Readiness.Evaluate(f);
            using (var form = new ReadinessForm(items))
            {
                List<GroupCell> rows = Find<GroupCell>(form);
                Assert.Equal(5, rows.Count);
                foreach (GroupCell row in rows)
                {
                    foreach (Label label in Find<Label>(row))
                    {
                        Assert.True(label.Bottom <= row.Height, "sai da linha: " + label.Text);
                        Size needed = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak);
                        Assert.True(needed.Height <= label.Height + 2, "cortado: " + label.Text);
                        foreach (Control other in row.Controls)
                            if (other is Pill || other is NeonButton) Assert.False(other.Bounds.IntersectsWith(label.Bounds), other.GetType().Name + " sobre o texto: " + label.Text);
                    }
                }
                bool fix = false;
                form.FixMonitors += () => fix = true;
                NeonButton button = Find<NeonButton>(rows[0])[0];
                typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(button, new object[] { EventArgs.Empty });
                Assert.True(fix);
            }
        }

        [Fact]
        public void ReadsTheRealGraphicsDriversWithoutErrors()
        {
            foreach (GpuDriver d in GpuDrivers.Read())
            {
                Assert.False(string.IsNullOrEmpty(d.Name));
                Assert.StartsWith("PCI\\", d.HardwareId, StringComparison.OrdinalIgnoreCase);
                Assert.InRange(d.Date.Year, 2000, 2100);
            }
        }
    }
}
