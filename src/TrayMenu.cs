using System;
using System.Drawing;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>O que cada item do menu da bandeja faz: o TrayApp liga às telas; os testes, a um registro.</summary>
    internal sealed class TrayMenuActions
    {
        public Action Open, Performance, Daily, ToggleAuto;
        public Action Report, History;
        public Action Polling, ClickTest, AimTest, DpiMeasure, Sensitivity;
        public Action Settings, Diagnostics, CheckUpdate;
        public Action Quit;
    }

    /// <summary>
    /// O menu da bandeja, curto: abrir | modos | partidas e ferramentas | app | sair. O que se usa toda hora fica no
    /// primeiro nível; as cinco ferramentas do mouse e a manutenção (diagnóstico, versão nova) ficam em submenus. O
    /// idioma fica no primeiro nível com o nome nos dois idiomas, para quem não lê o atual achar.
    /// </summary>
    internal sealed class TrayMenu : IDisposable
    {
        /// <summary>Descarta o menu, os submenus e os ícones.</summary>
        public void Dispose()
        {
            Strip.Dispose();
        }

        public ContextMenuStrip Strip { get; private set; }
        public ToolStripMenuItem Open { get; private set; }
        public ToolStripMenuItem Performance { get; private set; }
        public ToolStripMenuItem Daily { get; private set; }
        public ToolStripMenuItem Auto { get; private set; }
        public ToolStripMenuItem Report { get; private set; }
        public ToolStripMenuItem History { get; private set; }
        public ToolStripMenuItem Tools { get; private set; }
        public ToolStripMenuItem Maintenance { get; private set; }

        /// <param name="actions">O que cada item faz (um null não faz nada).</param>
        /// <param name="language">O submenu de idioma, montado pelo TrayApp (ele grava o config).</param>
        public static TrayMenu Build(TrayMenuActions actions, ToolStripMenuItem language)
        {
            var m = new TrayMenu();
            var menu = new ContextMenuStrip();
            m.Strip = menu;

            m.Open = Item(L.T("Abrir MouseModes", "Open MouseModes"), GlyphKind.None, actions.Open);
            m.Open.Font = Theme.Ui(9.5f, FontStyle.Bold);
            menu.Items.Add(m.Open);
            menu.Items.Add(new ToolStripSeparator());

            m.Performance = Item(L.T("Modo Performance", "Performance mode"), GlyphKind.None, actions.Performance);
            m.Performance.Tag = Mode.Performance;
            m.Daily = Item(L.T("Modo Dia a dia", "Daily mode"), GlyphKind.None, actions.Daily);
            m.Daily.Tag = Mode.DiaADia;
            m.Auto = Item(L.T("Trocar sozinho quando abrir um jogo", "Switch automatically when a game opens"), GlyphKind.None, actions.ToggleAuto);
            menu.Items.Add(m.Performance);
            menu.Items.Add(m.Daily);
            menu.Items.Add(m.Auto);
            menu.Items.Add(new ToolStripSeparator());

            // Partidas ficam à vista (desabilitadas até haver uma); as ferramentas, num submenu.
            m.Report = Item(L.T("Raio-X da última partida...", "Last match X-ray..."), GlyphKind.Chart, actions.Report);
            m.Report.Enabled = false;
            m.History = Item(L.T("Partidas anteriores...", "Previous matches..."), GlyphKind.Clock, actions.History);
            m.History.Enabled = false;
            m.Tools = Submenu(L.T("Ferramentas do mouse", "Mouse tools"), GlyphKind.Mouse,
                Item(L.T("Medir polling rate...", "Measure polling rate..."), GlyphKind.Gauge, actions.Polling),
                Item(L.T("Teste de clique...", "Click test..."), GlyphKind.Mouse, actions.ClickTest),
                Item(L.T("Testar mira e DPI...", "Aim and DPI test..."), GlyphKind.Target, actions.AimTest),
                Item(L.T("Medir o DPI real...", "Measure the real DPI..."), GlyphKind.Ruler, actions.DpiMeasure),
                Item(L.T("Conversor de sensibilidade...", "Sensitivity converter..."), GlyphKind.Sliders, actions.Sensitivity));
            menu.Items.Add(m.Report);
            menu.Items.Add(m.History);
            menu.Items.Add(m.Tools);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(Item(L.T("Configurações...", "Settings..."), GlyphKind.Gear, actions.Settings));
            m.Maintenance = Submenu(L.T("Manutenção", "Maintenance"), GlyphKind.Shield,
                Item(L.T("Diagnóstico...", "Diagnostics..."), GlyphKind.Shield, actions.Diagnostics),
                Item(L.T("Procurar versão nova", "Check for a new version"), GlyphKind.None, actions.CheckUpdate));
            menu.Items.Add(m.Maintenance);
            if (language != null) menu.Items.Add(language);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(Item(L.T("Sair", "Quit"), GlyphKind.Power, actions.Quit));
            return m;
        }

        private static ToolStripMenuItem Item(string text, GlyphKind icon, Action action)
        {
            return new ToolStripMenuItem(text, icon == GlyphKind.None ? null : DarkMenu.Icon(icon), (s, e) =>
            {
                if (action != null) action();
            });
        }

        private static ToolStripMenuItem Submenu(string text, GlyphKind icon, params ToolStripItem[] items)
        {
            var submenu = new ToolStripMenuItem(text, DarkMenu.Icon(icon));
            submenu.DropDownItems.AddRange(items);
            return submenu;
        }
    }
}
