using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>
    /// A tendência de um jogo em Partidas anteriores: o FPS médio de cada partida (linha, com um ponto por partida) e a
    /// faixa até o 1% low, da mais antiga para a mais nova, com as partidas igualmente espaçadas. Passar o mouse mostra a
    /// data e os números da partida. Mesmo visual do gráfico da partida (TimelineChart).
    /// </summary>
    public class TrendChart : GControl
    {
        /// <summary>Altura (px a 96 dpi).</summary>
        public const int PreferredHeight = 110;

        private List<MatchRecord> matches = new List<MatchRecord>();
        private double fpsTop, fpsStep;
        private int hover = -1;
        private float plotX, plotW;

        public TrendChart()
        {
            BackColor = Theme.Surface2;
            TabStop = false;
            AccessibleRole = AccessibleRole.Chart;
            AccessibleName = L.T("FPS partida a partida", "FPS match by match");
        }

        /// <summary>As partidas, da mais antiga para a mais nova (MatchTrend.ForGame).</summary>
        public void SetData(List<MatchRecord> oldestFirst)
        {
            matches = oldestFirst ?? new List<MatchRecord>();
            hover = -1;
            double max = 0;
            foreach (MatchRecord r in matches) max = Math.Max(max, r.Frames.AverageFps);
            fpsTop = TimelineChart.NiceTop(max, TimelineChart.FpsSteps, 30, out fpsStep);
            AccessibleDescription = Describe(matches);
            Invalidate();
        }

        internal int Count
        {
            get { return matches.Count; }
        }

        internal int HoverIndex
        {
            get { return hover; }
        }

        // ---------------------------------------------------------------- contas (sem desenho, testáveis)

        /// <summary>A partida sob o x do mouse (px), na área do gráfico [x, x + width]; -1 fora dela.</summary>
        internal static int IndexAt(int count, float x, float width, float mouseX)
        {
            if (count <= 0 || width <= 0 || mouseX < x || mouseX > x + width) return -1;
            return Math.Max(0, Math.Min(count - 1, (int)((mouseX - x) / width * count)));
        }

        /// <summary>O 1% low da partida, sem passar do FPS médio (0 ou sem valor = o próprio médio: sem faixa).</summary>
        internal static double Low(MatchRecord r)
        {
            double low = r.Frames.Low1Fps;
            return low > 0 && !double.IsNaN(low) ? Math.Min(low, r.Frames.AverageFps) : r.Frames.AverageFps;
        }

        /// <summary>"16/11 21:40 · 143 FPS · 1% low 92"</summary>
        internal static string HoverText(MatchRecord r)
        {
            return r.When() + " · " + TimelineChart.Whole(r.Frames.AverageFps) + TimelineChart.FpsUnit + " · 1% low " + TimelineChart.Whole(Low(r));
        }

        /// <summary>O gráfico em texto, para leitor de tela: quantas partidas, de quando a quando, a faixa do FPS e a mais nova.</summary>
        internal static string Describe(List<MatchRecord> m)
        {
            if (m == null || m.Count == 0) return "";
            double low = double.MaxValue, high = 0;
            foreach (MatchRecord r in m)
            {
                low = Math.Min(low, r.Frames.AverageFps);
                high = Math.Max(high, r.Frames.AverageFps);
            }
            MatchRecord last = m[m.Count - 1];
            return L.T(m.Count + " partidas, de " + m[0].When() + " a " + last.When() + ". FPS médio entre " + TimelineChart.Whole(low) +
                       " e " + TimelineChart.Whole(high) + "; a mais recente teve " + TimelineChart.Whole(last.Frames.AverageFps) + ".",
                       m.Count + " matches, from " + m[0].When() + " to " + last.When() + ". Average FPS between " + TimelineChart.Whole(low) +
                       " and " + TimelineChart.Whole(high) + "; the latest had " + TimelineChart.Whole(last.Frames.AverageFps) + ".");
        }

        /// <summary>"16/11" (ou "11/16" em inglês): a data curta do eixo.</summary>
        internal static string ShortDate(MatchRecord r)
        {
            string when = r.When();
            int space = when.IndexOf(' ');
            return space > 0 ? when.Substring(0, space) : when;
        }

        // ---------------------------------------------------------------- desenho

        private float X(int i)
        {
            return plotX + (i + 0.5f) / matches.Count * plotW;
        }

        private float Y(RectangleF band, double value)
        {
            return band.Bottom - (float)(Math.Max(0, Math.Min(fpsTop, value)) / fpsTop) * band.Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Begin(e);
            float k = g.DpiX / 96f;
            Draw(g, new RectangleF(8 * k, 0, Width - 16 * k, Height), k);
        }

        internal void Draw(Graphics g, RectangleF bounds, float k)
        {
            if (matches.Count == 0) return;
            Font valueFont = Theme.Num(Theme.TypeScale.Caption);
            Font axisFont = Theme.Ui(Theme.TypeScale.Caption);
            List<string> labels = TimelineChart.GridLabels(fpsTop, fpsStep, TimelineChart.FpsUnit, true);
            float gutter = TimelineChart.GutterFor(g, valueFont, k, labels);
            RectangleF fpsBand, pingBand, axis;
            TimelineChart.Bands(bounds, k, gutter, true, false, out fpsBand, out pingBand, out axis);
            plotX = axis.X;
            plotW = axis.Width;

            TimelineChart.Grid(g, bounds, fpsBand, fpsTop, fpsStep, valueFont, labels, k);

            ModePalette p = Theme.PaletteFor(Theme.PerfA);
            var upper = new List<PointF>();
            var lower = new List<PointF>();
            for (int i = 0; i < matches.Count; i++)
            {
                upper.Add(new PointF(X(i), Y(fpsBand, matches[i].Frames.AverageFps)));
                lower.Add(new PointF(X(i), Y(fpsBand, Low(matches[i]))));
            }
            if (matches.Count >= 2)
            {
                var polygon = new List<PointF>(upper);
                lower.Reverse();
                polygon.AddRange(lower);
                using (var area = new SolidBrush(Theme.Alpha(p.Fill, 46))) g.FillPolygon(area, polygon.ToArray());
                using (var line = new Pen(p.Fill, 1.75f * k) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(line, upper.ToArray());
            }
            // Um ponto por partida (pequeno, com o anel da cor do fundo), para contar as partidas na linha.
            float d = 5 * k;
            using (var ring = new SolidBrush(BackColor))
            using (var fill = new SolidBrush(p.Fill))
                foreach (PointF pt in upper)
                {
                    g.FillEllipse(ring, pt.X - d / 2 - 1 * k, pt.Y - d / 2 - 1 * k, d + 2 * k, d + 2 * k);
                    g.FillEllipse(fill, pt.X - d / 2, pt.Y - d / 2, d, d);
                }

            DrawDates(g, bounds, axis, axisFont, k);

            if (hover >= 0 && hover < matches.Count)
            {
                float hx = X(hover);
                using (var guide = new SolidBrush(Theme.Alpha(Color.White, 70)))
                    g.FillRectangle(guide, (float)Math.Round(hx), fpsBand.Y, 1, fpsBand.Height);
                TimelineChart.Dot(g, hx, upper[hover].Y, 7 * k, k, p.Fill);
                TimelineChart.HoverLabel(g, bounds, hx, fpsBand.Y, HoverText(matches[hover]), k);
            }
        }

        /// <summary>A data da primeira e da última partida embaixo delas (e a do meio, se couber), sem sair das bordas.</summary>
        private void DrawDates(Graphics g, RectangleF bounds, RectangleF axis, Font font, float k)
        {
            var shown = new List<int> { 0 };
            if (matches.Count >= 5 && axis.Width > 240 * k) shown.Add(matches.Count / 2);
            if (matches.Count > 1) shown.Add(matches.Count - 1);
            using (var brush = new SolidBrush(Theme.TextTertiary))
            using (var format = new StringFormat(StringFormatFlags.NoWrap))
                foreach (int i in shown)
                {
                    string text = ShortDate(matches[i]);
                    float w = g.MeasureString(text, font, PointF.Empty, format).Width;
                    float x = Math.Max(bounds.X, Math.Min(bounds.Right - w, X(i) - w / 2));
                    g.DrawString(text, font, brush, x, axis.Y + 1 * k, format);
                }
        }

        // ---------------------------------------------------------------- mouse

        protected override bool Interactive { get { return false; } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (plotW <= 0)
            {
                float k = DeviceDpi / 96f;
                plotX = (8 + TimelineChart.Gutter) * k;
                plotW = Math.Max(1, Width - plotX - (8 + TimelineChart.RightPad) * k);
            }
            int index = IndexAt(matches.Count, plotX, plotW, e.X);
            if (index == hover) return;
            hover = index;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover < 0) return;
            hover = -1;
            Invalidate();
        }
    }
}
