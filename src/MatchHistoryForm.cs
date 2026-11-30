using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>Partidas anteriores: o histórico do Raio-X, da mais nova para a mais antiga; abrir uma mostra o relatório dela.</summary>
    public class MatchHistoryForm : GamerWindow
    {
        private readonly AppConfig cfg;
        private readonly Action changed;
        private readonly Action cleared;
        private readonly ListBox list;
        private readonly Label status;
        private readonly NeonButton open;
        private readonly NeonButton clear;
        private readonly NeonButton export;
        private readonly NeonButton filter;
        private readonly EmptyHint empty;
        private readonly FieldHost listHost;
        private readonly TrendChart trend;
        private readonly ChartLegend trendLegend;
        private readonly int statusWidth;
        /// <summary>Todas as partidas guardadas, da mais nova para a mais antiga.</summary>
        private List<MatchRecord> all = new List<MatchRecord>();
        /// <summary>As que a lista mostra: todas, ou só as do jogo escolhido no filtro.</summary>
        private List<MatchRecord> records = new List<MatchRecord>();
        /// <summary>O jogo do filtro; null = todos.</summary>
        private string gameFilter;
        private ContextMenuStrip filterMenu;
        private MatchReportForm reportForm;

        /// <summary>A pergunta antes de apagar (null = a caixa de confirmação de verdade). Os testes trocam.</summary>
        internal Func<string, bool> ConfirmClear;

        /// <summary>Onde gravar a planilha, a partir do nome sugerido (null = a janela de salvar de verdade). Os testes trocam.</summary>
        internal Func<string, string> PickExportPath;

        /// <param name="changed">Chamado quando a pessoa muda algo num relatório (para gravar o config).</param>
        /// <param name="cleared">Chamado depois de apagar o histórico.</param>
        public MatchHistoryForm(AppConfig cfg, Action changed, Action cleared) : base(L.T("Partidas anteriores", "Previous matches"), false)
        {
            this.cfg = cfg;
            this.changed = changed;
            this.cleared = cleared;
            CloseOnEscape = true;
            TitleBar.AccentA = Theme.PerfA;
            TitleBar.AccentB = Theme.PerfB;
            const int width = 480, itemHeight = 34, visibleItems = 9;

            Label intro = MeasuredNote(L.T("O Raio-X das últimas " + MatchHistory.MaxRecords + " partidas, guardado só neste PC. Abra uma para ver o " +
                                           "relatório e a comparação com a anterior do mesmo jogo, ou escolha duas (Ctrl + clique) para " +
                                           "comparar uma com a outra.",
                                           "The X-ray of the last " + MatchHistory.MaxRecords + " matches, kept only on this PC. Open one to see the " +
                                           "report and the comparison with the previous match of the same game, or pick two (Ctrl + click) " +
                                           "to compare them with each other."),
                                       20, 56, width, Theme.TextSecondary, 9f);
            Controls.Add(intro);

            // Filtro por jogo: um botão que abre o menu escuro do app com "Todos os jogos" e cada jogo, com quantas
            // partidas tem (não há lista suspensa no tema). Desligado com um jogo só.
            filter = new NeonButton
            {
                Text = FilterText(null),
                Location = new Point(20, intro.Bottom + 12),
                Size = new Size(FilterWidth, 32),
                AccentA = Theme.PerfA,
                AccentB = Theme.PerfB,
                AccessibleName = L.T("Filtrar por jogo", "Filter by game"),
                AccessibleRole = AccessibleRole.ButtonDropDown
            };
            filter.Click += (s, e) => ShowFilterMenu();
            Controls.Add(filter);

            // Mesma lista das Configurações: itens de 34 px, só itens inteiros, seleção em tinta com a barra de 3 px.
            list = new ListBox
            {
                BorderStyle = BorderStyle.None,
                IntegralHeight = true,
                DrawMode = DrawMode.OwnerDrawFixed,
                // Duas partidas (Ctrl + clique, Shift + setas) viram uma comparação; o Abrir vira Comparar.
                SelectionMode = SelectionMode.MultiExtended,
                ItemHeight = itemHeight,
                Font = Theme.Ui(10f)
            };
            // A altura do item não acompanha a escala da janela sozinha.
            list.HandleCreated += (s, e) => list.ItemHeight = Math.Max(itemHeight, (int)Math.Round(itemHeight * list.DeviceDpi / 96f));
            list.DrawItem += DrawItem;
            list.DoubleClick += (s, e) => OpenSelected();
            list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenSelected(); } };
            list.SelectedIndexChanged += (s, e) => { list.Invalidate(); UpdateOpenButton(); };
            listHost = new FieldHost(list) { Location = new Point(20, filter.Bottom + 8), Size = new Size(width, itemHeight * visibleItems + 20), Accent = Theme.PerfB };

            // Tendência do jogo filtrado: aparece no alto do espaço da lista (que encolhe) só com um jogo escolhido e pelo
            // menos duas partidas dele com FPS medido. A janela não muda de tamanho.
            trend = new TrendChart { Location = new Point(20, filter.Bottom + 8), Size = new Size(width, TrendChart.PreferredHeight), Visible = false };
            var trendItems = new List<LegendItem> { new LegendItem(L.T("FPS médio e 1% low, partida a partida", "Average FPS and 1% low, match by match"), Theme.PaletteFor(Theme.PerfA).Fill) };
            trendLegend = new ChartLegend { Location = new Point(20, trend.Bottom + 4), Size = new Size(width, ChartLegend.HeightFor(trendItems, width)), BackColor = Theme.Bg, Visible = false };
            trendLegend.SetItems(trendItems);
            Controls.Add(trend);
            Controls.Add(trendLegend);
            // Sem partidas: o estado vazio cobre a lista (o texto de baixo explica).
            empty = new EmptyHint
            {
                Glyph = GlyphKind.Clock,
                Text = L.T("Nenhuma partida guardada ainda", "No match saved yet"),
                BackColor = Theme.Surface2,
                Bounds = new Rectangle(2, 2, width - 4, listHost.Height - 4),
                Visible = false
            };
            listHost.Controls.Add(empty);
            empty.BringToFront();
            Controls.Add(listHost);

            // Começa com uma linha; SetStatus cresce para o texto que entrar (até 3 linhas: vazio e histórico desligado).
            statusWidth = width;
            status = MeasuredNote("", 20, listHost.Bottom + 8, width, Theme.TextSecondary, 8.5f);
            Controls.Add(status);

            // Abrir é a ação da tela (primária, à direita), com Exportar planilha (secundária) ao lado; apagar tudo é
            // destrutivo e fica à esquerda, em vermelho.
            int buttonsY = status.Bottom + 12;
            string clearText = L.T("Apagar o histórico", "Delete the history");
            string exportText = L.T("Exportar planilha", "Export spreadsheet");
            open = new NeonButton { Text = L.T("Abrir", "Open"), Style = ButtonStyle.Primary, Location = new Point(20 + width - 128, buttonsY), Size = new Size(128, 36), AccentA = Theme.PerfA, AccentB = Theme.PerfB, Enabled = false };
            open.Click += (s, e) => OpenSelected();
            int exportWidth = ButtonWidth(140, exportText);
            export = new NeonButton
            {
                Text = exportText,
                Location = new Point(open.Left - 12 - exportWidth, buttonsY),
                Size = new Size(exportWidth, 36),
                AccentA = Theme.PerfA,
                AccentB = Theme.PerfB,
                AccessibleDescription = L.T("Salva as partidas da lista (todas, ou só as do jogo filtrado) numa planilha (CSV) para abrir no Excel ou no Google Planilhas.",
                                            "Saves the matches in the list (all, or only the filtered game's) to a spreadsheet (CSV) to open in Excel or Google Sheets.")
            };
            export.Click += (s, e) => ExportAll();
            clear = new NeonButton { Text = clearText, Style = ButtonStyle.Danger, Location = new Point(20, buttonsY), Size = new Size(ButtonWidth(150, clearText), 36) };
            clear.Click += (s, e) => ClearAll();
            Controls.Add(open);
            Controls.Add(export);
            Controls.Add(clear);
            ClientSize = new Size(width + 40, buttonsY + 36 + 20);

            Fill(MatchHistory.Load()); // ajusta a linha de status (e os botões e a janela) ao texto de agora
            FinishLayout();
        }

        /// <summary>
        /// Mostra as partidas (todas, da mais nova para a mais antiga) com o filtro de jogo atual e a linha de baixo
        /// (quantas, e se o histórico está desligado). Um filtro de jogo que não tem mais partidas volta para todos.
        /// </summary>
        internal void Fill(List<MatchRecord> newestFirst)
        {
            // As partidas selecionadas continuam selecionadas (uma partida nova chegando com a janela aberta não troca a
            // seleção por baixo do Abrir, nem desfaz as duas escolhidas para comparar). O histórico é relido do disco: a
            // mesma partida é o mesmo arquivo.
            List<MatchRecord> selected = SelectedRecords();
            all = newestFirst ?? new List<MatchRecord>();
            if (gameFilter != null && !all.Exists(r => SameGame(r.Game, gameFilter))) gameFilter = null;
            records = Filter(all, gameFilter);
            List<GameCount> games = Games(all);
            filter.Text = FilterText(gameFilter);
            filter.Enabled = games.Count > 1 || gameFilter != null;
            filter.Invalidate();
            list.BeginUpdate();
            list.Items.Clear();
            foreach (MatchRecord r in records) list.Items.Add(r);
            list.EndUpdate();
            if (records.Count > 0)
            {
                bool kept = false;
                foreach (MatchRecord r in selected)
                {
                    int i = IndexOf(records, r);
                    if (i < 0) continue;
                    list.SetSelected(i, true);
                    kept = true;
                }
                if (!kept) list.SelectedIndex = 0;
            }
            UpdateOpenButton(); // esvaziar a lista nem sempre avisa a troca de seleção
            clear.Enabled = all.Count > 0;
            clear.Invalidate();
            export.Enabled = records.Count > 0;
            export.Invalidate();
            empty.Visible = records.Count == 0;
            list.Visible = records.Count > 0;
            ShowTrend();

            string text = all.Count == 0
                ? L.T("Nenhuma partida guardada ainda: o Raio-X entra aqui ao fim de cada partida de pelo menos 2 minutos no Performance.",
                      "No match saved yet: the X-ray comes here at the end of each match of at least 2 minutes in Performance.")
                : gameFilter != null
                    ? L.T(records.Count + " de " + all.Count + " partidas guardadas (só " + gameFilter + ").",
                          records.Count + " of " + all.Count + " matches saved (only " + gameFilter + ").")
                : all.Count == 1 ? L.T("1 partida guardada.", "1 match saved.")
                                 : L.T(all.Count + " partidas guardadas.", all.Count + " matches saved.");
            if (!cfg.KeepMatchHistory)
                text += L.T(" O histórico está desligado: partidas novas não entram (Ajustes → Privacidade).",
                            " The history is off: new matches are not added (Settings → Privacy).");
            SetStatus(text);
        }

        /// <summary>
        /// Troca o texto de baixo com a linha da altura dele: os botões vêm logo abaixo e a janela acompanha. Com a janela
        /// aberta a linha só cresce (nunca encolhe): o status muda quando chega uma partida, quando o histórico é apagado ou
        /// ligado/desligado, e a janela não fica sobe-e-desce a cada troca. A medida é a 96 dpi, na escala atual da linha.
        /// </summary>
        private void SetStatus(string text)
        {
            status.Text = text;
            float k = status.Width / (float)statusWidth;
            int needed = (int)Math.Ceiling(Theme.TextHeight(text, status.Font, statusWidth) * k);
            int delta = needed - status.Height;
            if (delta <= 0) return;

            // Com a rolagem de tela pequena, os controles estão no painel de conteúdo: ele cresce, e a rolagem junto.
            Control host = status.Parent;
            SuspendLayout();
            status.Height = needed;
            open.Top += delta;
            export.Top += delta;
            clear.Top += delta;
            if (host == null || host == this) Height += delta; // Height: no construtor o ClientSize ainda pode vir com a borda padrão
            else host.Height += delta;
            ResumeLayout(false);
            if (IsHandleCreated && Visible && WindowState == FormWindowState.Normal) KeepOnScreen();
        }

        /// <summary>Janela que cresceu para baixo da área útil: sobe o que der e, se nem assim couber, passa a rolar.</summary>
        private void KeepOnScreen()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
            FitToWorkingArea(area);
        }

        // ---------------------------------------------------------------- tendência

        // O Visible de um controle diz false enquanto a janela não aparece: o estado da tendência fica guardado aqui.
        private bool trendShown;

        /// <summary>O gráfico de tendência está posto no lugar da lista (os testes conferem).</summary>
        internal bool TrendVisible
        {
            get { return trendShown; }
        }

        internal TrendChart Trend
        {
            get { return trend; }
        }

        /// <summary>
        /// Mostra a tendência do jogo filtrado (com duas partidas medidas ou mais) no alto do espaço da lista, que encolhe
        /// para baixo dela; sem filtro, a lista volta a ocupar tudo. Contas com as medidas de agora (a janela já pode estar
        /// na escala do monitor).
        /// </summary>
        private void ShowTrend()
        {
            List<MatchRecord> points = gameFilter != null ? MatchTrend.ForGame(all, gameFilter) : new List<MatchRecord>();
            bool show = points.Count >= 2;
            if (show) trend.SetData(points);
            if (show == trendShown) return;
            trendShown = show;
            float k = status.Width / (float)statusWidth;
            int bottom = listHost.Bottom;
            int top = show ? trendLegend.Bottom + (int)Math.Round(8 * k) : trend.Top;
            SuspendLayout();
            trend.Visible = show;
            trendLegend.Visible = show;
            listHost.SetBounds(listHost.Left, top, listHost.Width, bottom - top);
            empty.Height = Math.Max(1, listHost.Height - (int)Math.Round(4 * k));
            ResumeLayout(true);
        }

        // ---------------------------------------------------------------- filtro por jogo

        /// <summary>Largura do botão do filtro (px a 96 dpi).</summary>
        internal const int FilterWidth = 240;
        /// <summary>Nome de jogo mais longo que isso encurta no botão (com reticências), para a seta continuar à vista.</summary>
        internal const int FilterMaxChars = 24;

        /// <summary>Um jogo do histórico e quantas partidas ele tem.</summary>
        internal struct GameCount
        {
            public string Game;
            public int Count;
        }

        /// <summary>Os jogos do histórico, do jogado mais recentemente para o mais antigo, sem repetir (maiúsculas não contam).</summary>
        internal static List<GameCount> Games(List<MatchRecord> newestFirst)
        {
            var games = new List<GameCount>();
            if (newestFirst == null) return games;
            foreach (MatchRecord r in newestFirst)
            {
                if (string.IsNullOrEmpty(r.Game)) continue;
                int i = games.FindIndex(g => SameGame(g.Game, r.Game));
                if (i < 0) games.Add(new GameCount { Game = r.Game, Count = 1 });
                else games[i] = new GameCount { Game = games[i].Game, Count = games[i].Count + 1 };
            }
            return games;
        }

        /// <summary>As partidas de um jogo (null = todas), na mesma ordem.</summary>
        internal static List<MatchRecord> Filter(List<MatchRecord> newestFirst, string game)
        {
            if (newestFirst == null) return new List<MatchRecord>();
            return game == null ? new List<MatchRecord>(newestFirst) : newestFirst.FindAll(r => SameGame(r.Game, game));
        }

        /// <summary>Onde está a partida na lista (-1 se não está): pelo arquivo; sem arquivo, pelo fim e pelo jogo.</summary>
        internal static int IndexOf(List<MatchRecord> list, MatchRecord record)
        {
            if (record == null) return -1;
            int same = list.IndexOf(record);
            if (same >= 0) return same;
            return list.FindIndex(r => record.FilePath != null
                ? string.Equals(r.FilePath, record.FilePath, StringComparison.OrdinalIgnoreCase)
                : r.FilePath == null && r.Ended == record.Ended && SameGame(r.Game, record.Game));
        }

        private static bool SameGame(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>"Todos os jogos ▾" ou "cs2 ▾"; nome longo encurta ("VALORANT-Win64-Shippin… ▾").</summary>
        internal static string FilterText(string game)
        {
            string name = game ?? L.T("Todos os jogos", "All games");
            if (name.Length > FilterMaxChars) name = name.Substring(0, FilterMaxChars - 1) + "…";
            return name + "  ▾";
        }

        /// <summary>O jogo do filtro agora (null = todos).</summary>
        internal string GameFilter
        {
            get { return gameFilter; }
        }

        /// <summary>Troca o filtro (null = todos) e mostra a lista de novo, sem reler o histórico.</summary>
        internal void SetGameFilter(string game)
        {
            gameFilter = game;
            Fill(all);
        }

        /// <summary>O menu do filtro: "Todos os jogos (12)" e cada jogo com quantas partidas, o atual marcado.</summary>
        internal ContextMenuStrip BuildFilterMenu()
        {
            var menu = new ContextMenuStrip();
            var allItem = new ToolStripMenuItem(L.T("Todos os jogos", "All games") + " (" + all.Count + ")") { Checked = gameFilter == null };
            allItem.Click += (s, e) => SetGameFilter(null);
            menu.Items.Add(allItem);
            menu.Items.Add(new ToolStripSeparator());
            foreach (GameCount g in Games(all))
            {
                string game = g.Game;
                var item = new ToolStripMenuItem(game + " (" + g.Count + ")") { Checked = gameFilter != null && SameGame(game, gameFilter) };
                item.Click += (s, e) => SetGameFilter(game);
                menu.Items.Add(item);
            }
            DarkMenu.Apply(menu);
            return menu;
        }

        private void ShowFilterMenu()
        {
            if (filterMenu != null) filterMenu.Dispose();
            filterMenu = BuildFilterMenu();
            filterMenu.Show(filter, new Point(0, filter.Height));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && filterMenu != null) filterMenu.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>
        /// "16/11 21:40 · cs2 · 47 min" e, com anotação, ela no fim entre aspas (cortada com reticências se não couber);
        /// na etiqueta, o FPS médio (ou nada, sem quadros).
        /// </summary>
        internal static string ItemText(MatchRecord r)
        {
            string text = r.When() + "  ·  " + r.Game + "  ·  " + MatchReport.FormatDuration(TimeSpan.FromSeconds(r.DurationSeconds));
            return string.IsNullOrEmpty(r.Note) ? text : text + "  ·  “" + r.Note + "”";
        }

        internal static string ItemTag(MatchRecord r)
        {
            return r.Frames != null ? Math.Round(r.Frames.AverageFps).ToString(CultureInfo.InvariantCulture) + " FPS" : null;
        }

        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= records.Count) return;
            MatchRecord r = records[e.Index];
            ListPainter.Draw(e, ItemText(r), (e.State & DrawItemState.Selected) != 0, ItemTag(r), Theme.PerfA, Theme.PerfB);
        }

        /// <summary>As partidas selecionadas, na ordem da lista.</summary>
        internal List<MatchRecord> SelectedRecords()
        {
            var selected = new List<MatchRecord>();
            foreach (int i in list.SelectedIndices)
                if (i >= 0 && i < records.Count) selected.Add(records[i]);
            return selected;
        }

        /// <summary>Uma partida: Abrir. Duas: Comparar. Nenhuma ou três ou mais: o botão desliga.</summary>
        private void UpdateOpenButton()
        {
            int count = list.SelectedIndices.Count;
            string text = count == 2 ? L.T("Comparar", "Compare") : L.T("Abrir", "Open");
            open.Enabled = count == 1 || count == 2;
            if (open.Text != text)
            {
                open.Text = text;
                open.AccessibleName = text;
            }
            open.Invalidate();
        }

        /// <summary>
        /// O que abrir com estas partidas selecionadas: uma, ela e a anterior do mesmo jogo; duas, a mais nova e a outra
        /// (de qualquer data e de qualquer jogo). false com nenhuma ou com três ou mais.
        /// </summary>
        internal static bool Pair(List<MatchRecord> selected, List<MatchRecord> all, out MatchRecord shown, out MatchRecord compared)
        {
            shown = compared = null;
            if (selected == null || selected.Count < 1 || selected.Count > 2) return false;
            if (selected.Count == 1)
            {
                shown = selected[0];
                compared = MatchHistory.Previous(all, shown);
                return true;
            }
            bool firstIsNewer = selected[0].Ended >= selected[1].Ended;
            shown = firstIsNewer ? selected[0] : selected[1];
            compared = firstIsNewer ? selected[1] : selected[0];
            return true;
        }

        private void OpenSelected()
        {
            MatchRecord record, other;
            if (!Pair(SelectedRecords(), all, out record, out other)) return;
            if (reportForm != null && !reportForm.IsDisposed) reportForm.Close();
            reportForm = new MatchReportForm(record.ToReport(), cfg, changed, record, other);
            reportForm.NoteSaved += () => list.Invalidate(); // a anotação nova aparece na linha da partida
            reportForm.Show(this);
            reportForm.Activate();
        }

        /// <summary>
        /// Grava as partidas numa planilha (CSV) onde a pessoa escolher e diz na linha de baixo como foi. Lê só o que a
        /// lista já tem; não muda o histórico.
        /// </summary>
        private void ExportAll()
        {
            if (records.Count == 0) return;
            string name = MatchCsv.DefaultFileName(DateTime.Now, gameFilter);
            string path = PickExportPath != null ? PickExportPath(name) : AskExportPath(name);
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                MatchCsv.Save(path, records, CultureInfo.CurrentCulture);
                Log.Info(L.T("Partidas exportadas para ", "Matches exported to ") + path + " (" + records.Count + ")");
                string file = Path.GetFileName(path);
                SetStatus(records.Count == 1 ? L.T("1 partida exportada para " + file + ".", "1 match exported to " + file + ".")
                                             : L.T(records.Count + " partidas exportadas para " + file + ".", records.Count + " matches exported to " + file + "."));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                                       ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                Log.Warn(L.T("Exportar partidas: não deu para gravar (", "Export matches: could not save (") + ex.Message + ")");
                SetStatus(L.T("Não deu para salvar a planilha: ", "Could not save the spreadsheet: ") + ex.Message);
            }
        }

        private string AskExportPath(string name)
        {
            using (var dialog = new SaveFileDialog
            {
                Title = L.T("Exportar partidas", "Export matches"),
                FileName = name,
                Filter = L.T("Planilha CSV (*.csv)|*.csv", "CSV spreadsheet (*.csv)|*.csv"),
                DefaultExt = "csv"
            })
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
        }

        private void ClearAll()
        {
            if (all.Count == 0) return;
            string question = gameFilter != null
                ? L.T("Apagar as " + all.Count + " partidas do histórico, de todos os jogos (não só " + gameFilter + ")? Não dá para desfazer.",
                      "Delete the " + all.Count + " matches in the history, of every game (not only " + gameFilter + ")? This cannot be undone.")
                : L.T("Apagar as " + all.Count + " partidas do histórico? Não dá para desfazer.",
                      "Delete the " + all.Count + " matches in the history? This cannot be undone.");
            bool yes = ConfirmClear != null
                ? ConfirmClear(question)
                : ConfirmDialog.Ask(this, L.T("Apagar o histórico", "Delete the history"), question, L.T("Apagar", "Delete"));
            if (!yes) return;
            int deleted = MatchHistory.Clear();
            Log.Info(L.T("Histórico das partidas apagado (", "Match history deleted (") + deleted + ")");
            if (reportForm != null && !reportForm.IsDisposed) reportForm.Close();
            Fill(MatchHistory.Load()); // o que não deu para apagar (arquivo em uso) continua aparecendo
            if (all.Count > 0)
                SetStatus(L.T(all.Count + " partida(s) não puderam ser apagadas agora; tente de novo.",
                              all.Count + " match(es) could not be deleted now; try again."));
            if (cleared != null) cleared();
        }
    }
}
