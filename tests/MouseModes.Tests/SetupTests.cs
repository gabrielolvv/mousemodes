using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Serialization;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// Primeira configuração guiada sem mostrar a janela: o config fica em memória (ou numa pasta temporária), os jogos
    /// instalados são inventados e o "Iniciar com o Windows" é um delegate falso. Nada aqui grava no registro nem aplica
    /// mouse ou energia.
    /// </summary>
    public class SetupTests
    {
        private static T Field<T>(object owner, string name)
        {
            return (T)typeof(SetupForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner);
        }

        /// <summary>Config em memória, sem ler o mouse do Windows.</summary>
        private static AppConfig Config()
        {
            var cfg = new AppConfig
            {
                Performance = new MouseProfile { PointerSpeed = 6, EnhancePointerPrecision = true, PowerPlan = PowerPlanOption.AltoDesempenho, DisableUsbSelectiveSuspend = true },
                Daily = new MouseProfile { PointerSpeed = 8, EnhancePointerPrecision = true },
                LastMode = Mode.DiaADia,
                SetupPending = true,
                AutoSwitch = true,
                ShowNotifications = true,
                Hotkey = 0
            };
            cfg.Games.AddRange(new[] { "cs2", "FiveM" });
            cfg.GameProfiles.Add(new GameProfile { Process = "cs2", Profile = new MouseProfile { PointerSpeed = 12 } });
            return cfg;
        }

        /// <summary>Host falso: jogos inventados e o "Iniciar com o Windows" só anotado.</summary>
        private sealed class FakeHost
        {
            public readonly List<bool> StartupCalls = new List<bool>();
            public bool StartupOn;

            public SetupHost Host()
            {
                return new SetupHost
                {
                    FindGames = () => Installed(),
                    StartupEnabled = () => StartupOn,
                    SetStartup = on => StartupCalls.Add(on),
                    OpenDpiMeasure = () => { }
                };
            }
        }

        private static List<InstalledGame> Installed()
        {
            return new List<InstalledGame>
            {
                new InstalledGame { Name = "Apex Legends", Process = "r5apex", Store = "Steam" },
                new InstalledGame { Name = "Counter-Strike 2", Process = "cs2", Store = "Steam" },
                new InstalledGame { Name = "Jogo Inventado", Process = "JogoInventado", Store = "Epic" }
            };
        }

        private static string Xml(AppConfig cfg)
        {
            var writer = new StringWriter();
            new XmlSerializer(typeof(AppConfig)).Serialize(writer, cfg);
            return writer.ToString();
        }

        // ---------------- SetupPending ----------------

        [Fact]
        public void OldConfigWithoutTheElementDoesNotShowTheSetup()
        {
            using (var dir = new TempFolder())
            {
                // Config de uma versão antiga: não tem <SetupPending>. Quem atualiza o app não vê o assistente.
                string path = dir.Text("config.xml",
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<AppConfig>" +
                    "<Performance><PointerSpeed>10</PointerSpeed></Performance><Daily><PointerSpeed>10</PointerSpeed></Daily>" +
                    "<Games><string>cs2</string></Games><AutoSwitch>true</AutoSwitch></AppConfig>");
                AppConfig loaded = AppConfig.LoadOrCreate(path);
                Assert.False(loaded.SetupPending);
                Assert.Equal(new[] { "cs2" }, loaded.Games.ToArray());
            }
        }

        [Fact]
        public void NewConfigShowsTheSetup()
        {
            Assert.True(AppConfig.CreateDefault().SetupPending); // só lê o mouse do Windows
            using (var dir = new TempFolder())
            {
                string path = dir.File(@"cfg\config.xml");
                Assert.True(AppConfig.LoadOrCreate(path).SetupPending); // sem arquivo: config novo, já gravado
                Assert.True(AppConfig.LoadOrCreate(path).SetupPending); // e lido de volta
            }
            Assert.False(new AppConfig().SetupPending); // o construtor é o que o XmlSerializer usa ao ler
        }

        [Fact]
        public void SetupPendingRoundTrips()
        {
            var serializer = new XmlSerializer(typeof(AppConfig));
            foreach (bool pending in new[] { true, false })
            {
                AppConfig cfg = Config();
                cfg.SetupPending = pending;
                var back = (AppConfig)serializer.Deserialize(new StringReader(Xml(cfg)));
                Assert.Equal(pending, back.SetupPending);
            }
        }

        [Fact]
        public void SetupPendingStaysOnThisPc()
        {
            AppConfig cfg = Config();
            Assert.False(cfg.ForExport().SetupPending);
            var here = new AppConfig { SetupPending = true };
            here.CopySettingsFrom(cfg.ForExport()); // importar não pula nem refaz o assistente deste PC
            Assert.True(here.SetupPending);
        }

        // ---------------- Aplicar ----------------

        private static SetupChoices Choices()
        {
            uint mods;
            Keys key;
            HotkeyWindow.Choice(1, out mods, out key);
            var c = new SetupChoices
            {
                PointerSpeed = 10,
                EnhancePointerPrecision = false,
                AutoSwitch = false,
                HotkeyMods = mods,
                HotkeyKey = key,
                ShowNotifications = false,
                StartWithWindows = true
            };
            c.OfferedGames.AddRange(new[] { "r5apex", "cs2", "JogoInventado" });
            c.CheckedGames.Add("r5apex");
            return c;
        }

        [Fact]
        public void ApplyWritesEveryChoice()
        {
            AppConfig cfg = Config();
            var startup = new List<bool>();

            Assert.Null(SetupForm.Apply(cfg, Choices(), startup.Add));

            Assert.Equal(10, cfg.Performance.PointerSpeed);
            Assert.False(cfg.Performance.EnhancePointerPrecision);
            Assert.Equal(PowerPlanOption.AltoDesempenho, cfg.Performance.PowerPlan); // o resto do perfil não muda
            Assert.Equal(8, cfg.Daily.PointerSpeed); // o Dia a dia continua o mouse do Windows
            Assert.True(cfg.Daily.EnhancePointerPrecision);
            Assert.False(cfg.AutoSwitch);
            // Marcado entrou; desmarcado saiu com o perfil próprio dele; o que não foi mostrado (FiveM) ficou.
            Assert.Equal(new[] { "FiveM", "r5apex" }, cfg.Games.ToArray());
            Assert.Empty(cfg.GameProfiles);
            Assert.Equal(1, cfg.Hotkey);
            Assert.Null(cfg.CustomHotkey);
            Assert.False(cfg.ShowNotifications);
            Assert.Equal(new[] { true }, startup.ToArray());
            Assert.False(cfg.SetupPending);
        }

        [Fact]
        public void ApplyKeepsWhatWasNotTouched()
        {
            AppConfig cfg = Config();
            cfg.Games.Add("R5Apex.exe"); // já na lista, escrito de outro jeito
            SetupChoices c = Choices();
            c.AutoSwitch = null;       // a pessoa não mexeu na troca automática
            c.StartWithWindows = null; // nem no "Iniciar com o Windows"
            c.CheckedGames.Add("cs2");
            var startup = new List<bool>();

            SetupForm.Apply(cfg, c, startup.Add);

            Assert.True(cfg.AutoSwitch);
            Assert.Empty(startup); // o registro não é tocado
            Assert.Equal(new[] { "cs2", "FiveM", "R5Apex.exe" }, cfg.Games.ToArray()); // sem repetir o r5apex
            Assert.Single(cfg.GameProfiles); // o cs2 continua marcado: o perfil próprio dele fica
        }

        [Fact]
        public void ApplyStoresACustomHotkeyAndTurnsStartupOff()
        {
            AppConfig cfg = Config();
            SetupChoices c = Choices();
            c.HotkeyMods = HotkeyWindow.ModsFrom(Keys.Control | Keys.Alt);
            c.HotkeyKey = Keys.K;
            c.StartWithWindows = false;
            var startup = new List<bool>();

            SetupForm.Apply(cfg, c, startup.Add);

            Assert.Equal("Ctrl+Alt+K", cfg.CustomHotkey);
            Assert.Equal(new[] { false }, startup.ToArray());
        }

        [Fact]
        public void ApplyReportsAStartupErrorAndKeepsTheRest()
        {
            AppConfig cfg = Config();
            string error = SetupForm.Apply(cfg, Choices(), on => { throw new UnauthorizedAccessException("negado (teste)"); });
            Assert.Equal("negado (teste)", error);
            Assert.Equal(10, cfg.Performance.PointerSpeed);
            Assert.False(cfg.SetupPending);
        }

        [Fact]
        public void SkipOnlyClearsSetupPending()
        {
            AppConfig cfg = Config();
            AppConfig expected = Config();
            expected.SetupPending = false;

            SetupForm.Skip(cfg);

            Assert.False(cfg.SetupPending);
            Assert.Equal(Xml(expected), Xml(cfg));
        }

        [Fact]
        public void SkippingTheWindowChangesNothingElse()
        {
            AppConfig cfg = Config();
            AppConfig expected = Config();
            expected.SetupPending = false;
            var fake = new FakeHost();
            bool completed = false, dismissed = false;
            using (var form = new SetupForm(cfg, fake.Host()))
            {
                form.Completed += () => completed = true;
                form.Dismissed += () => dismissed = true;
                form.FillGames(Installed());
                // Mexeu em tudo e pulou.
                Field<NeonSlider>(form, "speed").Value = 15;
                Field<ToggleRow>(form, "precision").Switch.Checked = false;
                Field<ToggleRow>(form, "autoSwitch").Switch.Checked = false;
                Field<ToggleRow>(form, "notifications").Switch.Checked = false;
                Field<ToggleRow>(form, "startWithWindows").Switch.Checked = true;
                form.Next();

                form.Dismiss();
                form.Dismiss(); // o fechar depois do Pular não conta de novo
            }
            Assert.True(dismissed);
            Assert.False(completed);
            Assert.Empty(fake.StartupCalls);
            Assert.Equal(Xml(expected), Xml(cfg));
        }

        [Theory]
        [InlineData(CloseReason.WindowsShutDown, true)]  // o Windows fechando: aparece de novo na próxima vez
        [InlineData(CloseReason.UserClosing, false)]     // o X: conta como Pular
        [InlineData(CloseReason.None, false)]            // Close() de dentro do app
        public void OnlyThePersonClosingCountsAsSkipping(CloseReason reason, bool stillPending)
        {
            AppConfig cfg = Config();
            bool dismissed = false;
            using (var form = new SetupForm(cfg, new FakeHost().Host()))
            {
                form.Dismissed += () => dismissed = true;
                typeof(Form).GetMethod("OnFormClosed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                            .Invoke(form, new object[] { new FormClosedEventArgs(reason) });
                Assert.Equal(stillPending, cfg.SetupPending);
                Assert.Equal(!stillPending, dismissed);
                form.Dismiss(); // depois de fechada, nada mais conta
                Assert.Equal(stillPending, cfg.SetupPending);
            }
        }

        // ---------------- Janela: páginas, teclado e textos ----------------

        [Fact]
        public void NavigatesBetweenPagesAndFinishesOnlyOnTheLast()
        {
            AppConfig cfg = Config();
            var fake = new FakeHost();
            int completed = 0;
            using (var form = new SetupForm(cfg, fake.Host()))
            {
                form.Completed += () => completed++;
                var next = Field<NeonButton>(form, "next");
                var back = Field<NeonButton>(form, "back");
                var pages = Field<Panel[]>(form, "pages");

                Assert.Equal(0, form.Page);
                Assert.False(back.Enabled);
                form.Back(); // no começo, Voltar não sai do lugar
                Assert.Equal(0, form.Page);

                for (int i = 1; i < SetupForm.PageCount; i++)
                {
                    Assert.Equal("Próximo", next.Text);
                    form.Next();
                    Assert.Equal(i, form.Page);
                    Assert.True(back.Enabled);
                    Assert.Equal(0, completed); // passar de página não grava nada
                    Assert.True(cfg.SetupPending);
                    for (int p = 0; p < pages.Length; p++) Assert.Equal(p == i, Shown(pages[p]));
                }
                Assert.True(form.IsLastPage);
                Assert.Equal("Concluir", next.Text);

                form.Back();
                Assert.Equal(SetupForm.PageCount - 2, form.Page);
                Assert.Equal("Próximo", next.Text);

                // Enter = Próximo (e, na última página, Concluir).
                MethodInfo dialogKey = typeof(SetupForm).GetMethod("ProcessDialogKey", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.True((bool)dialogKey.Invoke(form, new object[] { Keys.Enter }));
                Assert.True(form.IsLastPage);
                Assert.Equal(0, completed);
                dialogKey.Invoke(form, new object[] { Keys.Enter });

                Assert.Equal(1, completed);
                Assert.False(cfg.SetupPending);
                Assert.Equal(6, cfg.Performance.PointerSpeed); // o que estava na tela (o do config, sem mexer)
            }
        }

        [Fact]
        public void PagesStartFromTheConfigAndFinishWritesWhatIsOnScreen()
        {
            AppConfig cfg = Config();
            var fake = new FakeHost { StartupOn = false };
            using (var form = new SetupForm(cfg, fake.Host()))
            {
                Assert.Equal(6, Field<NeonSlider>(form, "speed").Value);
                Assert.True(Field<ToggleRow>(form, "precision").Switch.Checked);

                form.FillGames(Installed());
                var list = Field<ListBox>(form, "gameList");
                Assert.Equal(3, list.Items.Count);
                // Marcados os que já estão na lista de jogos.
                Assert.Contains("desmarcado", list.Items[0].ToString()); // r5apex
                Assert.Contains("marcado", list.Items[1].ToString());    // cs2
                Assert.DoesNotContain("desmarcado", list.Items[1].ToString());

                Field<NeonSlider>(form, "speed").Value = 10;
                Field<ToggleRow>(form, "precision").Switch.Checked = false;
                Field<ToggleRow>(form, "startWithWindows").Switch.Checked = true;
                typeof(SetupForm).GetMethod("ToggleGame", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, new object[] { 0 }); // marca r5apex
                typeof(SetupForm).GetMethod("ToggleGame", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, new object[] { 1 }); // desmarca cs2

                SetupChoices c = form.Choices();
                Assert.Null(c.AutoSwitch); // não mexida
                Assert.True(c.StartWithWindows == true);
                Assert.Equal(new[] { "r5apex", "cs2", "JogoInventado" }, c.OfferedGames.ToArray());
                Assert.Equal(new[] { "r5apex" }, c.CheckedGames.ToArray());

                form.Finish();
            }
            Assert.Equal(10, cfg.Performance.PointerSpeed);
            Assert.False(cfg.Performance.EnhancePointerPrecision);
            Assert.Equal(new[] { "FiveM", "r5apex" }, cfg.Games.ToArray());
            Assert.Equal(new[] { true }, fake.StartupCalls.ToArray());
            Assert.False(cfg.SetupPending);
        }

        [Fact]
        public void TabGoesThroughThePageThenSkipBackNext()
        {
            using (var form = new SetupForm(Config(), new FakeHost().Host()))
            {
                form.FillGames(Installed());
                var pages = Field<Panel[]>(form, "pages");
                var skip = Field<NeonButton>(form, "skip");
                var back = Field<NeonButton>(form, "back");
                var next = Field<NeonButton>(form, "next");

                // Nenhum controle desenhado à mão que não se usa pelo teclado (cartão, grupo, título) fica no Tab.
                foreach (Control c in All(form))
                    if (c.TabStop) Assert.True(SetupForm.IsInteractive(c), c.GetType().Name + " no Tab");

                var expected = new List<Control[]>
                {
                    new Control[] { skip, next }, // Voltar apagado na primeira página
                    new Control[] { Field<NeonSlider>(form, "speed"), Field<ToggleRow>(form, "precision").Switch, Field<NeonButton>(form, "measureDpi"), skip, back, next },
                    new Control[] { Field<ToggleRow>(form, "autoSwitch").Switch, Field<ListBox>(form, "gameList"), skip, back, next },
                    new Control[] { Field<HotkeyBox>(form, "hotkeyBox"), null /* Padrão */, Field<ToggleRow>(form, "startWithWindows").Switch, Field<ToggleRow>(form, "notifications").Switch, skip, back, next }
                };
                for (int i = 0; i < SetupForm.PageCount; i++)
                {
                    List<Control> order = TabOrder(form, pages, i);
                    Assert.Equal(expected[i].Length, order.Count);
                    for (int k = 0; k < order.Count; k++)
                        if (expected[i][k] != null) Assert.Same(expected[i][k], order[k]);
                    form.Next();
                }
            }
        }

        /// <summary>A página está marcada para aparecer (o Visible só diz true com a janela na tela).</summary>
        private static bool Shown(Control c)
        {
            const int StateVisible = 0x2;
            return (bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { StateVisible });
        }

        /// <summary>Ordem do Tab na página (pela TabIndex, como o WinForms percorre), só o que está nela e no rodapé.</summary>
        private static List<Control> TabOrder(Form form, Panel[] pages, int page)
        {
            var order = new List<Control>();
            Control c = form;
            while ((c = form.GetNextControl(c, true)) != null)
            {
                if (!c.TabStop || !c.Enabled || !SetupForm.IsInteractive(c)) continue;
                Panel owner = null;
                for (Control p = c.Parent; p != null; p = p.Parent)
                    if (Array.IndexOf(pages, p) >= 0) owner = (Panel)p;
                if (owner == null || owner == pages[page]) order.Add(c);
            }
            return order;
        }

        private static IEnumerable<Control> All(Control root)
        {
            foreach (Control c in root.Controls)
            {
                yield return c;
                foreach (Control inner in All(c)) yield return inner;
            }
        }

        [Fact]
        public void NoLabelIsCutAndEveryPageFits()
        {
            AppConfig cfg = Config();
            using (var form = new SetupForm(cfg, new FakeHost().Host()))
            {
                var pages = Field<Panel[]>(form, "pages");
                var dpi = Field<Label>(form, "dpiStatus");
                var note = Field<Label>(form, "gamesNote");
                // Todos os textos que mudam com a janela aberta: DPI medido ou não, com ou sem jogos achados.
                var variants = new List<Action>
                {
                    () => { },
                    () => dpi.Text = SetupForm.DpiText(12000, 12000),
                    () => dpi.Text = SetupForm.DpiText(1580, 0),
                    () => form.FillGames(Installed()),
                    () => form.FillGames(new List<InstalledGame>())
                };
                foreach (Action change in variants)
                {
                    change();
                    foreach (Panel page in pages)
                    {
                        foreach (Control c in page.Controls)
                            Assert.True(c.Bottom <= page.Height, "fora da página: " + c.GetType().Name + " " + c.Text);
                        foreach (Control c in All(page))
                        {
                            if (!(c is Label) || string.IsNullOrEmpty(c.Text)) continue;
                            Size needed = TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, int.MaxValue), TextFormatFlags.WordBreak);
                            Assert.True(needed.Height <= c.Height + 2, "cortado: " + c.Text);
                            Assert.True(c.Bottom <= c.Parent.Height, "passa do pai: " + c.Text);
                        }
                    }
                }
                Assert.Contains("Configurações", note.Text);
            }
        }

        [Fact]
        public void WelcomeOnlyPromisesWhatPerformanceDoes()
        {
            AppConfig cfg = Config();
            cfg.BoostGamePriority = true;
            cfg.BlockWinKey = false;
            cfg.SilenceNotifications = false;
            string text = SetupForm.PerformanceText(cfg);
            Assert.Contains("Alto desempenho", text);
            Assert.Contains("USB sempre ativo", text);
            Assert.Contains("prioridade alta", text);
            Assert.DoesNotContain("tecla Windows", text);
            Assert.DoesNotContain("notificações", text);
            Assert.DoesNotContain("reabrem", text);

            cfg.Performance.PowerPlan = PowerPlanOption.NaoAlterar;
            cfg.Performance.DisableUsbSelectiveSuspend = false;
            cfg.BoostGamePriority = false;
            Assert.Equal("O mouse para jogar, que você ajusta no próximo passo.", SetupForm.PerformanceText(cfg));

            cfg.CloseAppsOnPerformance = true;
            cfg.AppsToClose.Add("ProgramaInventado");
            Assert.Contains("os programas fechados não reabrem", SetupForm.PerformanceText(cfg));
        }
    }
}
