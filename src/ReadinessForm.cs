using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>
    /// "Antes de jogar": cada item da checagem com o estado e o que fazer. Só mostra; as únicas ações são abrir a tela do
    /// Windows e pôr o monitor na taxa máxima. Verificar de novo pede uma leitura nova a quem abriu (Recheck).
    /// </summary>
    public class ReadinessForm : GamerWindow
    {
        /// <summary>Ler tudo de novo. Quem abriu troca esta janela por outra com o resultado.</summary>
        public event Action Recheck;
        /// <summary>Pôr os monitores na taxa máxima.</summary>
        public event Action FixMonitors;

        private readonly NeonButton again;

        public ReadinessForm(IList<ReadinessItem> items) : base(L.T("Antes de jogar", "Before you play"), false)
        {
            CloseOnEscape = true;
            const int width = 520;

            var group = new SettingsGroup(width) { Location = new Point(20, 60) };
            foreach (ReadinessItem item in items) group.AddRow(Row(item, width));
            Controls.Add(group);

            Label note = MeasuredNote(L.T("Verde está em ordem, âmbar pode atrapalhar agora e cinza é só uma dica. O MouseModes só lê o Windows aqui: nada é enviado.",
                                          "Green is fine, amber can get in the way now and gray is just a tip. MouseModes only reads Windows here: nothing is sent."),
                                      20, group.Bottom + 10, width, Theme.TextSecondary, 8.5f);
            Controls.Add(note);

            int y = note.Bottom + 14;
            string againText = L.T("Verificar de novo", "Check again");
            string busyText = L.T("Verificando…", "Checking…");
            var close = new NeonButton { Text = L.T("Fechar", "Close"), Style = ButtonStyle.Primary, Location = new Point(20 + width - 120, y), Size = new Size(120, 36), AccentA = Theme.PerfA, AccentB = Theme.PerfB };
            again = new NeonButton { Text = againText, Location = new Point(20, y), Size = new Size(ButtonWidth(150, againText, busyText), 36), AccentA = Theme.PerfA, AccentB = Theme.PerfB };
            close.Click += (s, e) => Close();
            again.Click += (s, e) =>
            {
                again.Enabled = false; // volta na janela nova, com o resultado
                again.Text = busyText;
                again.Invalidate();
                if (Recheck != null) Recheck();
            };
            Controls.Add(again);
            Controls.Add(close);
            ClientSize = new Size(width + 40, y + 36 + 20);
            FinishLayout();
        }

        private Control Row(ReadinessItem item, int width)
        {
            if (item.Kind == ReadinessKind.Monitor && item.Ok == false)
                return DiagnosticsForm.CheckRow(item, width, L.T("Ajustar", "Fix"), () => { if (FixMonitors != null) FixMonitors(); });
            if (item.SettingsUri != null)
                return DiagnosticsForm.CheckRow(item, width, L.T("Abrir", "Open"), () =>
                {
                    string error = WindowsChecks.OpenSettings(item);
                    if (error != null) ConfirmDialog.Inform(this, L.T("Não foi possível abrir", "Could not open"), error);
                });
            return DiagnosticsForm.CheckRow(item, width, null, null);
        }
    }
}
