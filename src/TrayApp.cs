using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>
    /// Controla o app: tela principal, ícone da bandeja, atalho, detecção de jogos e extras do Performance.
    /// A tela principal pode ser fechada; o app continua rodando na bandeja.
    /// </summary>
    public class TrayApp : ApplicationContext
    {
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        private readonly AppConfig cfg;
        private readonly ModeManager modes;
        private readonly MainForm mainForm;
        private readonly NotifyIcon tray;
        private readonly ToolStripMenuItem perfItem;
        private readonly ToolStripMenuItem dailyItem;
        private readonly ToolStripMenuItem autoItem;
        private readonly Timer gameTimer;
        private readonly Timer updateTimer;
        private readonly HotkeyWindow hotkey;
        /// <summary>O atalho opcional que abre o Raio-X da última partida (outra janela invisível, outro registro).</summary>
        private readonly HotkeyWindow xrayHotkey;
        private readonly System.Threading.RegisteredWaitHandle showWait;
        private readonly System.Threading.RegisteredWaitHandle quitWait;
        private readonly GameBooster booster = new GameBooster();
        private readonly BackgroundCalmer calmer;
        private readonly GameResolution resolution;
        private readonly PowerModeKeeper powerMode;
        private bool batteryWarned; // já avisou que este jogo abriu na bateria
        private bool fpsSyncRunning, fpsSyncAgain;
        private bool fpsSyncAgainAutomatic; // o pedido que esperou veio só de gatilhos automáticos (sem aviso de placa sem limitador)
        private bool fpsExeLearned;         // o detector achou o executável de um jogo: grava o limite quando ele fechar
        private bool fpsSyncDeferred;       // uma gravação automática esperou o jogo: tenta de novo quando ele fechar
        private bool fpsAdminNoticeLogged;  // já anotou no log que a gravação automática espera o administrador
        private readonly GameExeWatch gameExes = new GameExeWatch(); // processos de cada jogo vistos nesta execução
        private readonly MatchRecorder recorder = new MatchRecorder();
        private readonly MouseGuard mouseGuard = new MouseGuard();
        private string guardNoticeTitle, guardNoticeText; // aviso do vigia guardado enquanto as notificações estão silenciadas
        private ToolTipIcon guardNoticeIcon;
        private readonly ToolStripMenuItem reportItem;
        private readonly ToolStripMenuItem historyItem;
        private readonly DarkMenuRenderer menuRenderer;
        private readonly WinKeyBlocker winKey;
        private readonly ForegroundWatcher foreground;

        private SettingsForm settingsForm;
        private SetupForm setupForm;
        private bool setupOffered; // a primeira configuração já abriu sozinha nesta execução
        private PollingRateForm pollingForm;
        private ClickTestForm clickForm;
        private AimTestForm aimForm;
        private SensitivityForm sensForm;
        private DpiMeasureForm dpiForm;
        private MatchReportForm reportForm;
        private MatchReport lastReport;     // Raio-X da última partida (desta execução ou a mais nova do histórico)
        private MatchRecord lastRecord;     // a mesma partida no formato do histórico, com os ajustes que valiam nela
        private MatchSettings matchSettings; // os ajustes do começo da partida em andamento
        private MatchHistoryForm historyForm;
        private DiagnosticsForm diagForm;
        private ReadinessForm readyForm;
        private IntPtr iconHandle = IntPtr.Zero;
        private string currentGame;
        private bool gameWasRunning;
        private bool autoActivated;
        private bool quiet = true;
        private bool trayHintShown;
        private Mode lastMode = Mode.DiaADia;
        private bool lastBoostShown;
        private List<MonitorStatus> monitors = new List<MonitorStatus>();
        private bool monitorWarned;
        private volatile bool quitting; // lido também pelas threads de fundo (PostToUi)
        private bool sessionEnded;      // o Windows encerrou a sessão: nada de instalar versão nova agora
        private ReleaseInfo pendingRelease; // versão nova esperando o fim do Performance para avisar
        private ReleaseInfo readyRelease;   // versão nova já baixada e conferida, esperando a hora de instalar
        private string readyInstaller;
        private bool downloading;
        private string deferredNotice; // tag da versão baixada já avisada como "esperando sair do Performance"
        private string balloonUrl;          // link do aviso que está na tela (só o de versão nova tem)
        private Action balloonAction;       // ou o que fazer ao clicar nele (abrir o Raio-X)
        private bool checkingUpdate;

        /// <param name="startHidden">true quando inicia com o Windows: fica só na bandeja.</param>
        /// <param name="showSignal">Sinal disparado quando o usuário abre o app de novo.</param>
        /// <param name="commands">Comandos de modo vindos de outra cópia (--performance, --daily, --toggle).</param>
        /// <param name="startCommand">Comando com que esta cópia foi aberta, ou null.</param>
        /// <param name="updated">Aberta pelo instalador depois de uma atualização sozinha.</param>
        public TrayApp(bool startHidden, System.Threading.EventWaitHandle showSignal, System.Threading.EventWaitHandle quitSignal,
                       CommandSignals commands = null, string startCommand = null, bool updated = false)
        {
            // O .exe que está rodando, para o pedido de administrador do limite de FPS conferir que é o mesmo no disco.
            FpsCap.RememberRunningImage();
            cfg = AppConfig.LoadOrCreate();
            L.Init(cfg.Language); // antes de criar qualquer tela
            Log.Info("MouseModes " + typeof(TrayApp).Assembly.GetName().Version.ToString(3) + L.T(" iniciado", " started") + (startHidden ? L.T(" (com o Windows)", " (with Windows)") : "") + " — " + Application.ExecutablePath);

            // Se o app caiu com as notificações silenciadas, devolve agora.
            if (cfg.NotificationBackup != null && cfg.NotificationBackup.Active)
            {
                Log.Warn(L.T("O app foi fechado sem restaurar as notificações da última vez; restaurando agora", "The app closed without restoring notifications last time; restoring them now"));
                NotificationSilencer.Restore(cfg);
            }
            BackgroundCalmer.Recover(cfg); // só faz algo se o app caiu com o segundo plano acalmado
            GameResolution.Recover(cfg);   // ou com a resolução de um jogo na tela
            // Ou no meio de uma partida com o Caça-travadinhas: a sessão de leitura dos quadros fica aberta no Windows.
            try { FrameProbe.StopLeftover(); }
            catch (Exception ex) { Log.Error(L.T("Fechar a leitura de quadros que sobrou", "Close the leftover frame reading"), ex); }
            calmer = new BackgroundCalmer(cfg);
            resolution = new GameResolution(cfg);
            powerMode = new PowerModeKeeper(cfg);
            powerMode.Restore(); // ou com o modo de energia em Melhor desempenho (volta na tomada)

            modes = new ModeManager(cfg);
            modes.RunningGame = () => currentGame;
            modes.ModeChanged += OnModeChanged;
            modes.PowerWarnings += warnings => PostToUi(() =>
                ShowBalloon(L.T("Plano de energia", "Power plan"), string.Join("\n", warnings), ToolTipIcon.Warning));
            winKey = new WinKeyBlocker(() => cfg.Games);

            // Mouse do jogo só com o jogo na tela (opção): troca a cada mudança de janela em primeiro plano.
            foreground = new ForegroundWatcher();
            foreground.Changed += name =>
            {
                modes.SetGameFocused(GameFocused());
                calmer.Release(name); // alt-tab para um programa acalmado: ele volta ao normal enquanto estiver na frente
            };

            // --- Tela principal ---
            mainForm = new MainForm();
            mainForm.ModeRequested += SwitchManually;
            mainForm.AutoToggled += ToggleAuto;
            mainForm.SettingsRequested += OpenSettings;
            mainForm.PollingRequested += OpenPolling;
            mainForm.ClickTestRequested += OpenClickTest;
            mainForm.AimTestRequested += OpenAimTest;
            mainForm.SensitivityRequested += OpenSensitivity;
            mainForm.QuitRequested += Quit;
            mainForm.HiddenToTray += OnHiddenToTray;
            mainForm.MonitorFixRequested += FixMonitors;
            mainForm.ReadinessRequested += OpenReadiness;
            mainForm.ShowAuto(cfg.AutoSwitch);
            IntPtr forceHandle = mainForm.Handle; // garante o handle para BeginInvoke

            // --- Monitores: checa agora e sempre que a configuração de vídeo mudar ---
            RefreshMonitors();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Microsoft.Win32.SystemEvents.SessionEnded += OnSessionEnded;

            // --- Menu da bandeja ---
            // Curto (TrayMenu): abrir | modos | partidas e ferramentas | app | sair. Tema escuro do app (DarkMenu).
            TrayMenu trayMenu = TrayMenu.Build(new TrayMenuActions
            {
                Open = ShowMain,
                Performance = () => SwitchManually(Mode.Performance),
                Daily = () => SwitchManually(Mode.DiaADia),
                ToggleAuto = ToggleAuto,
                Report = OpenReport,
                History = OpenHistory,
                Polling = OpenPolling,
                ClickTest = OpenClickTest,
                AimTest = OpenAimTest,
                DpiMeasure = OpenDpiMeasure,
                Sensitivity = OpenSensitivity,
                Settings = OpenSettings,
                Diagnostics = OpenDiagnostics,
                CheckUpdate = () => CheckForUpdate(true),
                Quit = Quit
            }, LanguageMenu());
            perfItem = trayMenu.Performance;
            dailyItem = trayMenu.Daily;
            autoItem = trayMenu.Auto;
            autoItem.Checked = cfg.AutoSwitch;
            reportItem = trayMenu.Report;
            historyItem = trayMenu.History;
            LoadLastMatch();
            ContextMenuStrip menu = trayMenu.Strip;
            menuRenderer = DarkMenu.Apply(menu);

            tray = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Text = "MouseModes",
                Visible = true
            };
            tray.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) ShowMain();
            };
            // O link fica até o próximo aviso: o "fechou" de um aviso substituído pode chegar depois do novo.
            tray.BalloonTipClicked += (s, e) => OpenBalloonLink();

            // --- Atalho global ---
            hotkey = new HotkeyWindow();
            hotkey.Pressed += Toggle;
            bool hotkeyPreferred = hotkey.Register(cfg.Hotkey, cfg.CustomHotkey);
            mainForm.ShowHotkey(hotkey.ActiveCaps);
            xrayHotkey = new HotkeyWindow();
            xrayHotkey.Pressed += OpenReportFromHotkey;
            bool xrayRegistered = RegisterXrayHotkey();

            // --- Abrir de novo o .exe traz esta janela em vez de abrir outra cópia ---
            if (showSignal != null)
            {
                showWait = System.Threading.ThreadPool.RegisterWaitForSingleObject(showSignal, (state, timedOut) => PostToUi(ShowMain), null, -1, false);
            }

            // --- O instalador pede para sair (MouseModes.exe --quit) antes de atualizar/desinstalar ---
            if (quitSignal != null)
            {
                quitWait = System.Threading.ThreadPool.RegisterWaitForSingleObject(quitSignal, (state, timedOut) =>
                    PostToUi(() => { Log.Info(L.T("Saída pedida pelo instalador", "Quit requested by the installer")); Quit(); }), null, -1, true);
            }

            // --- MouseModes.exe --performance / --daily / --toggle (Stream Deck, atalho, Agendador) ---
            if (commands != null)
            {
                commands.Listen(command => PostToUi(() => RunCommand(command)));
            }

            // "Iniciar com o Windows" aponta para o exe; se ele mudou de lugar (ex.: instalado), corrige.
            try { Startup.RefreshPath(); } catch (Exception ex) { Log.Error(L.T("Atualizar Iniciar com o Windows", "Update Start with Windows"), ex); }

            // Sempre começa no Dia a dia, sem regravar o Windows (só desfaz um Performance que ficou para trás).
            // Se um jogo já estiver aberto, o detector troca logo em seguida.
            modes.Start();

            gameTimer = new Timer { Interval = 3000 };
            gameTimer.Tick += (s, e) =>
            {
                CheckGames();
                // Com a janela aberta, a checagem se renova sozinha (tirou da tomada, abriu um programa pesado).
                if (mainForm.Visible && currentGame == null && DateTime.UtcNow - readinessAt > ReadinessMaxAge) RefreshReadiness(null);
            };
            gameTimer.Start();

            // Versão nova: confere de hora em hora se já passou um dia da última consulta. A primeira espera 1 min,
            // para não pesar na abertura junto com o Windows.
            updateTimer = new Timer { Interval = 60 * 1000 };
            updateTimer.Tick += (s, e) =>
            {
                updateTimer.Interval = 60 * 60 * 1000;
                InstallReadyUpdate(false); // baixada durante um jogo: instala agora, se o jogo já fechou
                if (!downloading && readyInstaller == null) Updater.Clean(); // sobra de uma atualização
                CheckForUpdate(false);
            };
            updateTimer.Start();
            CheckGames();

            quiet = false;

            // O download da atualização só serve até ela ser instalada; sobra dele não fica para trás.
            Updater.Clean();
            if (updated)
            {
                Log.Info(L.T("Atualizado sozinho para a versão ", "Updated by itself to version ") + UpdateChecker.Current);
                if (cfg.ShowNotifications)
                    ShowBalloon(L.T("MouseModes atualizado", "MouseModes updated"),
                        L.T("Agora na versão ", "Now on version ") + UpdateChecker.Current + L.T(". As configurações continuam as mesmas.", ". Your settings stay the same."),
                        ToolTipIcon.Info);
            }

            if (startCommand != null) RunCommand(startCommand);
            if (!startHidden) ShowMain();

            if (!hotkeyPreferred) WarnHotkey(L.T("Atalho alterado", "Hotkey changed"));
            else if (!xrayRegistered) WarnXrayHotkey(); // um aviso de cada vez: o do atalho de trocar de modo vem antes
        }

        /// <summary>Registra o atalho do Raio-X do config (ou solta, sem nenhum). False só se havia um e não deu.</summary>
        private bool RegisterXrayHotkey()
        {
            uint mods;
            Keys key;
            if (!HotkeyWindow.TryParse(cfg.XrayHotkey, out mods, out key))
            {
                xrayHotkey.Unregister();
                return true;
            }
            if (xrayHotkey.RegisterExact(mods, key))
            {
                Log.Info(L.T("Atalho do Raio-X: ", "X-ray hotkey: ") + HotkeyWindow.Describe(mods, key));
                return true;
            }
            Log.Warn(L.T("Atalho do Raio-X ", "X-ray hotkey ") + HotkeyWindow.Describe(mods, key) +
                     L.T(" já é usado por outro programa", " is already used by another program"));
            return false;
        }

        private void WarnXrayHotkey()
        {
            uint mods;
            Keys key;
            if (!HotkeyWindow.TryParse(cfg.XrayHotkey, out mods, out key)) return;
            ShowBalloon(L.T("Atalho do Raio-X em uso", "X-ray hotkey in use"),
                HotkeyWindow.Describe(mods, key) + L.T(" já é usado por outro programa. Escolha outro em Configurações → Geral.",
                                                       " is already used by another program. Pick another in Settings → General."), ToolTipIcon.Warning);
        }

        /// <summary>O atalho do Raio-X: abre o da última partida; sem nenhuma ainda, diz quando ele aparece.</summary>
        private void OpenReportFromHotkey()
        {
            if (lastReport != null)
            {
                OpenReport();
                return;
            }
            ShowBalloon(L.T("Raio-X da partida", "Match X-ray"),
                L.T("Ainda não há partida: o Raio-X aparece ao fim de cada partida de pelo menos 2 minutos no Performance.",
                    "No match yet: the X-ray shows up at the end of each match of at least 2 minutes in Performance."), ToolTipIcon.Info);
        }

        private void ShowMain()
        {
            if (mainForm.IsDisposed) return;
            RefreshMonitors();
            RefreshReadiness(null);
            mainForm.ShowAndFocus();
            // Instalação nova: a primeira vez que a janela aparece (aberta com o Windows, só quando a pessoa abrir), o
            // assistente abre por cima dela, uma vez. Com os Ajustes abertos espera: um Salvar deles depois do
            // assistente gravaria por cima as escolhas dele.
            if (cfg.SetupPending && !setupOffered && !Open(settingsForm))
            {
                setupOffered = true;
                OpenSetup();
            }
        }

        private static bool Open(Form form)
        {
            return form != null && !form.IsDisposed;
        }

        private void OnHiddenToTray()
        {
            if (trayHintShown) return;
            trayHintShown = true;
            ShowBalloon(L.T("MouseModes continua rodando", "MouseModes is still running"),
                L.T("Ele fica aqui perto do relógio. Clique no ícone para abrir de novo.", "It stays here next to the clock. Click the icon to open it again."), ToolTipIcon.Info);
        }

        // ---------------- Modos ----------------

        private void Toggle()
        {
            SwitchManually(modes.Current == Mode.Performance ? Mode.DiaADia : Mode.Performance);
        }

        /// <summary>Comando da linha de comando: conta como troca manual, como o atalho.</summary>
        private void RunCommand(string command)
        {
            if (quitting) return;
            Log.Info(L.T("Comando recebido: ", "Command received: ") + command);
            if (command == CommandSignals.Performance) SwitchManually(Mode.Performance);
            else if (command == CommandSignals.Daily) SwitchManually(Mode.DiaADia);
            else if (command == CommandSignals.Toggle) Toggle();
        }

        private void SwitchManually(Mode mode)
        {
            // Escolha manual vence a automática: não volta sozinho quando o jogo fechar.
            autoActivated = false;
            modes.Apply(mode, L.T("Troca manual", "Manual switch"));
        }

        private void ToggleAuto()
        {
            cfg.AutoSwitch = !cfg.AutoSwitch;
            autoItem.Checked = cfg.AutoSwitch;
            mainForm.ShowAuto(cfg.AutoSwitch);
            gameWasRunning = false; // reavalia na próxima checagem
            Log.Info(L.T("Troca automática ", "Automatic switch ") + (cfg.AutoSwitch ? L.T("ligada", "on") : L.T("desligada", "off")));
            SaveConfig();
            if (cfg.AutoSwitch) CheckGames();
        }

        private void CheckGames()
        {
            CheckRunningGame();
            GuardMouse(); // depois da troca automática: confere o mouse do modo que ficou valendo
            TrackMatch(); // depois da troca automática: ao fim da partida, o Dia a dia já devolveu as notificações
        }

        private void CheckRunningGame()
        {
            var gameProcesses = new List<RunningGame>();
            string game = GameDetector.FindRunning(cfg.Games, gameProcesses);
            bool running = game != null;

            if (game != currentGame)
                Log.Info(running ? L.T("Jogo detectado: ", "Game detected: ") + game : L.T("Jogo fechado: ", "Game closed: ") + currentGame);

            // Segundo plano calmo: pega os programas abertos depois de entrar no Performance. Vem antes da prioridade
            // alta: um jogo aberto pela Steam acalmada herda a prioridade baixa e precisa voltar ao Normal primeiro,
            // senão a prioridade alta guardaria o abaixo do normal para devolver no fim.
            if (modes.Current == Mode.Performance && cfg.CalmBackground)
                calmer.Calm(cfg.Games, foreground.ProcessName);

            // Prioridade alta: aplica a processos novos do jogo (o FiveM, por exemplo, abre o processo do GTA depois).
            if (running && modes.Current == Mode.Performance && cfg.BoostGamePriority)
                booster.Boost(cfg.Games);
            else if (!running)
                booster.Prune();

            // Resolução do perfil do jogo: entra com o jogo aberto no Performance, sai quando ele fecha.
            resolution.Ensure(running && modes.Current == Mode.Performance ? cfg.PerformanceFor(game).Resolution : null);
            // A cada 3 s: pega também a volta para a tomada (na bateria o app não mexe no modo de energia).
            powerMode.Ensure(WantBestPowerMode());

            bool gameChanged = game != currentGame;
            if (!running) batteryWarned = false;
            else if (gameChanged) WarnIfOnBattery(game);

            // Limite de FPS: a lista guarda o começo do nome; o driver precisa do executável exato que abriu. Um item pode
            // pegar vários processos (FiveM.exe e FiveM_b3095_GTAProcess.exe): vale o maior, reavaliado só quando abre
            // processo novo do jogo (o launcher que sobra depois do jogo fechar não toma o lugar dele).
            if (!running) gameExes.Clear();
            if (running && cfg.RememberGameExe(gameProcesses, gameExes))
            {
                SaveConfig();
                fpsExeLearned = true;
            }
            else if (!running && (fpsExeLearned || fpsSyncDeferred))
            {
                fpsExeLearned = false; // o jogo fechou: grava agora, nunca no meio da partida
                fpsSyncDeferred = false;
                SyncFpsCaps(true);
            }
            if (gameChanged || booster.AnyBoosted != lastBoostShown)
            {
                currentGame = game;
                lastBoostShown = booster.AnyBoosted;
                mainForm.ShowGame(game, booster.AnyBoosted);
            }

            if (running == gameWasRunning)
            {
                // Trocou de um jogo para outro sem sair do Performance: aplica o perfil do jogo novo.
                if (gameChanged && modes.Current == Mode.Performance && cfg.PerformanceFor(game) != modes.CurrentProfile)
                    modes.Apply(Mode.Performance, running ? L.T("Perfil do jogo: ", "Game profile: ") + game : L.T("Perfil Performance", "Performance profile"));
                return;
            }
            gameWasRunning = running;

            if (!cfg.AutoSwitch)
            {
                if (modes.Current == Mode.Performance && cfg.PerformanceFor(game) != modes.CurrentProfile)
                    modes.Apply(Mode.Performance, running ? L.T("Perfil do jogo: ", "Game profile: ") + game : L.T("Perfil Performance", "Performance profile"));
                return;
            }

            if (running && modes.Current != Mode.Performance)
            {
                autoActivated = true;
                modes.Apply(Mode.Performance, L.T("Jogo detectado: ", "Game detected: ") + game);
            }
            else if (running && cfg.PerformanceFor(game) != modes.CurrentProfile)
            {
                modes.Apply(Mode.Performance, L.T("Perfil do jogo: ", "Game profile: ") + game);
            }
            else if (!running && autoActivated)
            {
                autoActivated = false;
                if (modes.Current == Mode.Performance)
                    modes.Apply(Mode.DiaADia, L.T("Jogo fechado", "Game closed"));
            }
            else if (!running && modes.Current == Mode.Performance && modes.CurrentGameProfile != null)
            {
                modes.Apply(Mode.Performance, L.T("Perfil Performance", "Performance profile"));
            }
        }

        // ---------------- Vigia do mouse ----------------

        /// <summary>
        /// No Performance, confere se outro programa mudou o mouse do modo; se mudou, aplica de novo e avisa (o aviso na
        /// tela só na primeira vez de cada Performance, e ao desistir). No Dia a dia o mouse do Windows é o da pessoa.
        /// </summary>
        private void GuardMouse()
        {
            if (quitting || !cfg.GuardMouse) return;
            MouseProfile expected = modes.ExpectedMouse;
            if (expected == null) return;
            MouseProfile actual;
            try { actual = MouseSettings.Read(); }
            catch (Exception ex) { Log.Error(L.T("Vigia do mouse: ler o mouse", "Mouse watch: read the mouse"), ex); return; }

            GuardAction action = mouseGuard.Check(expected, actual, DateTime.UtcNow);
            if (action == GuardAction.None) return;
            string what = MouseGuard.Describe(expected, actual);
            List<string> culprits = MouseGuard.LikelyCulprits(RunningProcessNames());
            if (action == GuardAction.GiveUp)
            {
                string text = MouseGuard.GaveUpMessage(what, culprits);
                Log.Warn(L.T("Vigia do mouse: ", "Mouse watch: ") + text);
                GuardNotice(L.T("Mouse mudado de novo", "Mouse changed again"), text, ToolTipIcon.Warning);
                return;
            }
            try { modes.ReapplyMouse(); }
            catch (Exception ex)
            {
                Log.Error(L.T("Vigia do mouse: aplicar de novo", "Mouse watch: reapply"), ex);
                return;
            }
            string fixedText = MouseGuard.FixedMessage(what, culprits);
            Log.Warn(L.T("Vigia do mouse: ", "Mouse watch: ") + fixedText);
            if (mouseGuard.FixesSinceReset == 1)
                GuardNotice(L.T("Mouse do Performance de volta", "Performance mouse back"), fixedText, ToolTipIcon.Info);
        }

        /// <summary>
        /// Avisa já, ou, com as notificações do Windows silenciadas pelo Performance (o aviso não apareceria), guarda para
        /// mostrar ao sair dele. O mais novo vale: a desistência substitui o "de volta".
        /// </summary>
        private void GuardNotice(string title, string text, ToolTipIcon icon)
        {
            if (!cfg.ShowNotifications) return;
            if (cfg.NotificationBackup != null && cfg.NotificationBackup.Active)
            {
                guardNoticeTitle = title;
                guardNoticeText = text;
                guardNoticeIcon = icon;
                return;
            }
            ShowBalloon(title, text, icon);
        }

        /// <summary>Nomes dos processos abertos (só para apontar um programa de mouse no aviso).</summary>
        private static List<string> RunningProcessNames()
        {
            var names = new List<string>();
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses())
            {
                try { names.Add(p.ProcessName); }
                catch { }
                finally { p.Dispose(); }
            }
            return names;
        }

        // ---------------- Raio-X da partida ----------------

        /// <summary>Partida = jogo da lista aberto com o Performance ativo. Lê os processos a cada checagem (3 s).</summary>
        private void TrackMatch()
        {
            if (quitting) return;
            if (currentGame != null && modes.Current == Mode.Performance)
            {
                if (!recorder.Recording)
                {
                    recorder.MeasureNetwork = cfg.MeasureNetwork; // desligado em Ajustes → Privacidade: nenhum ping
                    recorder.MeasureFrames = FramePermission.Allowed; // Caça-travadinhas: só com a permissão do Windows
                    recorder.Start(currentGame);
                    matchSettings = MatchSettings.From(cfg, currentGame); // o que valia no começo, para comparar com a próxima
                }
                recorder.Sample(cfg.Games);
            }
            else if (recorder.Recording)
            {
                FinishMatch();
            }
        }

        private void FinishMatch()
        {
            MatchReport report = recorder.Stop();
            if (report == null) return; // curta demais
            lastReport = report;
            lastRecord = MatchRecord.From(report, matchSettings ?? MatchSettings.From(cfg, report.Game), DateTime.UtcNow);
            FpsDrop drop = null;
            if (cfg.KeepMatchHistory && MatchHistory.Save(lastRecord) != null)
            {
                historyItem.Enabled = true;
                List<MatchRecord> history = MatchHistory.Load();
                if (historyForm != null && !historyForm.IsDisposed) historyForm.Fill(history);
                // Bem abaixo do habitual deste jogo (com o mesmo limite de FPS): vai na primeira linha do aviso.
                drop = MatchTrend.Drop(history, lastRecord);
                if (drop != null) Log.Info(L.T("Tendência: ", "Trend: ") + drop.Text());
            }
            reportItem.Enabled = true;

            var lines = report.Culprits.ConvertAll(c => c.Name + " (" + MatchReport.Describe(c) + ")");
            Log.Info(L.T("Raio-X da partida (", "Match X-ray (") + report.Game + ", " + MatchReport.FormatDuration(report.Duration) + "): " +
                     (lines.Count == 0 ? L.T("nada pesou em segundo plano", "nothing weighed in the background") : string.Join("; ", lines.ToArray())));
            NetworkReport net = report.Network;
            if (net != null)
            {
                var spikes = net.Spikes.ConvertAll(NetworkReport.Describe);
                Log.Info(L.T("Raio-X da rede: ", "Network X-ray: ") + net.Summary() + " · " + net.VerdictText() +
                         (spikes.Count == 0 ? "" : " [" + string.Join("; ", spikes.ToArray()) + "]"));
            }

            FrameReport frames = report.Frames;
            if (frames != null)
            {
                var worst = frames.Worst.ConvertAll(FrameReport.Describe);
                Log.Info(L.T("Caça-travadinhas: ", "Stutter finder: ") + frames.Summary() +
                         (frames.FromDriver ? L.T(" (pelo driver de vídeo: Vulkan/OpenGL)", " (from the graphics driver: Vulkan/OpenGL)") : "") +
                         (worst.Count == 0 ? "" : " [" + string.Join("; ", worst.ToArray()) + "]"));
            }
            else if (report.FramesMissing != null)
            {
                Log.Info(L.T("Caça-travadinhas: quadros não medidos (", "Stutter finder: frames not measured (") + report.FramesMissing + ")");
            }

            CpuSpeedReport cpu = report.CpuSpeed;
            if (cpu != null)
            {
                var slow = cpu.Worst.ConvertAll(CpuSpeedReport.Describe);
                Log.Info(L.T("Processador na partida: ", "CPU during the match: ") + cpu.Summary() +
                         (slow.Count == 0 ? "" : " [" + string.Join("; ", slow.ToArray()) + "]"));
            }

            bool badNetwork = net != null && net.Verdict != NetVerdict.Stable;
            bool stutters = frames != null && frames.StutterCount > 0;
            bool throttled = cpu != null && cpu.Limited;
            if ((report.Culprits.Count == 0 && !badNetwork && !stutters && !throttled && drop == null) || !cfg.ShowNotifications) return;
            // Em ordem de importância: a queda em relação ao habitual (o resumo da partida), o que pesou em segundo plano (é
            // o que dá para resolver), as travadinhas, a rede e o processador.
            var body = new List<string>();
            if (drop != null) body.Add(drop.Text());
            if (report.Culprits.Count > 0)
            {
                Culprit top = report.Culprits[0];
                body.Add(top.Name + L.T(" foi o que mais pesou em segundo plano (", " weighed the most in the background (") + MatchReport.Describe(top) + ").");
            }
            if (frames != null) body.Add(frames.Summary() + ".");
            if (badNetwork)
                body.Add(L.T("Rede: ", "Network: ") +
                         (net.SpikeCount > 0
                             ? net.SpikeCount + L.T(" pico(s) de ping", " ping spike(s)")
                             : L.T("perda de ", "") + net.LossPercent.ToString("0.#") + L.T("% dos pings", "% ping loss")) +
                         NetSource(net) + ".");
            if (throttled)
                body.Add(L.T("Processador freado ", "CPU throttled for ") + CpuSpeedReport.Span(cpu.LimitedSeconds) +
                         L.T(" (até ", " (down to ") + Math.Round(cpu.LowestLimit) + L.T("% da velocidade).", "% speed)."));
            ShowBalloonWithAction(FitBalloonTitle(L.T("Raio-X da partida: ", "Match X-ray: ") + report.Game),
                MatchBalloonText(body, L.T("Clique para ver e resolver.", "Click to see and fix it.")), ToolTipIcon.Info, OpenReport);
        }

        /// <summary>Limites do Windows para o aviso da bandeja (sem o caractere nulo do fim): o resto é cortado.</summary>
        internal const int BalloonTextMax = 255;
        internal const int BalloonTitleMax = 63;

        /// <summary>
        /// Texto do aviso do fim da partida: até 3 linhas, na ordem recebida (a mais importante primeiro), e a chamada
        /// para clicar sempre inteira no fim. Se passar do limite do Windows, saem as últimas linhas e, sobrando uma só
        /// longa demais, ela termina em "…".
        /// </summary>
        internal static string MatchBalloonText(IList<string> lines, string action)
        {
            action = action ?? "";
            var kept = new List<string>();
            foreach (string line in lines)
                if (!string.IsNullOrEmpty(line) && kept.Count < 3) kept.Add(line);

            int room = BalloonTextMax - action.Length - 1; // o "\n" antes da chamada
            string body = string.Join("\n", kept.ToArray());
            while (kept.Count > 1 && body.Length > room)
            {
                kept.RemoveAt(kept.Count - 1);
                body = string.Join("\n", kept.ToArray());
            }
            if (body.Length == 0 || room < 2) return action.Length > BalloonTextMax ? action.Substring(0, BalloonTextMax) : action;
            if (body.Length > room) body = body.Substring(0, room - 1).TrimEnd() + "…";
            return body + "\n" + action;
        }

        /// <summary>Título do aviso dentro do limite do Windows (nome de jogo longo termina em "…").</summary>
        internal static string FitBalloonTitle(string title)
        {
            title = title ?? "";
            return title.Length <= BalloonTitleMax ? title : title.Substring(0, BalloonTitleMax - 1).TrimEnd() + "…";
        }

        /// <summary>", vindos do Wi-Fi" para o aviso (vazio se não deu para saber).</summary>
        private static string NetSource(NetworkReport net)
        {
            switch (net.Verdict)
            {
                case NetVerdict.Local: return net.Wifi ? L.T(", vindos do Wi-Fi", ", from the Wi-Fi") : L.T(", vindos da sua rede", ", from your network");
                case NetVerdict.Internet: return L.T(", vindos da internet", ", from the internet");
                default: return "";
            }
        }

        private void OpenReport()
        {
            if (lastReport == null) return;
            if (reportForm != null && !reportForm.IsDisposed) reportForm.Close();
            List<MatchRecord> history = MatchHistory.Load();
            // A anotação pode ter sido escrita depois (em Partidas anteriores): a do disco é a que vale.
            if (lastRecord != null && lastRecord.FilePath != null)
            {
                MatchRecord saved = history.Find(r => string.Equals(r.FilePath, lastRecord.FilePath, StringComparison.OrdinalIgnoreCase));
                if (saved != null) lastRecord.Note = saved.Note;
            }
            MatchRecord previous = lastRecord != null ? MatchHistory.Previous(history, lastRecord) : null;
            reportForm = new MatchReportForm(lastReport, cfg, SaveConfig, lastRecord, previous);
            reportForm.Show();
            reportForm.Activate();
        }

        /// <summary>Ao abrir o app: a partida mais nova do histórico vira o "Raio-X da última partida".</summary>
        private void LoadLastMatch()
        {
            List<MatchRecord> history = MatchHistory.Load();
            historyItem.Enabled = history.Count > 0;
            if (history.Count == 0) return;
            lastRecord = history[0];
            lastReport = lastRecord.ToReport();
            reportItem.Enabled = true;
        }

        private void OpenHistory()
        {
            if (historyForm != null && !historyForm.IsDisposed)
            {
                historyForm.Fill(MatchHistory.Load());
                historyForm.Activate();
                return;
            }
            historyForm = new MatchHistoryForm(cfg, SaveConfig, OnHistoryCleared);
            historyForm.Show();
            historyForm.Activate();
        }

        /// <summary>A pessoa apagou o histórico: a última partida também sai da bandeja (ela estava nele).</summary>
        private void OnHistoryCleared()
        {
            List<MatchRecord> left = MatchHistory.Load();
            historyItem.Enabled = left.Count > 0;
            if (reportForm != null && !reportForm.IsDisposed) reportForm.Close();
            if (left.Count > 0)
            {
                lastRecord = left[0];
                lastReport = lastRecord.ToReport();
                return;
            }
            lastRecord = null;
            lastReport = null;
            reportItem.Enabled = false;
        }

        private void OnModeChanged(Mode mode, string reason, List<string> warnings)
        {
            mouseGuard.Reset(); // modo aplicado (de novo): o vigia começa do zero
            bool perf = mode == Mode.Performance;
            perfItem.Checked = perf;
            dailyItem.Checked = !perf;
            menuRenderer.CurrentMode = mode; // cor do ponto da troca automática marcada
            tray.Text = perf ? "MouseModes — Performance" : L.T("MouseModes — Dia a dia", "MouseModes — Daily");
            SetTrayIcon(mode);

            string shown = reason;
            if (perf && modes.CurrentGameProfile != null && reason.IndexOf(L.T("Perfil", "profile"), StringComparison.OrdinalIgnoreCase) < 0)
                shown += L.T("  ·  perfil próprio", "  ·  own profile");
            mainForm.ShowMode(mode, shown, modes.CurrentProfile);

            bool entering = perf && lastMode != Mode.Performance;
            lastMode = mode;

            // Avisos primeiro: depois disso as notificações podem ficar silenciadas.
            if (warnings.Count > 0)
            {
                ShowBalloon(L.T("Alguns ajustes falharam", "Some settings failed"), string.Join("\n", warnings), ToolTipIcon.Warning);
            }
            else if (!quiet && cfg.ShowNotifications && !(mainForm.Visible && mainForm.ContainsFocus))
            {
                // Com a janela em foco o aviso é redundante: a própria tela já mostra o modo.
                ShowBalloon(perf ? L.T("Modo Performance", "Performance mode") : L.T("Modo Dia a dia", "Daily mode"), shown, ToolTipIcon.Info);
            }

            ApplyExtras(perf, entering);
            modes.SetGameFocused(GameFocused());
            if (!perf)
            {
                if (guardNoticeText != null)
                {
                    // As notificações voltaram (ApplyExtras): o aviso do vigia que ficou esperando aparece agora.
                    if (cfg.ShowNotifications) ShowBalloon(guardNoticeTitle, guardNoticeText, guardNoticeIcon);
                    guardNoticeText = null;
                }
                ShowPendingUpdate();       // saiu do jogo: agora pode avisar da versão nova
                InstallReadyUpdate(false); // ou instalar a que já foi baixada
            }
        }

        private bool GameFocused()
        {
            string name = foreground.ProcessName;
            return name != null && GameBooster.Matches(name, cfg.Games);
        }

        /// <summary>Modo de energia em Melhor desempenho: no Performance com um plano escolhido (MANTER não mexe na energia).</summary>
        private bool WantBestPowerMode()
        {
            return modes.Current == Mode.Performance && modes.CurrentProfile != null && modes.CurrentProfile.PowerPlan != PowerPlanOption.NaoAlterar;
        }

        /// <summary>Jogo aberto na bateria: o Windows segura processador e placa para poupar carga. Avisa uma vez por partida.</summary>
        private void WarnIfOnBattery(string game)
        {
            if (batteryWarned || powerMode.OnAC) return;
            batteryWarned = true;
            int percent = PowerSource.BatteryPercent;
            Log.Info(game + L.T(" abriu na bateria", " opened on battery") + (percent >= 0 ? " (" + percent + "%)" : ""));
            if (cfg.ShowNotifications)
                ShowBalloon(L.T("Jogando na bateria", "Playing on battery"),
                            L.T("Na bateria o Windows segura o processador e a placa de vídeo para poupar carga. Na tomada, o jogo roda solto.",
                                "On battery Windows holds back the CPU and the graphics card to save charge. Plugged in, the game runs freely."),
                            ToolTipIcon.Warning);
        }

        /// <summary>Tudo que só vale no Performance: prioridade, teclas, notificações, fechar programas, aviso de monitor.</summary>
        private void ApplyExtras(bool perf, bool entering)
        {
            // O calmante vem antes da prioridade alta (como em CheckRunningGame): um jogo que herdou a prioridade baixa
            // volta ao Normal primeiro, e a prioridade alta guarda o Normal para devolver no fim.
            if (perf && cfg.CalmBackground) calmer.Calm(cfg.Games, foreground.ProcessName);
            else calmer.RestoreAll();

            if (perf && cfg.BoostGamePriority) booster.Boost(cfg.Games);
            else booster.RestoreAll();

            resolution.Ensure(perf && currentGame != null ? cfg.PerformanceFor(currentGame).Resolution : null);
            powerMode.Ensure(perf && WantBestPowerMode());

            if (perf && cfg.BlockWinKey) winKey.Enable();
            else winKey.Disable();

            if (perf && cfg.DisableAccessibilityHotkeys) AccessibilityHotkeys.Disable();
            else AccessibilityHotkeys.Restore();

            if (perf && cfg.SilenceNotifications) NotificationSilencer.Silence(cfg);
            else NotificationSilencer.Restore(cfg);

            if (currentGame != null || lastBoostShown)
            {
                lastBoostShown = booster.AnyBoosted;
                mainForm.ShowGame(currentGame, lastBoostShown);
            }

            if (!entering) return;

            if (cfg.CloseAppsOnPerformance && cfg.AppsToClose.Count > 0)
            {
                AppCloser.CloseAsync(cfg.AppsToClose, cfg.Games, cfg.ForceCloseApps, (closed, failed) =>
                {
                    if (closed.Count == 0 && failed.Count == 0) return;
                    PostToUi(() =>
                    {
                        var lines = new List<string>();
                        if (closed.Count > 0) lines.Add(L.T("Fechados: ", "Closed: ") + string.Join(", ", closed.ToArray()));
                        if (failed.Count > 0) lines.Add(L.T("Não fecharam: ", "Did not close: ") + string.Join(", ", failed.ToArray()) + L.T(" (ative \"Forçar\" no Turbo)", " (turn on \"Force\" in Turbo)"));
                        ShowBalloon(L.T("Programas em segundo plano", "Background programs"), string.Join("\n", lines.ToArray()),
                            failed.Count > 0 ? ToolTipIcon.Warning : ToolTipIcon.Info);
                    });
                });
            }

            if (cfg.MonitorCheck && !monitorWarned)
            {
                MonitorStatus low = monitors.Find(m => m.BelowMax);
                if (low != null)
                {
                    monitorWarned = true;
                    Log.Warn(low.Label + L.T(" em ", " at ") + low.CurrentHz + L.T(" Hz (aceita ", " Hz (supports ") + low.MaxHz + " Hz)");
                    ShowBalloon(low.Label + L.T(" em ", " at ") + low.CurrentHz + " Hz",
                        L.T("Ele aceita ", "It supports ") + low.MaxHz + L.T(" Hz. Ajuste na tela do MouseModes para ter menos delay.", " Hz. Fix it on the MouseModes screen for less delay."),
                        ToolTipIcon.Warning);
                }
            }
        }

        // ---------------- Monitores ----------------

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            PostToUi(() =>
            {
                RefreshMonitors();
                // O limite AUTO segue a taxa de verdade do monitor. Nunca no meio da partida: o próprio jogo troca a tela.
                if (currentGame == null && FpsCap.UsesAuto(cfg)) SyncFpsCaps(true);
            });
        }

        /// <summary>
        /// Limite de FPS por jogo: grava no driver o que mudou na tela de jogos (ao salvar os Ajustes, ao mudar a taxa do
        /// monitor ou ao achar o executável de um jogo; nunca durante a partida). O driver pode pedir administrador; isso
        /// roda fora da tela e o resultado vem num aviso.
        /// </summary>
        /// <param name="automatic">Não foi a pessoa que salvou: sem aviso de placa sem limitador, sem mexer no AUTO
        /// enquanto a taxa do monitor não puder ser lida, nunca com um jogo da lista aberto (ou abrindo) e nunca com
        /// pedido de administrador — o que precisar dele fica para quando a pessoa salvar os Ajustes.</param>
        private void SyncFpsCaps(bool automatic = false)
        {
            if (fpsSyncRunning)
            {
                fpsSyncAgainAutomatic = fpsSyncAgain ? fpsSyncAgainAutomatic && automatic : automatic;
                fpsSyncAgain = true;
                return;
            }
            int refresh = FpsCap.PrimaryRefresh();
            // Taxa desconhecida agora (o monitor trocando de modo): o AUTO sairia do driver. Fica para o próximo gatilho.
            if (automatic && refresh <= 0 && FpsCap.UsesAuto(cfg)) return;
            List<FpsCapChange> changes = FpsCap.Plan(FpsCap.Wanted(cfg, refresh), cfg.FpsCapsApplied);
            if (changes.Count == 0) return;
            if (!automatic) fpsAdminNoticeLogged = false; // a pessoa salvou: um próximo aviso automático volta ao log
            // Olha os processos agora, não só o jogo da última checagem: um jogo pode estar abrindo neste momento.
            if (automatic && GameDetector.FindRunning(cfg.Games) != null)
            {
                fpsSyncDeferred = true;
                return;
            }
            fpsSyncRunning = true;
            var applied = new List<string>(cfg.FpsCapsApplied);
            Func<List<FpsCapChange>, string> elevate = automatic ? (Func<List<FpsCapChange>, string>)FpsCap.WithoutElevation : FpsCap.RunElevated;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                IFpsLimiter limiter = null;
                List<string> problems;
                var waiting = new List<FpsCapChange>(); // o que ficou esperando o administrador (só nas automáticas)
                try
                {
                    limiter = FpsCap.Detect();
                    problems = limiter == null ? new List<string>() : FpsCap.Apply(changes, limiter, applied, pending =>
                    {
                        if (automatic) waiting.AddRange(pending);
                        return elevate(pending);
                    });
                }
                catch (Exception ex)
                {
                    problems = new List<string> { ex.Message };
                }
                PostToUi(() => FinishFpsSync(changes, limiter, applied, problems, automatic, waiting));
            });
        }

        private void FinishFpsSync(List<FpsCapChange> changes, IFpsLimiter limiter, List<string> applied, List<string> problems, bool automatic,
                                   List<FpsCapChange> waiting)
        {
            fpsSyncRunning = false;
            // Automática sem administrador: a mudança continua pendente (fora de applied) e vai na próxima vez que a pessoa
            // salvar os Ajustes. Uma linha no log, sem aviso na tela (a taxa do monitor pode mudar muitas vezes).
            var adminLater = problems.FindAll(p => waiting.Exists(c => p.StartsWith(c.Exe + ":", StringComparison.OrdinalIgnoreCase)));
            List<string> shown = problems.FindAll(p => !adminLater.Contains(p));
            if (adminLater.Count > 0)
            {
                if (!fpsAdminNoticeLogged)
                {
                    fpsAdminNoticeLogged = true;
                    Log.Info(L.T("Limite de FPS esperando o administrador (grava ao salvar os Ajustes): ",
                                 "FPS limit waiting for the administrator (saved when you save Settings): ") + string.Join("; ", adminLater.ToArray()));
                }
            }
            if (limiter == null)
            {
                Log.Warn(L.T("Limite de FPS: esta placa de vídeo não tem limitador que o app consiga usar (só NVIDIA e Intel Arc)",
                             "FPS limit: this video card has no limiter the app can use (NVIDIA and Intel Arc only)"));
                if (!automatic && changes.Exists(c => c.Fps > 0))
                    ShowBalloon(L.T("Limite de FPS", "FPS limit"), L.T("Esta placa de vídeo não tem um limitador que o MouseModes consiga usar (só NVIDIA e Intel Arc).",
                                                                       "This video card has no limiter MouseModes can use (NVIDIA and Intel Arc only)."), ToolTipIcon.Warning);
            }
            else
            {
                cfg.FpsCapsApplied = applied;
                SaveConfig();
                var done = new List<string>();
                foreach (FpsCapChange c in changes)
                {
                    if (problems.Exists(p => p.StartsWith(c.Exe + ":", StringComparison.OrdinalIgnoreCase))) continue;
                    string line = c.Exe + ": " + (c.Fps > 0 ? c.Fps + " FPS" : L.T("sem limite", "no limit"));
                    done.Add(line);
                    Log.Info(L.T("Limite de FPS no driver ", "FPS limit in the driver ") + limiter.Name + ": " + line);
                }
                foreach (string p in shown) Log.Warn(L.T("Limite de FPS não gravado: ", "FPS limit not saved: ") + p);
                var text = new List<string>(done);
                text.AddRange(shown);
                if (done.Count > 0) text.Add(L.T("Vale a partir da próxima vez que o jogo abrir.", "It applies the next time the game opens."));
                if (text.Count > 0) // só o que espera o administrador: já está no log
                    ShowBalloon(shown.Count == 0 ? L.T("Limite de FPS gravado (", "FPS limit saved (") + limiter.Name + ")" : L.T("Limite de FPS", "FPS limit"),
                                string.Join("\n", text), shown.Count == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
            if (fpsSyncAgain)
            {
                fpsSyncAgain = false;
                SyncFpsCaps(fpsSyncAgainAutomatic);
            }
        }

        private void RefreshMonitors()
        {
            monitors = cfg.MonitorCheck ? Displays.Scan() : new List<MonitorStatus>();
            ShowReadiness();
        }

        // ---------------- Checagem antes de jogar ----------------

        private static readonly TimeSpan ReadinessMaxAge = TimeSpan.FromSeconds(60);
        private ReadinessFacts readiness;      // a última leitura (sem os monitores, que ficam em monitors); null = nenhuma ainda
        private DateTime readinessAt;          // quando ela foi pedida
        private bool readinessRunning;
        private Action readinessDone;          // quem espera o fim da leitura em andamento

        /// <summary>Os itens de agora: a última leitura com os monitores mais recentes.</summary>
        private List<ReadinessItem> ReadinessItems()
        {
            readiness.Monitors = monitors;
            return Readiness.Evaluate(readiness);
        }

        private void ShowReadiness()
        {
            if (readiness != null) mainForm.ShowReadiness(ReadinessItems(), monitors);
        }

        /// <summary>
        /// Lê tudo numa thread de fundo (os programas são observados por 2 s, e nunca com um jogo da lista aberto) e
        /// atualiza a tela inicial. done roda na thread da tela, depois.
        /// </summary>
        private void RefreshReadiness(Action done)
        {
            readinessDone += done;
            if (readinessRunning) return; // a leitura em andamento serve
            readinessRunning = true;
            readinessAt = DateTime.UtcNow;
            var games = new List<string>(cfg.Games);
            bool watchPrograms = currentGame == null;
            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                ReadinessFacts facts = Readiness.Read(games, watchPrograms);
                PostToUi(() =>
                {
                    readinessRunning = false;
                    readiness = facts;
                    ShowReadiness();
                    Action waiting = readinessDone;
                    readinessDone = null;
                    if (waiting != null) waiting();
                });
            });
        }

        private void OpenReadiness()
        {
            if (Open(readyForm)) { readyForm.Activate(); return; }
            if (readiness == null) return; // o botão só aparece depois da primeira leitura
            ShowReadinessForm(null);
        }

        /// <param name="old">A janela que pediu para verificar de novo: a nova abre no lugar dela.</param>
        private void ShowReadinessForm(ReadinessForm old)
        {
            var form = new ReadinessForm(ReadinessItems());
            if (old != null)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = old.Location;
            }
            // Fechou enquanto verificava: não abre outra.
            Action reopen = () => { if (Open(form)) ShowReadinessForm(form); };
            form.Recheck += () => RefreshReadiness(reopen);
            form.FixMonitors += () =>
            {
                FixMonitors();
                reopen();
            };
            readyForm = form;
            form.Show();
            form.Activate();
            if (old != null) old.Close();
        }

        private void FixMonitors()
        {
            var results = new List<string>();
            bool allOk = true, anyOk = false;
            foreach (MonitorStatus m in Displays.Scan())
            {
                if (!m.BelowMax) continue;
                string msg;
                bool ok = Displays.SetMaxRefresh(m, out msg);
                allOk &= ok;
                anyOk |= ok;
                string line = m.Label + ": " + (ok ? m.CurrentHz + " → " + m.MaxHz + " Hz" : L.T("não ajustado", "not changed")) + (msg != null ? " (" + msg + ")" : "");
                results.Add(line);
                if (ok) Log.Info(L.T("Monitor ajustado — ", "Monitor adjusted — ") + line); else Log.Warn("Monitor — " + line);
            }
            RefreshMonitors();
            if (results.Count > 0)
                ShowBalloon(allOk ? L.T("Monitor ajustado", "Monitor adjusted") : L.T("Ajuste do monitor", "Monitor adjustment"), string.Join("\n", results),
                    allOk ? ToolTipIcon.Info : ToolTipIcon.Warning);
            // Taxa nova: o limite AUTO acompanha (fora da partida).
            if (anyOk && currentGame == null && FpsCap.UsesAuto(cfg)) SyncFpsCaps(true);
        }

        // ---------------- Janelas ----------------

        private void OpenSettings()
        {
            if (settingsForm != null && !settingsForm.IsDisposed)
            {
                settingsForm.Activate();
                return;
            }
            // Com o assistente aberto, os Ajustes leriam o config de antes dele e o Salvar desfaria as escolhas: o
            // assistente vem para a frente (Pular ou Concluir libera os Ajustes).
            if (Open(setupForm))
            {
                setupForm.Activate();
                return;
            }

            // No Dia a dia, a página mostra o mouse de agora do Windows (não o guardado na última troca de modo).
            if (modes.Current == Mode.DiaADia) modes.SyncDailyFromWindows();
            settingsForm = new SettingsForm(cfg);
            settingsForm.Saving += () =>
            {
                // E de novo ao salvar: o que a pessoa mudou no Windows com a janela aberta não volta atrás.
                if (modes.Current == Mode.DiaADia) modes.SyncDailyFromWindows();
            };
            settingsForm.Saved += () => ApplySavedSettings(L.T("Configurações salvas", "Settings saved"));
            settingsForm.DiagnosticsRequested += OpenDiagnostics;
            // A janela dos Ajustes já fechou sem salvar (ela pergunta antes): o assistente abre com o config salvo.
            settingsForm.SetupRequested += OpenSetup;
            settingsForm.RestoreDefaultsRequested += () =>
            {
                autoActivated = false;
                modes.RestoreWindowsDefaults();
                SaveConfig();
                ShowBalloon(L.T("Padrões do Windows restaurados", "Windows defaults restored"),
                    L.T("Velocidade 10, aceleração ligada, rolagem 3, plano Equilibrado e USB padrão.", "Speed 10, acceleration on, scroll 3, Balanced plan and default USB."), ToolTipIcon.Info);
            };
            settingsForm.Show();
            settingsForm.Activate();
        }

        /// <summary>
        /// O config já tem as configurações novas (Ajustes salvos ou primeira configuração concluída): o app passa a
        /// usá-las agora.
        /// </summary>
        private void ApplySavedSettings(string reason)
        {
            bool autoTurnedOn = cfg.AutoSwitch && !autoItem.Checked; // o menu ainda mostra a de antes de salvar
            autoItem.Checked = cfg.AutoSwitch;
            mainForm.ShowAuto(cfg.AutoSwitch);
            // Registra de novo sempre: o atalho pode ter mudado (opção fixa ou livre) ou ter ficado livre agora.
            bool modeHotkeyOk = hotkey.Register(cfg.Hotkey, cfg.CustomHotkey);
            bool xrayHotkeyOk = RegisterXrayHotkey(); // sempre, mesmo se o de cima falhou
            if (!modeHotkeyOk) WarnHotkey(L.T("Atalho em uso", "Hotkey in use"));
            else if (!xrayHotkeyOk) WarnXrayHotkey(); // um aviso de cada vez
            mainForm.ShowHotkey(hotkey.ActiveCaps);
            // Só reavalia o jogo aberto se a troca automática acabou de ser ligada (como no menu). Senão o jogo que já
            // estava aberto não conta como "abriu agora": a escolha manual do Dia a dia continua valendo, e um jogo que
            // saiu da lista conta como fechado (o Performance que ele ligou sozinho sai).
            if (autoTurnedOn) gameWasRunning = false;
            modes.Apply(modes.Current, reason);
            RefreshMonitors();
            CheckGames();
            SyncFpsCaps();
        }

        /// <summary>Primeira configuração guiada: sozinha na instalação nova, ou pelo botão dos Ajustes.</summary>
        private void OpenSetup()
        {
            if (quitting) return;
            if (Open(setupForm))
            {
                setupForm.Activate();
                return;
            }
            setupForm = new SetupForm(cfg, SetupHost.ForWindows(OpenDpiMeasure));
            setupForm.Completed += () =>
            {
                // Como o Salvar dos Ajustes: no Dia a dia, o mouse de agora do Windows vai para o perfil antes de o modo
                // ser aplicado de novo (o que a pessoa mudou no Windows não volta atrás).
                if (modes.Current == Mode.DiaADia) modes.SyncDailyFromWindows();
                SaveConfig();
                ApplySavedSettings(L.T("Primeira configuração", "First setup"));
            };
            // Pulado ou fechado: só o SetupPending mudou. Saindo do app, não grava (abre de novo na próxima vez).
            setupForm.Dismissed += () => { if (!quitting) SaveConfig(); };
            setupForm.PlaceOver(mainForm);
            setupForm.Show();
            setupForm.Activate();
        }

        private void OpenPolling()
        {
            if (pollingForm != null && !pollingForm.IsDisposed) { pollingForm.Activate(); return; }
            pollingForm = new PollingRateForm();
            pollingForm.Show();
            pollingForm.Activate();
        }

        private void OpenClickTest()
        {
            if (clickForm != null && !clickForm.IsDisposed) { clickForm.Activate(); return; }
            clickForm = new ClickTestForm();
            clickForm.Show();
            clickForm.Activate();
        }

        /// <summary>Idioma: seguir o Windows, português ou inglês. Vale na próxima vez que o app abrir.</summary>
        private ToolStripMenuItem LanguageMenu()
        {
            var menu = new ToolStripMenuItem("Idioma / Language");
            string[][] options =
            {
                new[] { "", L.T("Automático (do Windows)", "Automatic (from Windows)") },
                new[] { L.Portuguese, "Português" },
                new[] { L.English, "English" }
            };
            foreach (string[] option in options)
            {
                string code = option[0];
                var item = new ToolStripMenuItem(option[1]) { Checked = (cfg.Language ?? "") == code };
                item.Click += (s, e) =>
                {
                    foreach (ToolStripMenuItem other in menu.DropDownItems) other.Checked = other == item;
                    SetLanguage(code);
                };
                menu.DropDownItems.Add(item);
            }
            return menu;
        }

        private void SetLanguage(string code)
        {
            string language = code.Length == 0 ? null : code;
            if (language == cfg.Language) return;
            cfg.Language = language;
            SaveConfig();
            Log.Info(L.T("Idioma escolhido: ", "Language chosen: ") + (language ?? L.T("automático", "automatic")));
            // O aviso já sai no idioma escolhido; as telas mudam quando o app abrir de novo.
            bool english = L.UseEnglish(language, System.Globalization.CultureInfo.CurrentUICulture);
            ShowBalloon("MouseModes", english
                ? "The new language applies the next time MouseModes opens (Quit, then open it again)."
                : "O idioma novo vale na próxima vez que o MouseModes abrir (Sair e abrir de novo).", ToolTipIcon.Info);
        }

        private void OpenAimTest()
        {
            if (aimForm != null && !aimForm.IsDisposed) { aimForm.Activate(); return; }
            var host = new AimTestHost
            {
                CurrentProfile = () => modes.CurrentProfile,
                CurrentDpi = () => cfg.AimTestDpi,
                SaveDpi = dpi =>
                {
                    if (cfg.AimTestDpi == dpi) return;
                    cfg.AimTestDpi = dpi;
                    SaveConfig();
                }
            };
            aimForm = new AimTestForm(host);
            aimForm.Show();
            aimForm.Activate();
        }

        private void OpenSensitivity()
        {
            if (sensForm != null && !sensForm.IsDisposed) { sensForm.Activate(); return; }
            sensForm = new SensitivityForm(cfg, SaveConfig, OpenDpiMeasure);
            sensForm.Show();
            sensForm.Activate();
        }

        private void OpenDpiMeasure()
        {
            if (dpiForm != null && !dpiForm.IsDisposed) { dpiForm.Activate(); return; }
            dpiForm = new DpiMeasureForm(cfg, SaveConfig);
            dpiForm.Show();
            dpiForm.Activate();
        }

        private void OpenDiagnostics()
        {
            if (diagForm != null && !diagForm.IsDisposed) { diagForm.Activate(); return; }
            diagForm = new DiagnosticsForm();
            diagForm.Show();
            diagForm.Activate();
        }

        // ---------------- Utilidades ----------------

        private void SaveConfig()
        {
            try { cfg.Save(); }
            catch (Exception ex)
            {
                Log.Error(L.T("Salvar configuração", "Save settings"), ex);
                ShowBalloon(L.T("Erro ao salvar", "Could not save"), ex.Message, ToolTipIcon.Error);
            }
        }

        /// <summary>O atalho escolhido não pôde ser registrado: diz qual ficou no lugar (ou que nenhum ficou).</summary>
        private void WarnHotkey(string title)
        {
            string wanted = HotkeyWindow.DescribePreference(cfg.Hotkey, cfg.CustomHotkey);
            if (hotkey.ActiveCaps == null)
                ShowBalloon(L.T("Atalho indisponível", "Hotkey unavailable"), wanted +
                    L.T(" e as outras opções já são usadas por outros programas. ", " and the other options are already used by other programs. ") +
                    L.T("Use a janela ou o ícone da bandeja.", "Use the window or the tray icon."), ToolTipIcon.Warning);
            else
                ShowBalloon(title, wanted + L.T(" já é usado por outro programa. Ativo: ", " is already used by another program. Active: ") + string.Join(" + ", hotkey.ActiveCaps) + ".",
                    ToolTipIcon.Warning);
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            ShowBalloon(title, text, icon, null);
        }

        /// <param name="url">Link aberto ao clicar no aviso (só a página de releases do app).</param>
        private void ShowBalloon(string title, string text, ToolTipIcon icon, string url)
        {
            if (string.IsNullOrEmpty(text)) text = " ";
            balloonUrl = url;
            balloonAction = null;
            tray.ShowBalloonTip(url != null ? 8000 : 2500, title, text, icon);
        }

        /// <param name="action">O que fazer ao clicar no aviso.</param>
        private void ShowBalloonWithAction(string title, string text, ToolTipIcon icon, Action action)
        {
            balloonUrl = null;
            balloonAction = action;
            tray.ShowBalloonTip(8000, title, string.IsNullOrEmpty(text) ? " " : text, icon);
        }

        private void OpenBalloonLink()
        {
            Action action = balloonAction;
            balloonAction = null;
            if (action != null) { action(); return; }
            string url = balloonUrl;
            balloonUrl = null;
            if (!UpdateChecker.IsReleaseLink(url)) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Error(L.T("Abrir ", "Open ") + url, ex); }
        }

        // ---------------- Versão nova ----------------

        /// <param name="manual">Pedido pelo menu: ignora a espera de um dia e avisa também quando não há nada novo.</param>
        private void CheckForUpdate(bool manual)
        {
            if (checkingUpdate || quitting) return;
            if (!manual)
            {
                if (!cfg.CheckForUpdates) return;
                if (currentGame != null) return; // nunca durante o jogo: tenta de novo na próxima hora
                if (cfg.LastUpdateCheck.HasValue && DateTime.UtcNow - cfg.LastUpdateCheck.Value < TimeSpan.FromDays(1)) return;
            }
            checkingUpdate = true;

            // O pedido pode levar alguns segundos: fora da thread da tela.
            var worker = new System.Threading.Thread(() =>
            {
                ReleaseInfo latest = UpdateChecker.FetchLatest();
                if (!PostToUi(() => UpdateChecked(latest, manual))) checkingUpdate = false;
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void UpdateChecked(ReleaseInfo latest, bool manual)
        {
            checkingUpdate = false;
            if (quitting) return;
            if (latest == null)
            {
                if (manual) ShowBalloon(L.T("Versão nova", "New version"),
                    L.T("Não foi possível consultar o GitHub agora. Tente mais tarde.", "Could not reach GitHub right now. Try again later."), ToolTipIcon.Warning);
                return;
            }

            cfg.LastUpdateCheck = DateTime.UtcNow;
            SaveConfig();
            bool newer = UpdateChecker.IsNewer(latest.Version, UpdateChecker.Current);
            Log.Info(L.T("Versão mais nova no GitHub: ", "Newest version on GitHub: ") + latest.Tag +
                (newer ? L.T(" (esta é ", " (this is ") + UpdateChecker.Current + ")" : L.T(" (já é esta)", " (already this one)")));

            if (!newer)
            {
                if (manual) ShowBalloon(L.T("Versão nova", "New version"),
                    L.T("Você já tem a mais recente (", "You already have the latest (") + UpdateChecker.Current + ").", ToolTipIcon.Info);
                return;
            }
            if (cfg.AutoUpdate && Updater.IsInstalledCopy(Application.ExecutablePath))
            {
                DownloadUpdate(latest, manual);
                return;
            }
            if (cfg.AutoUpdate)
                Log.Info(L.T("Esta cópia não é a instalada (", "This copy is not the installed one (") + Application.ExecutablePath +
                         L.T("): não se atualiza sozinha, só avisa", "): it does not update by itself, it only notifies"));
            if (!manual && latest.Tag == cfg.NotifiedVersion) return; // já avisou desta versão
            pendingRelease = latest;
            ShowPendingUpdate(manual);
        }

        // ---------------- Atualização sozinha ----------------

        /// <summary>Baixa e confere a versão nova fora da thread da tela; depois instala, se não houver jogo.</summary>
        private void DownloadUpdate(ReleaseInfo release, bool manual)
        {
            if (readyRelease != null && readyRelease.Tag == release.Tag)
            {
                InstallReadyUpdate(manual);
                return;
            }
            if (manual) ShowBalloon(L.T("Versão nova", "New version"), L.T("Baixando a ", "Downloading ") + release.Tag + "...", ToolTipIcon.Info);
            if (downloading) return;
            downloading = true;
            // O download novo apaga a pasta: a versão que estava esperando deixa de existir.
            readyRelease = null;
            readyInstaller = null;

            var worker = new System.Threading.Thread(() =>
            {
                string installer = Updater.Download(release);
                PostToUi(() => UpdateDownloaded(release, installer, manual));
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void UpdateDownloaded(ReleaseInfo release, string installer, bool manual)
        {
            downloading = false;
            if (quitting) return;
            if (installer == null)
            {
                // Não deu para baixar ou conferir (o motivo está no registro): fica o aviso de sempre, para baixar à mão.
                if (!manual && release.Tag == cfg.NotifiedVersion) return;
                pendingRelease = release;
                ShowPendingUpdate(manual);
                return;
            }
            readyRelease = release;
            readyInstaller = installer;
            InstallReadyUpdate(manual);
        }

        /// <summary>
        /// Instala a versão já baixada, nunca no meio do jogo: com o Performance ativo ou um jogo da lista aberto, espera
        /// (tenta de novo ao sair do Performance e de hora em hora).
        /// </summary>
        private void InstallReadyUpdate(bool manual)
        {
            if (readyInstaller == null || quitting || sessionEnded) return;
            if (modes.Current == Mode.Performance || currentGame != null)
            {
                // Avisa uma vez, e nunca no meio do jogo: quem deixa o Performance ligado por dias fica sabendo.
                if (manual || (currentGame == null && deferredNotice != readyRelease.Tag))
                {
                    deferredNotice = readyRelease.Tag;
                    ShowBalloon(L.T("Versão nova", "New version"),
                        readyRelease.Tag + L.T(" baixada. Instala sozinha quando você sair do Performance.",
                                               " downloaded. It installs by itself when you leave Performance."), ToolTipIcon.Info);
                }
                return;
            }
            string installer = readyInstaller;
            ReleaseInfo release = readyRelease;
            readyInstaller = null;
            readyRelease = null;
            cfg.NotifiedVersion = release.Tag;
            SaveConfig();
            Log.Info(L.T("Instalando sozinho a versão ", "Installing by itself version ") + release.Tag);
            ShowBalloon(L.T("Atualizando o MouseModes", "Updating MouseModes"),
                L.T("Instalando a ", "Installing ") + release.Tag + L.T(". O app fecha e abre de novo sozinho em alguns segundos.", ". The app closes and opens again by itself in a few seconds."),
                ToolTipIcon.Info);
            // O instalador fecha este app pelo --quit (que restaura tudo), instala e abre a versão nova.
            if (!Updater.Install(installer))
            {
                pendingRelease = release;
                ShowPendingUpdate(true);
            }
        }

        /// <summary>
        /// Avisa da versão nova guardada. A checagem automática espera o fim do Performance (não atrapalha o jogo);
        /// a pedida pelo menu avisa na hora.
        /// </summary>
        private void ShowPendingUpdate(bool now = false)
        {
            if (pendingRelease == null || (!now && modes.Current == Mode.Performance)) return;
            ReleaseInfo release = pendingRelease;
            pendingRelease = null;
            cfg.NotifiedVersion = release.Tag;
            SaveConfig();
            ShowBalloon("MouseModes " + release.Tag + L.T(" disponível", " available"),
                L.T("Você está na ", "You have ") + UpdateChecker.Current + L.T(". Clique aqui para abrir a página do download.", ". Click here to open the download page."),
                ToolTipIcon.Info, release.Url);
        }

        private void SetTrayIcon(Mode mode)
        {
            bool perf = mode == Mode.Performance;

            // Quadrado arredondado em gradiente com o ícone do modo (raio = Performance, monitor = Dia a dia).
            IntPtr newHandle;
            using (var bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    var box = new RectangleF(1, 1, 30, 30);
                    using (LinearGradientBrush lb = Theme.Gradient(box, Theme.AccentA(mode), Theme.AccentB(mode), 45f))
                        Theme.FillRounded(g, box, 8, lb);
                    var glyph = perf ? new RectangleF(7, 5, 18, 22) : new RectangleF(6, 6, 20, 20);
                    using (var white = new SolidBrush(Color.White))
                        Theme.DrawGlyph(g, perf ? GlyphKind.Bolt : GlyphKind.Monitor, glyph, white, 2.4f);
                }
                newHandle = bmp.GetHicon();
            }

            Icon newIcon = Icon.FromHandle(newHandle);
            Icon old = tray.Icon;
            tray.Icon = newIcon;
            mainForm.Icon = newIcon;
            if (old != null) old.Dispose();
            if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
            iconHandle = newHandle;
        }

        /// <summary>
        /// Windows desligando ou saindo da conta, de verdade (SessionEnded: um desligamento cancelado não chega aqui, e o
        /// jogo segue com tudo como estava). Desfaz o que não pode ficar para trás; com "Voltar ao Dia a dia ao sair",
        /// também o modo, como o Sair. Cada parte isolada: o processo pode ser encerrado logo depois.
        /// </summary>
        private void OnSessionEnded(object sender, Microsoft.Win32.SessionEndedEventArgs e)
        {
            if (quitting || sessionEnded) return;
            sessionEnded = true;
            Log.Info(L.T("Windows encerrando a sessão", "Windows is ending the session"));
            gameTimer.Stop();   // nada de voltar ao Performance com o jogo ainda fechando
            updateTimer.Stop();

            // Primeiro o que fica no Windows (plano, USB, modo de energia); o Raio-X, que só lê, fecha por último.
            if (cfg.RestoreDailyOnExit && modes.Current == Mode.Performance)
            {
                quiet = true;
                // O mouse volta na hora; plano e USB numa thread de fundo, com pouco tempo (o Windows não espera muito).
                // Sem gravar o Dia a dia: plano e USB ainda voltam numa thread de fundo, e o Windows pode encerrar o
                // processo na espera. O disco continua dizendo Performance (a próxima abertura aplica o Dia a dia de
                // novo, inofensivo se já voltou); só com o plano de volta grava Dia a dia.
                try { modes.Apply(Mode.DiaADia, L.T("Windows encerrando a sessão", "Windows is ending the session"), false); }
                catch (Exception ex) { Log.Error(L.T("Voltar ao Dia a dia", "Go back to Daily"), ex); }
                if (modes.WaitForPower(4000))
                {
                    cfg.LastMode = Mode.DiaADia;
                    SaveConfig();
                }
                try { powerMode.Restore(); }
                catch (Exception ex) { Log.Error(L.T("Devolver o modo de energia", "Restore the power mode"), ex); }
            }
            try { RestoreGameTimeTweaks(); }
            catch (Exception ex) { Log.Error(L.T("Desfazer os extras do jogo", "Undo the game extras"), ex); }
            SaveConfig();
            try { recorder.Abort(); } // fecha a leitura dos quadros, sem relatório (a próxima abertura fecha a que sobrar)
            catch (Exception ex) { Log.Error(L.T("Encerrar o Raio-X da partida", "Stop the match X-ray"), ex); }
        }

        /// <summary>
        /// Passa para a thread da tela o que veio de uma thread de fundo. Com o app fechando, ou a janela sem handle ou já
        /// descartada, não roda (false).
        /// </summary>
        private bool PostToUi(Action action)
        {
            if (quitting || !mainForm.IsHandleCreated || mainForm.IsDisposed) return false;
            try
            {
                mainForm.BeginInvoke(action);
                return true;
            }
            catch (InvalidOperationException) { return false; } // inclui ObjectDisposedException: a janela fechou no meio
        }

        private void RestoreGameTimeTweaks()
        {
            booster.RestoreAll();
            winKey.Disable();
            AccessibilityHotkeys.Restore();
            NotificationSilencer.Restore(cfg);
            calmer.RestoreAll();
            resolution.Restore();
        }

        private void Quit()
        {
            if (quitting) return;
            quitting = true;

            gameTimer.Stop();
            updateTimer.Stop();
            if (showWait != null) showWait.Unregister(null);
            if (quitWait != null) quitWait.Unregister(null);
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            Microsoft.Win32.SystemEvents.SessionEnded -= OnSessionEnded;
            recorder.Abort(); // partida em andamento: fecha a leitura dos quadros, sem relatório

            bool backToDaily = false;
            if (cfg.RestoreDailyOnExit && modes.Current == Mode.Performance)
            {
                quiet = true;
                // Como no fim de sessão: até o plano e o USB voltarem, o disco diz Performance (se o processo morrer
                // na espera, a próxima abertura desfaz).
                modes.Apply(Mode.DiaADia, L.T("Saindo", "Quitting"), false);
                backToDaily = true;
            }
            foreground.Dispose();
            // Se continuar no Performance, sem o app ninguém troca o mouse de volta: deixa o do Performance.
            modes.SetGameFocused(true);
            // O plano de energia roda numa thread de fundo, que morre com o processo. O instalador espera até 20 s.
            if (modes.WaitForPower(15000) && backToDaily)
            {
                cfg.LastMode = Mode.DiaADia;
                SaveConfig();
            }
            // Mesmo se o modo continuar Performance, os extras do jogo não podem ficar ativos sem o app.
            RestoreGameTimeTweaks();
            Log.Info(L.T("MouseModes encerrado", "MouseModes quit"));

            SaveConfig();
            hotkey.Dispose();
            xrayHotkey.Dispose();
            foreach (Form f in new Form[] { setupForm, settingsForm, pollingForm, clickForm, aimForm, sensForm, dpiForm, reportForm, diagForm, readyForm })
            {
                if (f != null && !f.IsDisposed) f.Close();
            }

            mainForm.AllowClose();
            mainForm.Close();

            tray.Visible = false;
            tray.Dispose();
            if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
            iconHandle = IntPtr.Zero;

            ExitThread();
        }
    }
}
