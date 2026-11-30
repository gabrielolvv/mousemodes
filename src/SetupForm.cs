using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>
    /// O que a primeira configuração lê e faz fora do config: a busca de jogos instalados, o "Iniciar com o Windows" e a
    /// medição do DPI. Os testes e o render trocam tudo por versões falsas (nada no registro, nada nas pastas dos jogos).
    /// </summary>
    public sealed class SetupHost
    {
        /// <summary>Jogos instalados (Steam, Epic). Roda fora da thread da tela.</summary>
        public Func<List<InstalledGame>> FindGames;

        /// <summary>"Iniciar com o Windows" está ligado agora.</summary>
        public Func<bool> StartupEnabled;

        /// <summary>Liga ou desliga o "Iniciar com o Windows".</summary>
        public Action<bool> SetStartup;

        /// <summary>Abre a medição do DPI real (a mesma janela da bandeja).</summary>
        public Action OpenDpiMeasure;

        /// <summary>O de verdade: lojas, registro do Windows e a janela de medir o DPI do app.</summary>
        public static SetupHost ForWindows(Action openDpiMeasure)
        {
            return new SetupHost
            {
                FindGames = InstalledGames.Find,
                StartupEnabled = Startup.IsEnabled,
                SetStartup = Startup.SetEnabled,
                OpenDpiMeasure = openDpiMeasure
            };
        }
    }

    /// <summary>As escolhas do assistente, prontas para gravar no config (SetupForm.Apply).</summary>
    internal sealed class SetupChoices
    {
        public int PointerSpeed;
        public bool EnhancePointerPrecision;

        /// <summary>null = a pessoa não mexeu (a troca automática pode ter mudado pela bandeja com o assistente aberto).</summary>
        public bool? AutoSwitch;

        /// <summary>Os jogos instalados mostrados na lista (começo do nome do processo, como em AppConfig.Games).</summary>
        public List<string> OfferedGames = new List<string>();

        /// <summary>Dos mostrados, os marcados. Marcado entra na lista de jogos; desmarcado sai.</summary>
        public List<string> CheckedGames = new List<string>();

        public uint HotkeyMods;
        public Keys HotkeyKey;
        public bool ShowNotifications;

        /// <summary>null = não mudou (o registro só é gravado quando a pessoa troca a chave).</summary>
        public bool? StartWithWindows;
    }

    /// <summary>
    /// Primeira configuração guiada: quatro páginas curtas (boas-vindas, mouse no jogo, troca automática, atalho e
    /// inicialização). Nada é gravado antes do Concluir; Pular, Esc ou fechar só marcam o assistente como visto.
    /// </summary>
    public class SetupForm : GamerWindow
    {
        internal const int PageCount = 4;
        private const int Edge = 20, ContentW = 480, HeaderY = 56, HeaderH = 48, PageY = HeaderY + HeaderH + 16;
        private const int ListRows = 5;

        private readonly AppConfig cfg;
        private readonly SetupHost host;
        private readonly StepHeader header;
        private readonly Panel[] pages;
        private readonly string[] titles;
        private readonly Color[] accents;
        private readonly NeonButton skip, back, next;
        private int page;
        private bool done; // concluído ou pulado: o resto vira nada

        // Mouse no jogo
        private readonly NeonSlider speed;
        private readonly SectionLabel speedTitle;
        private readonly Label speedNote;
        private readonly ToggleRow precision;
        private readonly Label dpiStatus;
        private readonly NeonButton measureDpi;

        // Troca automática
        private readonly ToggleRow autoSwitch;
        private readonly bool autoLoaded;
        private readonly SectionLabel gamesTitle;
        private readonly ListBox gameList;
        private readonly FieldHost gameHost;
        private readonly EmptyHint gamesEmpty;
        private readonly Label gamesNote;
        private readonly List<GameItem> games = new List<GameItem>();

        // Atalho e inicialização
        private readonly HotkeyBox hotkeyBox;
        private readonly ToggleRow startWithWindows;
        private readonly bool startupLoaded;
        private readonly ToggleRow notifications;

        /// <summary>Concluir: as escolhas já estão no config (falta gravar e aplicar, que é do TrayApp).</summary>
        public event Action Completed;

        /// <summary>Pular, Esc ou fechar: só SetupPending mudou no config.</summary>
        public event Action Dismissed;

        /// <summary>Um jogo instalado na lista, com a marca de "vai para a lista de jogos".</summary>
        private sealed class GameItem
        {
            public string Name;
            public string Process;
            public string Store;
            public bool Checked;

            // O leitor de tela lê o item da ListBox pelo ToString: diz também se está marcado.
            public override string ToString()
            {
                return Name + " (" + Process + "), " + (Checked ? L.T("marcado", "checked") : L.T("desmarcado", "unchecked"));
            }
        }

        public SetupForm(AppConfig cfg, SetupHost host) : base(L.T("Primeira configuração", "First setup"), false)
        {
            this.cfg = cfg;
            this.host = host ?? new SetupHost();
            CloseOnEscape = true;
            Mode active = cfg.LastMode ?? Mode.DiaADia;
            TitleBar.AccentA = Theme.AccentA(active);
            TitleBar.AccentB = Theme.AccentB(active);
            TitleBar.TabStop = false;

            Color da = Theme.DailyA, db = Theme.DailyB, pa = Theme.PerfA, pb = Theme.PerfB;
            const int inner = ContentW - SettingsGroup.Inset * 2;

            titles = new[]
            {
                L.T("Boas-vindas", "Welcome"),
                L.T("Mouse no jogo", "Mouse in games"),
                L.T("Quando trocar sozinho", "When to switch by itself"),
                L.T("Atalho e inicialização", "Hotkey and startup")
            };
            // Um só acento por tela, como os Ajustes: Performance em laranja; boas-vindas e geral em azul.
            accents = new[] { da, pa, pa, da };

            header = new StepHeader { Location = new Point(Edge, HeaderY), Size = new Size(ContentW, HeaderH), Count = PageCount };
            Controls.Add(header);

            // ---------------- 1. Boas-vindas ----------------
            var welcome = NewPage();
            int y = Intro(welcome, L.T("O MouseModes troca o PC entre dois modos. Em quatro passos rápidos você deixa cada um do seu jeito, " +
                                       "e pode mudar tudo depois em Configurações.",
                                       "MouseModes switches your PC between two modes. In four quick steps you set each one your way, " +
                                       "and you can change everything later in Settings."));
            Card daily = ModeCard(GlyphKind.Monitor, Theme.DailyPalette.Fill, L.T("Dia a dia", "Daily"),
                L.T("O mouse do Windows como você já usa. O MouseModes não muda nada nele: é o modo de sempre, fora dos jogos.",
                    "Your Windows mouse, just as you use it now. MouseModes does not change anything in it: it is the everyday mode, outside games."));
            daily.Location = new Point(0, y + 16);
            welcome.Controls.Add(daily);
            Card perf = ModeCard(GlyphKind.Bolt, Theme.PerformancePalette.Fill, "Performance", PerformanceText(cfg));
            perf.Location = new Point(0, daily.Bottom + 12);
            welcome.Controls.Add(perf);
            var nothingYet = new InfoNote
            {
                Text = L.T("Nada é aplicado antes de Concluir. Pular deixa tudo como está.", "Nothing is applied before Finish. Skip leaves everything as it is."),
                Accent = da
            };
            nothingYet.Bounds = new Rectangle(0, perf.Bottom + 16, ContentW, InfoNote.HeightFor(nothingYet.Text, ContentW));
            welcome.Controls.Add(nothingYet);

            // ---------------- 2. Mouse no jogo (perfil Performance) ----------------
            var mouse = NewPage();
            y = Intro(mouse, L.T("Vale no modo Performance. O Dia a dia continua com o mouse do Windows.",
                                 "This applies in Performance mode. Daily mode keeps the Windows mouse."));
            speedTitle = SettingsLayout.RowTitle(L.T("Velocidade do ponteiro", "Pointer speed"));
            speed = new NeonSlider { Minimum = 1, Maximum = 20, Marker = 10, AccentA = pa, AccentB = pb };
            speedNote = SettingsLayout.Caption("", inner, SpeedNotes()); // alto o bastante para o texto mais comprido
            speed.ValueChanged += ShowSpeed;
            speed.Value = Math.Max(1, Math.Min(20, cfg.Performance.PointerSpeed));
            ShowSpeed(); // o 10 já é o valor inicial do slider: sem troca, sem evento
            precision = SettingsLayout.Toggle(L.T("Aceleração do Windows", "Windows acceleration"),
                L.T("\"Aprimorar precisão do ponteiro\": desligada é o recomendado", "\"Enhance pointer precision\": off is recommended"), pa, pb);
            precision.Switch.SetChecked(cfg.Performance.EnhancePointerPrecision, false);
            var pointer = Group(SettingsLayout.SliderCell(speedTitle, speed, speedNote, ContentW), precision);
            pointer.Location = new Point(0, y + 16);
            mouse.Controls.Add(pointer);

            // DPI do mouse: o medido com a régua (se houver) e o botão que abre a medição.
            string measureText = L.T("Medir o DPI", "Measure DPI");
            int measureW = ButtonWidth(120, measureText);
            int dpiTextW = inner - measureW - 12;
            var dpiTitle = SettingsLayout.RowTitle(L.T("DPI do mouse", "Mouse DPI"));
            dpiTitle.Location = new Point(SettingsGroup.Inset, 12);
            dpiTitle.Width = dpiTextW;
            dpiStatus = SettingsLayout.Caption(DpiText(cfg), dpiTextW, DpiText(12000, 12000), DpiText(0, 0));
            dpiStatus.Location = new Point(SettingsGroup.Inset, dpiTitle.Bottom + 2);
            int dpiH = Math.Max(64, dpiStatus.Bottom + 12);
            measureDpi = new NeonButton
            {
                Text = measureText,
                Glyph = GlyphKind.Ruler,
                Location = new Point(ContentW - SettingsGroup.Inset - measureW, (dpiH - 36) / 2),
                Size = new Size(measureW, 36),
                AccentA = pa,
                AccentB = pb,
                Enabled = this.host.OpenDpiMeasure != null
            };
            measureDpi.Click += (s, e) => { if (this.host.OpenDpiMeasure != null) this.host.OpenDpiMeasure(); };
            var dpiGroup = Group(Cell(dpiH, dpiTitle, dpiStatus, measureDpi));
            dpiGroup.Location = new Point(0, pointer.Bottom + Theme.Space.BetweenGroups);
            mouse.Controls.Add(dpiGroup);

            // ---------------- 3. Quando trocar sozinho ----------------
            var auto = NewPage();
            y = Intro(auto, L.T("Com um jogo da lista aberto, o MouseModes entra no Performance sozinho e volta ao Dia a dia quando ele fecha.",
                                "With a game from the list open, MouseModes switches to Performance by itself and goes back to Daily when it closes."));
            autoSwitch = SettingsLayout.Toggle(L.T("Trocar sozinho ao abrir um jogo", "Switch by itself when a game opens"),
                L.T("Desligado, você troca pelo atalho, pela janela ou pela bandeja", "Off, you switch with the hotkey, the window or the tray"), pa, pb);
            autoSwitch.Switch.SetChecked(cfg.AutoSwitch, false);
            autoLoaded = cfg.AutoSwitch;
            var autoGroup = Group(autoSwitch);
            autoGroup.Location = new Point(0, y + 16);
            auto.Controls.Add(autoGroup);

            gamesTitle = SettingsLayout.Header(L.T("Jogos instalados neste PC", "Games installed on this PC"));
            gamesTitle.RightColor = Theme.TextTertiary;
            gamesTitle.Bounds = new Rectangle(0, autoGroup.Bottom + 24, ContentW, 22);
            auto.Controls.Add(gamesTitle);
            gameList = GamePickerForm.PickerList(SelectionMode.One);
            gameList.DrawItem += DrawGame;
            gameList.MouseClick += (s, e) =>
            {
                int i = gameList.IndexFromPoint(e.Location);
                if (e.Button == MouseButtons.Left && i >= 0) ToggleGame(i);
            };
            gameList.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Space || e.Modifiers != Keys.None) return;
                e.Handled = e.SuppressKeyPress = true;
                if (gameList.SelectedIndex >= 0) ToggleGame(gameList.SelectedIndex);
            };
            gameList.SelectedIndexChanged += (s, e) => gameList.Invalidate();
            gameList.GotFocus += (s, e) =>
            {
                // Pelo Tab, o primeiro jogo já fica escolhido: o Espaço marca sem precisar das setas antes.
                if (gameList.SelectedIndex < 0 && gameList.Items.Count > 0) gameList.SelectedIndex = 0;
                gameList.Invalidate();
            };
            gameList.LostFocus += (s, e) => gameList.Invalidate();
            gameList.AccessibleName = L.T("Jogos instalados (Espaço marca ou desmarca)", "Installed games (Space checks or unchecks)");
            var listBounds = new Rectangle(0, gamesTitle.Bottom + 8, ContentW, GamePickerForm.PickerItemHeight * ListRows + 20);
            gameHost = new FieldHost(gameList) { Bounds = listBounds, Accent = pb, Visible = false };
            auto.Controls.Add(gameHost);
            gamesEmpty = new EmptyHint { Glyph = GlyphKind.Mouse, Framed = true, Bounds = listBounds, Text = L.T("Procurando jogos instalados...", "Looking for installed games...") };
            auto.Controls.Add(gamesEmpty);
            string[] notes = GamesNotes();
            gamesNote = SettingsLayout.Caption(notes[0], ContentW, notes);
            gamesNote.BackColor = Theme.Bg;
            gamesNote.Location = new Point(0, listBounds.Bottom + 8);
            auto.Controls.Add(gamesNote);
            ShowGameCount();

            // ---------------- 4. Atalho e inicialização ----------------
            var general = NewPage();
            y = Intro(general, L.T("O atalho troca de modo de qualquer lugar, até dentro do jogo.",
                                   "The hotkey switches modes from anywhere, even inside a game."));
            hotkeyBox = new HotkeyBox();
            uint savedMods;
            Keys savedKey;
            if (!HotkeyWindow.TryParse(cfg.CustomHotkey, out savedMods, out savedKey))
                HotkeyWindow.Choice(cfg.Hotkey, out savedMods, out savedKey);
            hotkeyBox.SetValue(savedMods, savedKey);
            const int sideW = 120;
            var hotkeyTitle = SettingsLayout.RowTitle(L.T("Atalho para trocar de modo", "Hotkey to switch modes"));
            hotkeyTitle.Bounds = new Rectangle(SettingsGroup.Inset, 12, inner, 20);
            var hotkeyHost = new FieldHost(hotkeyBox) { Location = new Point(SettingsGroup.Inset, hotkeyTitle.Bottom + 8), Size = new Size(inner - sideW - 8, 36), Accent = db };
            var hotkeyDefault = new NeonButton { Text = L.T("Padrão", "Default"), Location = new Point(ContentW - SettingsGroup.Inset - sideW, hotkeyHost.Top), Size = new Size(sideW, 36), AccentA = da, AccentB = db };
            hotkeyDefault.Click += (s, e) =>
            {
                uint mods;
                Keys key;
                HotkeyWindow.Choice(0, out mods, out key);
                hotkeyBox.SetValue(mods, key);
            };
            Label hotkeyNote = SettingsLayout.Caption(L.T("Clique no campo e aperte a combinação, com Ctrl ou Alt. Esc cancela.",
                                                          "Click the field and press the combination, with Ctrl or Alt. Esc cancels."), inner);
            hotkeyNote.Location = new Point(SettingsGroup.Inset, hotkeyHost.Bottom + 8);
            var hotkeyGroup = Group(Cell(hotkeyNote.Bottom + 12, hotkeyTitle, hotkeyHost, hotkeyDefault, hotkeyNote));
            hotkeyGroup.Location = new Point(0, y + 16);
            general.Controls.Add(hotkeyGroup);

            startWithWindows = SettingsLayout.Toggle(L.T("Iniciar com o Windows", "Start with Windows"),
                L.T("Abre direto na bandeja, sem mostrar a janela", "Opens straight in the tray, without showing the window"), da, db);
            try { startupLoaded = this.host.StartupEnabled != null && this.host.StartupEnabled(); }
            catch (Exception ex) { Log.Error(L.T("Ler Iniciar com o Windows", "Read Start with Windows"), ex); }
            startWithWindows.Switch.SetChecked(startupLoaded, false);
            notifications = SettingsLayout.Toggle(L.T("Mostrar avisos", "Show notices"),
                L.T("Perto do relógio, quando o modo muda", "Next to the clock, when the mode changes"), da, db);
            notifications.Switch.SetChecked(cfg.ShowNotifications, false);
            var startupHeader = SettingsLayout.Header(L.T("Inicialização e avisos", "Startup and notices"));
            startupHeader.Bounds = new Rectangle(0, hotkeyGroup.Bottom + 24, ContentW, 22);
            general.Controls.Add(startupHeader);
            var startupGroup = Group(startWithWindows, notifications);
            startupGroup.Location = new Point(0, startupHeader.Bottom + 8);
            general.Controls.Add(startupGroup);

            // ---------------- Páginas: todas com a altura da mais alta (os botões não pulam) ----------------
            pages = new[] { welcome, mouse, auto, general };
            int pageH = 0;
            foreach (Panel p in pages) pageH = Math.Max(pageH, ContentBottom(p));
            foreach (Panel p in pages)
            {
                p.Bounds = new Rectangle(Edge, PageY, ContentW, pageH);
                Controls.Add(p);
            }

            // ---------------- Rodapé: Pular à esquerda; Voltar e Próximo/Concluir à direita ----------------
            int ruleY = PageY + pageH + 20;
            Controls.Add(new SettingsForm.Rule { Location = new Point(0, ruleY), Size = new Size(Edge * 2 + ContentW, 1) });
            int buttonsY = ruleY + 1 + 16;
            string skipText = L.T("Pular", "Skip"), backText = L.T("Voltar", "Back");
            string nextText = L.T("Próximo", "Next"), finishText = L.T("Concluir", "Finish");
            int skipW = ButtonWidth(96, skipText), backW = ButtonWidth(104, backText), nextW = ButtonWidth(124, nextText, finishText);
            skip = new NeonButton { Text = skipText, Style = ButtonStyle.Ghost, Location = new Point(Edge, buttonsY), Size = new Size(skipW, 36) };
            next = new NeonButton { Text = nextText, Style = ButtonStyle.Primary, Location = new Point(Edge + ContentW - nextW, buttonsY), Size = new Size(nextW, 36) };
            back = new NeonButton { Text = backText, Style = ButtonStyle.Ghost, Location = new Point(next.Left - 8 - backW, buttonsY), Size = new Size(backW, 36) };
            skip.Click += (s, e) => SkipAndClose();
            back.Click += (s, e) => Back();
            next.Click += (s, e) => Next();
            // Na ordem do Tab: Pular, Voltar, Próximo (a ordem de leitura da linha).
            Controls.Add(skip);
            Controls.Add(back);
            Controls.Add(next);
            ClientSize = new Size(Edge * 2 + ContentW, buttonsY + 36 + 16);

            OnlyInteractiveTabStops(this);
            ShowPage(0);
            FinishLayout();
        }

        // ---------------- Montagem ----------------

        private static Panel NewPage()
        {
            return new Panel { BackColor = Theme.Bg, Size = new Size(ContentW, 10) };
        }

        /// <summary>Texto de abertura da página (TextSecondary 9); devolve o pé dele.</summary>
        private static int Intro(Panel page, string text)
        {
            Label intro = MeasuredNote(text, 0, 0, ContentW, Theme.TextSecondary, 9f);
            intro.BackColor = Theme.Bg;
            page.Controls.Add(intro);
            return intro.Bottom;
        }

        private static SettingsGroup Group(params Control[] rows)
        {
            var group = new SettingsGroup(ContentW);
            foreach (Control row in rows) group.AddRow(row);
            return group;
        }

        private static GroupCell Cell(int height, params Control[] children)
        {
            GroupCell cell = SettingsLayout.Cell(height, children);
            cell.Width = ContentW;
            return cell;
        }

        /// <summary>Cartão de um modo: ícone num círculo da cor do modo, o nome e o que ele faz.</summary>
        private static Card ModeCard(GlyphKind glyph, Color tone, string title, string text)
        {
            const int textX = 16 + 36 + 14, textW = ContentW - textX - 16;
            var card = new Card();
            card.Controls.Add(new IconBadge { Glyph = glyph, Tone = tone, Location = new Point(16, 16), Size = new Size(36, 36) });
            var name = new Label
            {
                Text = title,
                Font = Theme.Ui(10.5f, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Theme.Surface,
                UseMnemonic = false,
                Location = new Point(textX - TextInset, 14)
            };
            name.Size = new Size(textW, Theme.TextHeight(title, name.Font, textW));
            card.Controls.Add(name);
            Label body = MeasuredNote(text, textX, name.Bottom + 2, textW, Theme.TextSecondary, 9f);
            body.BackColor = Theme.Surface;
            card.Controls.Add(body);
            card.Size = new Size(ContentW, Math.Max(16 + 36, body.Bottom) + 16);
            return card;
        }

        /// <summary>Pé do conteúdo da página (o controle mais baixo).</summary>
        private static int ContentBottom(Control page)
        {
            int bottom = 0;
            foreach (Control c in page.Controls) bottom = Math.Max(bottom, c.Bottom);
            return bottom;
        }

        /// <summary>
        /// Só o que se usa pelo teclado fica no Tab (botões, chaves, slider, campo do atalho, lista). Os controles
        /// desenhados à mão (cartões, grupos, títulos) são selecionáveis por padrão e seriam paradas invisíveis.
        /// </summary>
        private static void OnlyInteractiveTabStops(Control root)
        {
            foreach (Control c in root.Controls)
            {
                c.TabStop = IsInteractive(c);
                OnlyInteractiveTabStops(c);
            }
        }

        internal static bool IsInteractive(Control c)
        {
            return c is NeonButton || c is ToggleSwitch || c is NeonSlider || c is HotkeyBox || c is ListBox || c is TextBox || c is Segmented;
        }

        // ---------------- Textos ----------------

        private static string[] SpeedNotes()
        {
            return new[]
            {
                L.T("1:1 — o ponteiro anda exatamente o que o sensor lê. É o recomendado para jogos.",
                    "1:1 — the pointer moves exactly what the sensor reads. It is the recommended value for games."),
                L.T("Multiplica o movimento e pode pular pixels. O recomendado é 10 (1:1).",
                    "Multiplies movement and may skip pixels. The recommended value is 10 (1:1)."),
                L.T("Reduz o movimento do sensor. O recomendado é 10 (1:1).",
                    "Reduces the sensor movement. The recommended value is 10 (1:1).")
            };
        }

        private void ShowSpeed()
        {
            int v = speed.Value;
            string[] notes = SpeedNotes();
            speedTitle.RightText = v + " / 20";
            speedTitle.Invalidate();
            speedNote.Text = v == 10 ? notes[0] : v > 10 ? notes[1] : notes[2];
        }

        internal static string DpiText(AppConfig cfg)
        {
            return DpiText(cfg.MeasuredDpi, cfg.MeasuredDpiFor);
        }

        internal static string DpiText(int measured, int declared)
        {
            if (measured <= 0)
                return L.T("Ainda não medido. Leva um minuto com uma régua, e o conversor de sensibilidade passa a usar o DPI real.",
                           "Not measured yet. It takes a minute with a ruler, and the sensitivity converter then uses the real DPI.");
            return L.T("Medido: ", "Measured: ") + measured + " DPI" +
                   (declared > 0 ? L.T(", com o programa do mouse em ", ", with the mouse software at ") + declared : "") + ". " +
                   L.T("Meça de novo se trocar de mouse.", "Measure again if you change mice.");
        }

        private static string[] GamesNotes()
        {
            return new[]
            {
                L.T("Marcado entra na lista de jogos; desmarcado sai dela. Outros jogos entram em Configurações → Jogos.",
                    "Checked goes into the game list; unchecked leaves it. Other games go in Settings → Games."),
                L.T("Os seus jogos entram em Configurações → Jogos, pelo nome do processo ou pela busca.",
                    "Your games go in Settings → Games, by process name or with the search.")
            };
        }

        /// <summary>
        /// O que o Performance faz além do mouse, lido do config (o assistente também abre para quem já mudou os Ajustes:
        /// promete só o que está ligado).
        /// </summary>
        internal static string PerformanceText(AppConfig cfg)
        {
            var extras = new List<string>();
            switch (cfg.Performance.PowerPlan)
            {
                case PowerPlanOption.Equilibrado: extras.Add(L.T("plano de energia Equilibrado", "the Balanced power plan")); break;
                case PowerPlanOption.AltoDesempenho: extras.Add(L.T("plano de energia Alto desempenho", "the High performance power plan")); break;
                case PowerPlanOption.DesempenhoMaximo: extras.Add(L.T("plano de energia Desempenho máximo", "the Ultimate Performance power plan")); break;
            }
            if (cfg.Performance.DisableUsbSelectiveSuspend) extras.Add(L.T("USB sempre ativo", "USB always on"));
            if (cfg.BoostGamePriority) extras.Add(L.T("prioridade alta para o jogo", "high priority for the game"));
            if (cfg.BlockWinKey) extras.Add(L.T("tecla Windows bloqueada no jogo", "the Windows key blocked in the game"));
            if (cfg.SilenceNotifications) extras.Add(L.T("notificações do Windows em silêncio", "Windows notifications silenced"));
            if (cfg.CalmBackground) extras.Add(L.T("os outros programas em segundo plano calmo", "the other programs calmed in the background"));
            bool closes = cfg.CloseAppsOnPerformance && cfg.AppsToClose.Count > 0;
            if (closes) extras.Add(L.T("fecha os programas da lista", "it closes the programs on the list"));

            string text = L.T("O mouse para jogar, que você ajusta no próximo passo.", "The mouse for gaming, which you set in the next step.");
            if (extras.Count == 0) return text;
            string list = extras.Count == 1 ? extras[0]
                : string.Join(", ", extras.GetRange(0, extras.Count - 1).ToArray()) + L.T(" e ", " and ") + extras[extras.Count - 1];
            text += L.T(" E também: ", " Plus: ") + list + ". " +
                    L.T("No Dia a dia, tudo volta como estava", "In Daily mode, everything goes back to how it was") +
                    (closes ? L.T(" (os programas fechados não reabrem).", " (closed programs do not reopen).") : ".");
            return text;
        }

        // ---------------- Navegação ----------------

        /// <summary>Página mostrada (0 a PageCount - 1).</summary>
        internal int Page
        {
            get { return page; }
        }

        internal bool IsLastPage
        {
            get { return page == PageCount - 1; }
        }

        private void ShowPage(int index)
        {
            page = Math.Max(0, Math.Min(PageCount - 1, index));
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == page;
            header.Step = page;
            header.Title = titles[page];
            header.Accent = accents[page];
            header.Invalidate();
            back.Enabled = page > 0;
            next.Text = IsLastPage ? L.T("Concluir", "Finish") : L.T("Próximo", "Next");
            next.AccentA = accents[page];
            next.AccentB = accents[page] == Theme.PerfA ? Theme.PerfB : Theme.DailyB;
            next.Invalidate();
            // O foco que estava na página escondida (ou no Voltar apagado) volta para o Próximo.
            if (IsHandleCreated && (ActiveControl == null || !ActiveControl.CanFocus)) next.Focus();
        }

        /// <summary>Próximo; na última página, Concluir.</summary>
        internal void Next()
        {
            if (done) return;
            if (IsLastPage) Finish();
            else ShowPage(page + 1);
        }

        internal void Back()
        {
            if (done || page == 0) return;
            ShowPage(page - 1);
        }

        // Enter em qualquer lugar (menos num botão, que se aciona, e no campo do atalho, que grava a tecla) = Próximo.
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter && !done)
            {
                Next();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            next.Focus(); // Enter já avança e o Tab segue para o conteúdo da página
            // Varrer as pastas dos jogos pode levar alguns segundos: fora da thread da tela (como na busca dos Ajustes).
            Func<List<InstalledGame>> find = host.FindGames;
            if (find == null)
            {
                FillGames(new List<InstalledGame>());
                return;
            }
            var worker = new System.Threading.Thread(() =>
            {
                List<InstalledGame> found;
                try { found = find() ?? new List<InstalledGame>(); }
                catch (Exception ex)
                {
                    Log.Error(L.T("Procurar jogos instalados", "Find installed games"), ex);
                    found = new List<InstalledGame>();
                }
                try
                {
                    if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(() => FillGames(found)));
                }
                catch (InvalidOperationException) { } // janela fechada no meio da busca
            });
            worker.IsBackground = true;
            worker.Start();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // Volta da medição do DPI: mostra o que ela guardou.
            dpiStatus.Text = DpiText(cfg);
        }

        /// <summary>Os jogos instalados achados, marcados os que já estão na lista de jogos.</summary>
        internal void FillGames(List<InstalledGame> found)
        {
            games.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (InstalledGame g in found ?? new List<InstalledGame>())
            {
                string process = g != null ? GameDetector.Normalize(g.Process) : "";
                if (process.Length == 0 || !seen.Add(process)) continue;
                games.Add(new GameItem
                {
                    Name = string.IsNullOrEmpty(g.Name) ? process : g.Name,
                    Process = process,
                    Store = g.Store,
                    Checked = cfg.Games.Exists(x => string.Equals(GameDetector.Normalize(x), process, StringComparison.OrdinalIgnoreCase))
                });
            }
            gameList.BeginUpdate();
            gameList.Items.Clear();
            foreach (GameItem g in games) gameList.Items.Add(g);
            gameList.EndUpdate();
            bool any = games.Count > 0;
            gameHost.Visible = any;
            gamesEmpty.Visible = !any;
            gamesEmpty.Text = L.T("Nenhum jogo da Steam ou da Epic encontrado neste PC.", "No Steam or Epic game found on this PC.");
            gamesNote.Text = GamesNotes()[any ? 0 : 1];
            GamesLoaded = true;
            ShowGameCount();
        }

        /// <summary>A busca dos jogos instalados terminou (o render espera por isto).</summary>
        internal bool GamesLoaded { get; private set; }

        private void ToggleGame(int index)
        {
            if (index < 0 || index >= games.Count) return;
            games[index].Checked = !games[index].Checked;
            // O texto do item (o que o leitor de tela lê) mudou junto com a marca.
            gameList.Items[index] = games[index];
            gameList.Invalidate();
            ShowGameCount();
        }

        private void ShowGameCount()
        {
            int marked = games.FindAll(g => g.Checked).Count;
            gamesTitle.RightText = games.Count == 0 ? "" : marked + L.T(" de ", " of ") + games.Count + L.T(" na lista", " in the list");
            gamesTitle.Invalidate();
        }

        private void DrawGame(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= games.Count) return;
            GameItem item = games[e.Index];
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            float k = gameList.DeviceDpi / 96f;
            ModePalette p = Theme.PerformancePalette;
            using (var bg = new SolidBrush(Theme.Surface2)) g.FillRectangle(bg, e.Bounds);
            var r = new RectangleF(e.Bounds.X + 0.5f, e.Bounds.Y + 1.5f, e.Bounds.Width - 3, e.Bounds.Height - 3);
            // O item escolhido só aparece com a lista em foco (é onde o Espaço vai marcar), na tinta do modo.
            if ((e.State & DrawItemState.Selected) != 0 && gameList.Focused)
                Theme.FillRounded(g, r, Theme.Radius.Sm, p.Tint);

            float box = 16 * k;
            var check = new RectangleF(r.X + 10 * k, r.Y + (r.Height - box) / 2f, box, box);
            if (item.Checked)
            {
                Theme.FillRounded(g, check, Theme.Radius.Xs * k, p.Fill);
                using (var mark = new SolidBrush(p.OnFill))
                    Theme.DrawGlyph(g, GlyphKind.Check, RectangleF.Inflate(check, -3 * k, -3 * k), mark, 1.8f * k);
            }
            else
            {
                Theme.FillRounded(g, check, Theme.Radius.Xs * k, Theme.Surface);
                Theme.StrokeRounded(g, check, Theme.Radius.Xs * k, Theme.BorderStrong, 1.2f * k);
            }

            // À direita o processo (o que vai para a lista) e a loja, em texto de apoio; o nome fica com o resto.
            string meta = item.Process + (string.IsNullOrEmpty(item.Store) ? "" : "  ·  " + item.Store);
            Font metaFont = Theme.Ui(Theme.TypeScale.Caption);
            float metaW;
            using (var format = new StringFormat(StringFormatFlags.NoWrap)) metaW = g.MeasureString(meta, metaFont, PointF.Empty, format).Width;
            float textX = check.Right + 10 * k;
            float room = r.Right - 12 * k - textX;
            metaW = Math.Min(metaW, room * 0.5f);
            Theme.DrawText(g, meta, metaFont, Theme.TextTertiary, new RectangleF(r.Right - 12 * k - metaW, r.Y, metaW, r.Height), StringAlignment.Far, StringAlignment.Center, false);
            Theme.DrawText(g, item.Name, Theme.Ui(10f), Theme.Text, new RectangleF(textX, r.Y, Math.Max(1, room - metaW - 12 * k), r.Height), StringAlignment.Near, StringAlignment.Center, false);
        }

        // ---------------- Concluir e pular ----------------

        /// <summary>As escolhas como estão nas páginas.</summary>
        internal SetupChoices Choices()
        {
            var c = new SetupChoices
            {
                PointerSpeed = speed.Value,
                EnhancePointerPrecision = precision.Switch.Checked,
                AutoSwitch = autoSwitch.Switch.Checked != autoLoaded ? (bool?)autoSwitch.Switch.Checked : null,
                HotkeyMods = hotkeyBox.Mods,
                HotkeyKey = hotkeyBox.Key,
                ShowNotifications = notifications.Switch.Checked,
                StartWithWindows = startWithWindows.Switch.Checked != startupLoaded ? (bool?)startWithWindows.Switch.Checked : null
            };
            foreach (GameItem g in games)
            {
                c.OfferedGames.Add(g.Process);
                if (g.Checked) c.CheckedGames.Add(g.Process);
            }
            return c;
        }

        /// <summary>
        /// Grava as escolhas no config (em memória: quem chama salva) e marca o assistente como feito. O "Iniciar com o
        /// Windows" só é gravado se mudou, pelo setStartup. Retorna o erro dele, ou null.
        /// </summary>
        internal static string Apply(AppConfig cfg, SetupChoices choices, Action<bool> setStartup)
        {
            cfg.Performance.PointerSpeed = Math.Max(1, Math.Min(20, choices.PointerSpeed));
            cfg.Performance.EnhancePointerPrecision = choices.EnhancePointerPrecision;
            if (choices.AutoSwitch.HasValue) cfg.AutoSwitch = choices.AutoSwitch.Value;

            // Do jeito dos Ajustes: a lista guarda o começo do nome do processo (sem ".exe"); quem sai leva junto as
            // configurações próprias dele. GameExes fica com o detector (ele tira o que saiu da lista).
            foreach (string offered in choices.OfferedGames)
            {
                string name = GameDetector.Normalize(offered);
                if (name.Length == 0) continue;
                Predicate<string> same = x => string.Equals(GameDetector.Normalize(x), name, StringComparison.OrdinalIgnoreCase);
                bool wanted = choices.CheckedGames.Exists(same);
                bool listed = cfg.Games.Exists(same);
                if (wanted && !listed) cfg.Games.Add(name);
                else if (!wanted && listed)
                {
                    cfg.Games.RemoveAll(same);
                    cfg.GameProfiles.RemoveAll(gp => gp != null && same(gp.Process));
                }
            }

            SettingsForm.StoreHotkey(cfg, choices.HotkeyMods, choices.HotkeyKey);
            cfg.ShowNotifications = choices.ShowNotifications;
            cfg.SetupPending = false;

            if (!choices.StartWithWindows.HasValue || setStartup == null) return null;
            try
            {
                setStartup(choices.StartWithWindows.Value);
                return null;
            }
            catch (Exception ex)
            {
                Log.Error(L.T("Iniciar com o Windows", "Start with Windows"), ex);
                return ex.Message;
            }
        }

        /// <summary>Pular: o assistente fica como visto e nada mais muda.</summary>
        internal static void Skip(AppConfig cfg)
        {
            cfg.SetupPending = false;
        }

        /// <summary>Concluir: grava as escolhas, avisa o TrayApp (que salva e aplica) e fecha.</summary>
        internal void Finish()
        {
            if (done) return;
            done = true;
            string error = Apply(cfg, Choices(), host.SetStartup);
            Log.Info(L.T("Primeira configuração concluída", "First setup finished"));
            if (error != null)
                ConfirmDialog.Inform(this, L.T("Iniciar com o Windows", "Start with Windows"),
                    L.T("As escolhas foram guardadas, mas não deu para mudar o \"Iniciar com o Windows\": ",
                        "Your choices were kept, but \"Start with Windows\" could not be changed: ") + error);
            var handler = Completed;
            if (handler != null) handler();
            Close();
        }

        /// <summary>Pulado (botão, Esc, X ou o app saindo): só marca como visto. Uma vez só.</summary>
        internal void Dismiss()
        {
            if (done) return;
            done = true;
            Skip(cfg);
            Log.Info(L.T("Primeira configuração pulada", "First setup skipped"));
            var handler = Dismissed;
            if (handler != null) handler();
        }

        private void SkipAndClose()
        {
            Dismiss();
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // O Windows desligando ou saindo da conta fecha todas as janelas: não é a pessoa pulando. Nada muda, e o
            // assistente aparece de novo na próxima vez, como quando o app sai pelo Sair.
            if (e.CloseReason == CloseReason.WindowsShutDown) done = true;
            else Dismiss();
            base.OnFormClosed(e);
        }

        /// <summary>Centraliza sobre a janela dada (a principal), dentro da área útil da tela dela.</summary>
        public void PlaceOver(Form other)
        {
            if (other == null || other.IsDisposed || !other.Visible || other.WindowState == FormWindowState.Minimized) return;
            Rectangle area = Screen.FromControl(other).WorkingArea;
            Rectangle o = other.Bounds;
            int x = o.Left + (o.Width - Width) / 2, y = o.Top + (o.Height - Height) / 2;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(Math.Max(area.Left, Math.Min(x, area.Right - Width)), Math.Max(area.Top, Math.Min(y, area.Bottom - Height)));
        }

        // ---------------- Cabeçalho ----------------

        /// <summary>"Passo 2 de 4" com os pontos dos passos e, embaixo, o título da página.</summary>
        private sealed class StepHeader : GControl
        {
            public int Step { get; set; }
            public int Count { get; set; }
            public string Title { get; set; }
            public Color Accent { get; set; }

            public StepHeader()
            {
                Title = "";
                Accent = Theme.DailyA;
                AccessibleRole = AccessibleRole.StaticText;
            }

            protected override bool Interactive { get { return false; } }

            internal string StepText
            {
                get { return L.T("Passo ", "Step ") + (Step + 1) + L.T(" de ", " of ") + Count; }
            }

            protected override void OnInvalidated(InvalidateEventArgs e)
            {
                base.OnInvalidated(e);
                AccessibleName = StepText + ": " + Title;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = Begin(e);
                float k = g.DpiX / 96f;
                ModePalette p = Theme.PaletteFor(Accent);
                // Pontos: o passo atual é uma pílula na cor da página; os feitos, a mesma cor apagada; os próximos, neutros.
                float dot = 6 * k, wide = 18 * k, gap = 6 * k, cy = 8 * k, x = 0;
                for (int i = 0; i < Count; i++)
                {
                    float w = i == Step ? wide : dot;
                    Color c = i == Step ? p.Fill : i < Step ? Theme.Alpha(p.Fill, 110) : Theme.BorderStrong;
                    Theme.FillRounded(g, new RectangleF(x, cy - dot / 2f, w, dot), dot / 2f, c);
                    x += w + gap;
                }
                Theme.DrawText(g, StepText, Theme.UiSemibold(Theme.TypeScale.Caption), Theme.TextTertiary,
                    new RectangleF(x + 4 * k, 0, Math.Max(1, Width - x - 4 * k), 16 * k), StringAlignment.Near, StringAlignment.Center, false);
                Theme.DrawText(g, Title, Theme.Title(Theme.TypeScale.H1), Theme.Text,
                    new RectangleF(-1, 20 * k, Width + 1, Height - 20 * k), StringAlignment.Near, StringAlignment.Center, false);
            }
        }
    }
}
