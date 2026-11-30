using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// O menu da bandeja: o que fica no primeiro nível, o que vai para submenu e se cada item ainda chama a sua ação.
    /// As ações só anotam o nome: nada abre tela, troca de modo ou mexe no Windows.
    /// </summary>
    public class TrayMenuTests
    {
        private static readonly string[] AllActions =
        {
            "Open", "Performance", "Daily", "ToggleAuto", "Report", "History", "Polling", "ClickTest", "AimTest", "DpiMeasure",
            "Sensitivity", "Settings", "Diagnostics", "CheckUpdate", "Quit"
        };

        private static TrayMenu Build(List<string> called, ToolStripMenuItem language = null)
        {
            return TrayMenu.Build(new TrayMenuActions
            {
                Open = () => called.Add("Open"),
                Performance = () => called.Add("Performance"),
                Daily = () => called.Add("Daily"),
                ToggleAuto = () => called.Add("ToggleAuto"),
                Report = () => called.Add("Report"),
                History = () => called.Add("History"),
                Polling = () => called.Add("Polling"),
                ClickTest = () => called.Add("ClickTest"),
                AimTest = () => called.Add("AimTest"),
                DpiMeasure = () => called.Add("DpiMeasure"),
                Sensitivity = () => called.Add("Sensitivity"),
                Settings = () => called.Add("Settings"),
                Diagnostics = () => called.Add("Diagnostics"),
                CheckUpdate = () => called.Add("CheckUpdate"),
                Quit = () => called.Add("Quit")
            }, language ?? new ToolStripMenuItem("Idioma / Language"));
        }

        /// <summary>Os itens clicáveis (sem submenu), em ordem, descendo nos submenus.</summary>
        private static List<ToolStripMenuItem> Leaves(ToolStripItemCollection items)
        {
            var leaves = new List<ToolStripMenuItem>();
            foreach (ToolStripItem item in items)
            {
                var menuItem = item as ToolStripMenuItem;
                if (menuItem == null) continue;
                if (menuItem.HasDropDownItems) leaves.AddRange(Leaves(menuItem.DropDownItems));
                else leaves.Add(menuItem);
            }
            return leaves;
        }

        private static List<string> TopLevel(TrayMenu menu)
        {
            var texts = new List<string>();
            foreach (ToolStripItem item in menu.Strip.Items)
                texts.Add(item is ToolStripSeparator ? "—" : item.Text);
            return texts;
        }

        [Fact]
        public void TopLevelKeepsWhatIsUsedOftenAndGroupsTheRest()
        {
            using (TrayMenu menu = Build(new List<string>()))
            {
                Assert.Equal(new[]
                {
                    L.T("Abrir MouseModes", "Open MouseModes"), "—",
                    L.T("Modo Performance", "Performance mode"), L.T("Modo Dia a dia", "Daily mode"),
                    L.T("Trocar sozinho quando abrir um jogo", "Switch automatically when a game opens"), "—",
                    L.T("Raio-X da última partida...", "Last match X-ray..."), L.T("Partidas anteriores...", "Previous matches..."),
                    L.T("Ferramentas do mouse", "Mouse tools"), "—",
                    L.T("Configurações...", "Settings..."), L.T("Manutenção", "Maintenance"), "Idioma / Language", "—",
                    L.T("Sair", "Quit")
                }, TopLevel(menu).ToArray());
            }
        }

        [Fact]
        public void MenuIsShorterThanBefore()
        {
            // Antes eram 17 itens e 5 separadores no primeiro nível.
            using (TrayMenu menu = Build(new List<string>()))
            {
                int items = TopLevel(menu).FindAll(t => t != "—").Count;
                Assert.Equal(11, items);
                Assert.True(menu.Strip.Items.Count <= 15);
            }
        }

        [Fact]
        public void ToolsAndMaintenanceAreSubmenusInOrder()
        {
            using (TrayMenu menu = Build(new List<string>()))
            {
                Assert.Equal(new[]
                {
                    L.T("Medir polling rate...", "Measure polling rate..."), L.T("Teste de clique...", "Click test..."),
                    L.T("Testar mira e DPI...", "Aim and DPI test..."), L.T("Medir o DPI real...", "Measure the real DPI..."),
                    L.T("Conversor de sensibilidade...", "Sensitivity converter...")
                }, Leaves(menu.Tools.DropDownItems).ConvertAll(i => i.Text).ToArray());
                Assert.Equal(new[] { L.T("Diagnóstico...", "Diagnostics..."), L.T("Procurar versão nova", "Check for a new version") },
                             Leaves(menu.Maintenance.DropDownItems).ConvertAll(i => i.Text).ToArray());
                Assert.NotNull(menu.Tools.Image);
                Assert.NotNull(menu.Maintenance.Image);
            }
        }

        [Fact]
        public void EveryItemStillCallsItsOwnAction()
        {
            var called = new List<string>();
            using (TrayMenu menu = Build(called))
            {
                List<ToolStripMenuItem> leaves = Leaves(menu.Strip.Items);
                leaves.Remove(leaves.Find(i => i.Text == "Idioma / Language")); // sem itens neste teste: ele é do TrayApp
                foreach (ToolStripMenuItem item in leaves)
                {
                    item.Enabled = true; // Raio-X e Partidas começam desabilitados
                    int before = called.Count;
                    item.PerformClick();
                    Assert.True(called.Count == before + 1, "sem ação ou com mais de uma: " + item.Text);
                }
                var sorted = new List<string>(called);
                sorted.Sort(StringComparer.Ordinal);
                var expected = new List<string>(AllActions);
                expected.Sort(StringComparer.Ordinal);
                Assert.Equal(expected, sorted);
            }
        }

        [Fact]
        public void MatchItemsStartDisabledAndModesCarryTheirMode()
        {
            using (TrayMenu menu = Build(new List<string>()))
            {
                Assert.False(menu.Report.Enabled);
                Assert.False(menu.History.Enabled);
                Assert.Equal(Mode.Performance, menu.Performance.Tag);
                Assert.Equal(Mode.DiaADia, menu.Daily.Tag);
                Assert.Same(menu.Report, menu.Strip.Items[menu.Strip.Items.IndexOf(menu.Report)]); // no primeiro nível
            }
        }

        [Fact]
        public void LanguageMenuStaysOnTheFirstLevel()
        {
            var language = new ToolStripMenuItem("Idioma / Language");
            language.DropDownItems.Add(new ToolStripMenuItem("Português"));
            using (TrayMenu menu = Build(new List<string>(), language))
                Assert.Same(menu.Strip, language.Owner);
        }

        [Fact]
        public void NoSeparatorAtTheEdgesOrTwoInARow()
        {
            using (TrayMenu menu = Build(new List<string>()))
            {
                ToolStripItemCollection items = menu.Strip.Items;
                Assert.IsNotType<ToolStripSeparator>(items[0]);
                Assert.IsNotType<ToolStripSeparator>(items[items.Count - 1]);
                for (int i = 1; i < items.Count; i++)
                    Assert.False(items[i] is ToolStripSeparator && items[i - 1] is ToolStripSeparator, "dois separadores em " + i);
            }
        }

        [Fact]
        public void DarkThemeReachesTheSubmenus()
        {
            using (TrayMenu menu = Build(new List<string>()))
            {
                DarkMenuRenderer renderer = DarkMenu.Apply(menu.Strip);
                Assert.Same(renderer, menu.Strip.Renderer);
                Assert.Same(renderer, menu.Tools.DropDown.Renderer);
                Assert.Same(renderer, menu.Maintenance.DropDown.Renderer);
                Assert.Equal(Theme.Surface, menu.Tools.DropDown.BackColor);
            }
        }

        [Fact]
        public void MissingActionDoesNothing()
        {
            using (TrayMenu menu = TrayMenu.Build(new TrayMenuActions(), null))
            {
                foreach (ToolStripMenuItem item in Leaves(menu.Strip.Items))
                {
                    item.Enabled = true;
                    item.PerformClick(); // não lança
                }
                Assert.DoesNotContain("Idioma / Language", TopLevel(menu));
            }
        }
    }
}
