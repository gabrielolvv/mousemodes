using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>
    /// O FPS das duas partidas do "Antes e depois", em baldes iguais: cada balde é a média dos baldes da partida que
    /// começam nele. Uma partida mais longa que a outra só tem linha até onde foi.
    /// </summary>
    public class ComparisonSeries
    {
        /// <summary>Tamanho de cada balde, em s (múltiplo de 5).</summary>
        public double BucketSeconds;
        /// <summary>Segundos que o eixo cobre: a maior das duas partidas.</summary>
        public double TotalSeconds;
        /// <summary>FPS médio de cada balde nesta partida; NaN = sem quadros.</summary>
        public float[] Now;
        /// <summary>O mesmo na partida anterior.</summary>
        public float[] Before;

        public int Count
        {
            get { return Now.Length; }
        }

        /// <summary>Mais baldes que isso viram serrilhado com duas linhas juntas (408 px de largura no cartão).</summary>
        internal const int MaxPoints = 90;

        /// <summary>
        /// Os dois FPS no mesmo eixo. null se uma das partidas não tem FPS na série (partida antiga, sem a permissão do
        /// Caça-travadinhas): sem as duas, não há o que comparar.
        /// </summary>
        public static ComparisonSeries Build(MatchTimeline now, double nowSeconds, MatchTimeline before, double beforeSeconds)
        {
            if (!HasFps(now) || !HasFps(before)) return null;
            double total = Math.Max(TimelineChart.Span(now, nowSeconds), TimelineChart.Span(before, beforeSeconds));
            double bucket = Math.Max(Math.Max(now.BucketSeconds, before.BucketSeconds), Math.Ceiling(total / MaxPoints / 5) * 5);
            bucket = Math.Max(MatchTimeline.MinBucketSeconds, Math.Ceiling(bucket / 5 - 1e-9) * 5);
            int count = Math.Max(1, (int)Math.Ceiling(total / bucket - 1e-9));
            return new ComparisonSeries
            {
                BucketSeconds = bucket,
                TotalSeconds = total,
                Now = Resample(now, bucket, count),
                Before = Resample(before, bucket, count)
            };
        }

        private static bool HasFps(MatchTimeline t)
        {
            return t != null && t.Points != null && t.Points.Exists(p => p.HasFps);
        }

        /// <summary>
        /// Média do FPS dos baldes da partida que caem em cada balde novo (pelo meio deles). Os baldes de uma partida têm
        /// todos a mesma duração, então a média simples é o FPS do trecho.
        /// </summary>
        internal static float[] Resample(MatchTimeline t, double bucket, int count)
        {
            var sum = new double[count];
            var n = new int[count];
            foreach (TimelinePoint p in t.Points)
            {
                if (!p.HasFps) continue;
                int i = (int)((p.At + t.BucketSeconds / 2) / bucket);
                if (i < 0 || i >= count) continue;
                sum[i] += p.Fps;
                n[i]++;
            }
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = n[i] > 0 ? (float)Math.Round(sum[i] / n[i], 1) : float.NaN;
            return result;
        }

        /// <summary>Média dos baldes com FPS (NaN se nenhum).</summary>
        internal static double Average(float[] values)
        {
            double sum = 0;
            int n = 0;
            foreach (float v in values)
            {
                if (float.IsNaN(v)) continue;
                sum += v;
                n++;
            }
            return n > 0 ? sum / n : double.NaN;
        }

        /// <summary>O balde com o menor FPS (-1 se nenhum tem).</summary>
        internal static int Lowest(float[] values)
        {
            int best = -1;
            for (int i = 0; i < values.Length; i++)
                if (!float.IsNaN(values[i]) && (best < 0 || values[i] < values[best])) best = i;
            return best;
        }
    }

    /// <summary>
    /// Antes e depois no tempo, dentro do cartão do Raio-X: o FPS desta partida (na cor do Performance, por cima) e o da
    /// anterior do mesmo jogo (cinza tracejado, por baixo), no mesmo eixo de minutos desde o começo de cada uma. Passar o
    /// mouse mostra os dois números do trecho. Só o FPS: é o número que a pessoa quer ver se melhorou.
    /// </summary>
    public class ComparisonChart : GControl
    {
        /// <summary>Altura no cartão (px a 96 dpi).</summary>
        public const int PreferredHeight = 120;

        /// <summary>Cor da linha da partida anterior: recua atrás da desta, e o tracejado a separa sem depender da cor.</summary>
        internal static readonly Color BeforeColor = Theme.TextTertiary;

        private ComparisonSeries data;
        private double fpsTop, fpsStep;
        private int hover = -1;
        private float plotX, plotW;

        public ComparisonChart()
        {
            BackColor = Theme.Surface;
            TabStop = false;
            AccessibleRole = AccessibleRole.Chart;
            AccessibleName = L.T("FPS no tempo, esta partida e a anterior", "FPS over time, this match and the previous one");
        }

        internal static Color NowColor
        {
            get { return Theme.PaletteFor(Theme.PerfA).Fill; }
        }

        public void SetData(ComparisonSeries series)
        {
            data = series;
            hover = -1;
            double max = 0;
            if (series != null)
            {
                foreach (float v in series.Now) if (!float.IsNaN(v)) max = Math.Max(max, v);
                foreach (float v in series.Before) if (!float.IsNaN(v)) max = Math.Max(max, v);
            }
            fpsTop = TimelineChart.NiceTop(max, TimelineChart.FpsSteps, 30, out fpsStep);
            AccessibleDescription = Describe(series);
            Invalidate();
        }

        /// <summary>O balde sob o mouse (-1 = nenhum).</summary>
        internal int HoverIndex
        {
            get { return hover; }
        }

        // ---------------------------------------------------------------- contas (sem desenho, testáveis)

        /// <summary>O balde sob o x do mouse (px), na área do gráfico [x, x + width]; -1 fora dela.</summary>
        internal static int IndexAt(ComparisonSeries s, float x, float width, float mouseX)
        {
            if (s == null || s.Count == 0 || width <= 0 || mouseX < x || mouseX > x + width) return -1;
            double at = (mouseX - x) / width * s.TotalSeconds;
            return Math.Max(0, Math.Min(s.Count - 1, (int)(at / s.BucketSeconds)));
        }

        /// <summary>"12 min · esta 143 FPS · anterior 120 FPS": o minuto do balde e só o que foi medido nele.</summary>
        internal static string HoverText(ComparisonSeries s, int i)
        {
            var parts = new List<string> { TimelineChart.Minutes((i + 0.5) * s.BucketSeconds / 60) + " min" };
            if (!float.IsNaN(s.Now[i])) parts.Add(L.T("esta ", "this ") + TimelineChart.Whole(s.Now[i]) + TimelineChart.FpsUnit);
            if (!float.IsNaN(s.Before[i])) parts.Add(L.T("anterior ", "previous ") + TimelineChart.Whole(s.Before[i]) + TimelineChart.FpsUnit);
            if (parts.Count == 1) parts.Add(L.T("sem quadros medidos", "no frames measured"));
            return string.Join(" · ", parts.ToArray());
        }

        /// <summary>
        /// O gráfico em texto, para leitor de tela: a média e o trecho mais baixo de cada partida e em quantos trechos
        /// medidos nas duas esta ficou acima.
        /// </summary>
        internal static string Describe(ComparisonSeries s)
        {
            if (s == null) return "";
            var text = new List<string>
            {
                Summary(L.T("Esta partida", "This match"), s.Now, s.BucketSeconds),
                Summary(L.T("Anterior", "Previous"), s.Before, s.BucketSeconds)
            };
            int both = 0, above = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (float.IsNaN(s.Now[i]) || float.IsNaN(s.Before[i])) continue;
                both++;
                if (s.Now[i] > s.Before[i]) above++;
            }
            if (both > 0)
                text.Add(L.T("Esta ficou acima da anterior em " + above + " de " + both + " trechos.",
                             "This one was above the previous one in " + above + " of " + both + " stretches."));
            return string.Join(" ", text.ToArray());
        }

        private static string Summary(string name, float[] values, double bucket)
        {
            int low = ComparisonSeries.Lowest(values);
            if (low < 0) return name + L.T(": sem FPS medido.", ": no FPS measured.");
            return name + L.T(": média " + TimelineChart.Whole(ComparisonSeries.Average(values)) + " FPS, o trecho mais baixo teve " +
                              TimelineChart.Whole(values[low]) + " FPS, aos " + TimelineChart.Minutes(low * bucket / 60) + " min.",
                              ": average " + TimelineChart.Whole(ComparisonSeries.Average(values)) + " FPS, the lowest stretch had " +
                              TimelineChart.Whole(values[low]) + " FPS, at " + TimelineChart.Minutes(low * bucket / 60) + " min.");
        }

        // ---------------------------------------------------------------- desenho

        private float X(double seconds)
        {
            return plotX + (float)(Math.Max(0, Math.Min(data.TotalSeconds, seconds)) / data.TotalSeconds) * plotW;
        }

        private static float Y(RectangleF band, double top, double value)
        {
            return band.Bottom - (float)(Math.Max(0, Math.Min(top, value)) / top) * band.Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Begin(e);
            Draw(g, new RectangleF(0, 0, Width, Height), g.DpiX / 96f, true);
        }

        /// <summary>
        /// Desenha em bounds (px do dispositivo), com as medidas a 96 dpi multiplicadas por k (= g.DpiX / 96). Não limpa
        /// o fundo. Mesmo esqueleto do TimelineChart: coluna de valores à esquerda e eixo de minutos embaixo.
        /// </summary>
        internal void Draw(Graphics g, RectangleF bounds, float k, bool withHover)
        {
            if (data == null || data.Count == 0) return;
            Font valueFont = Theme.Num(Theme.TypeScale.Caption);
            Font axisFont = Theme.Ui(Theme.TypeScale.Caption);
            List<string> labels = TimelineChart.GridLabels(fpsTop, fpsStep, TimelineChart.FpsUnit, true);
            float gutter = TimelineChart.GutterFor(g, valueFont, k, labels);

            float x = bounds.X + gutter, w = Math.Max(1, bounds.Right - x - TimelineChart.RightPad * k);
            float top = bounds.Y + TimelineChart.TopPad * k;
            float bottom = bounds.Bottom - TimelineChart.AxisHeight * k;
            var axis = new RectangleF(x, bottom, w, TimelineChart.AxisHeight * k);
            var band = new RectangleF(x, top, w, Math.Max(1, bottom - TimelineChart.AxisGap * k - top));
            plotX = x;
            plotW = w;

            TimelineChart.Grid(g, bounds, band, fpsTop, fpsStep, valueFont, labels, k);

            // A anterior por baixo, tracejada e cinza; esta por cima, cheia, na cor do Performance.
            using (var before = new Pen(BeforeColor, 1.5f * k) { DashStyle = DashStyle.Dash, DashCap = DashCap.Round, LineJoin = LineJoin.Round })
                DrawLine(g, band, data.Before, before);
            using (var now = new Pen(NowColor, 1.75f * k) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                DrawLine(g, band, data.Now, now);

            TimelineChart.DrawTimeAxis(g, bounds, axis, axisFont, k, data.TotalSeconds);

            if (withHover && hover >= 0 && hover < data.Count)
            {
                float hx = X((hover + 0.5) * data.BucketSeconds);
                using (var guide = new SolidBrush(Theme.Alpha(Color.White, 70)))
                    g.FillRectangle(guide, (float)Math.Round(hx), band.Y, 1, band.Height);
                float d = 7 * k;
                if (!float.IsNaN(data.Before[hover])) TimelineChart.Dot(g, hx, Y(band, fpsTop, data.Before[hover]), d, k, BeforeColor);
                if (!float.IsNaN(data.Now[hover])) TimelineChart.Dot(g, hx, Y(band, fpsTop, data.Now[hover]), d, k, NowColor);
                TimelineChart.HoverLabel(g, bounds, hx, band.Y, HoverText(data, hover), k);
            }
        }

        /// <summary>Uma linha por trecho seguido de baldes com FPS; um balde sozinho vira um traço da largura dele.</summary>
        private void DrawLine(Graphics g, RectangleF band, float[] values, Pen pen)
        {
            var run = new List<PointF>();
            for (int i = 0; i <= values.Length; i++)
            {
                if (i < values.Length && !float.IsNaN(values[i]))
                {
                    run.Add(new PointF(X((i + 0.5) * data.BucketSeconds), Y(band, fpsTop, values[i])));
                    continue;
                }
                if (run.Count == 1)
                {
                    float y = run[0].Y, x0 = X((i - 1) * data.BucketSeconds), x1 = X(i * data.BucketSeconds);
                    g.DrawLine(pen, x0, y, x1, y);
                }
                else if (run.Count > 1) g.DrawLines(pen, run.ToArray());
                run.Clear();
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
                plotX = TimelineChart.Gutter * k;
                plotW = Math.Max(1, Width - plotX - TimelineChart.RightPad * k);
            }
            int index = IndexAt(data, plotX, plotW, e.X);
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
