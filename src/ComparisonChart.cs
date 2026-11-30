using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MouseModes
{
    /// <summary>
    /// O FPS e o ping das duas partidas do "Antes e depois", em baldes iguais: cada balde é a média dos baldes da partida
    /// que começam nele. Uma partida mais longa que a outra só tem linha até onde foi. Cada medida só entra se as duas
    /// partidas a têm; sem nenhuma das duas, não há série.
    /// </summary>
    public class ComparisonSeries
    {
        /// <summary>Tamanho de cada balde, em s (múltiplo de 5).</summary>
        public double BucketSeconds;
        /// <summary>Segundos que o eixo cobre: a maior das duas partidas.</summary>
        public double TotalSeconds;
        /// <summary>FPS médio de cada balde nesta partida; NaN = sem quadros (todos NaN se uma das duas não mediu FPS).</summary>
        public float[] Now;
        /// <summary>O mesmo na partida anterior.</summary>
        public float[] Before;
        /// <summary>Ping médio de cada balde nesta partida, em ms; NaN = sem medida (todos NaN se uma das duas não mediu).</summary>
        public float[] NowPing;
        /// <summary>O mesmo na partida anterior.</summary>
        public float[] BeforePing;

        public int Count
        {
            get { return Now.Length; }
        }

        /// <summary>As duas partidas têm FPS (a faixa de cima).</summary>
        public bool HasFps
        {
            get { return Any(Now) && Any(Before); }
        }

        /// <summary>As duas partidas têm ping (a faixa de baixo).</summary>
        public bool HasPing
        {
            get { return Any(NowPing) && Any(BeforePing); }
        }

        /// <summary>Mais baldes que isso viram serrilhado com duas linhas juntas (408 px de largura no cartão).</summary>
        internal const int MaxPoints = 90;

        /// <summary>
        /// As duas partidas no mesmo eixo. null se nem o FPS nem o ping foram medidos nas duas (partida antiga, sem a
        /// permissão do Caça-travadinhas e com a rede desligada): sem uma medida comum, não há o que comparar.
        /// </summary>
        public static ComparisonSeries Build(MatchTimeline now, double nowSeconds, MatchTimeline before, double beforeSeconds)
        {
            if (now == null || before == null || now.Points == null || before.Points == null) return null;
            bool fps = now.Points.Exists(p => p.HasFps) && before.Points.Exists(p => p.HasFps);
            bool ping = now.Points.Exists(p => p.HasPing) && before.Points.Exists(p => p.HasPing);
            if (!fps && !ping) return null;

            double total = Math.Max(TimelineChart.Span(now, nowSeconds), TimelineChart.Span(before, beforeSeconds));
            double bucket = Math.Max(Math.Max(now.BucketSeconds, before.BucketSeconds), Math.Ceiling(total / MaxPoints / 5) * 5);
            bucket = Math.Max(MatchTimeline.MinBucketSeconds, Math.Ceiling(bucket / 5 - 1e-9) * 5);
            int count = Math.Max(1, (int)Math.Ceiling(total / bucket - 1e-9));
            return new ComparisonSeries
            {
                BucketSeconds = bucket,
                TotalSeconds = total,
                Now = fps ? Resample(now, bucket, count) : Empty(count),
                Before = fps ? Resample(before, bucket, count) : Empty(count),
                NowPing = ping ? ResamplePing(now, bucket, count) : Empty(count),
                BeforePing = ping ? ResamplePing(before, bucket, count) : Empty(count)
            };
        }

        private static bool Any(float[] values)
        {
            if (values == null) return false;
            foreach (float v in values)
                if (!float.IsNaN(v)) return true;
            return false;
        }

        private static float[] Empty(int count)
        {
            var values = new float[count];
            for (int i = 0; i < count; i++) values[i] = float.NaN;
            return values;
        }

        /// <summary>
        /// Média do FPS dos baldes da partida que caem em cada balde novo (pelo meio deles). Os baldes de uma partida têm
        /// todos a mesma duração, então a média simples é o FPS do trecho.
        /// </summary>
        internal static float[] Resample(MatchTimeline t, double bucket, int count)
        {
            return Resample(t, bucket, count, p => p.HasFps, p => p.Fps);
        }

        /// <summary>Média do ping (o mediano de cada balde da partida) em cada balde novo.</summary>
        internal static float[] ResamplePing(MatchTimeline t, double bucket, int count)
        {
            return Resample(t, bucket, count, p => p.HasPing, p => p.Ping);
        }

        private static float[] Resample(MatchTimeline t, double bucket, int count, Predicate<TimelinePoint> has, Func<TimelinePoint, double> value)
        {
            var sum = new double[count];
            var n = new int[count];
            foreach (TimelinePoint p in t.Points)
            {
                if (!has(p)) continue;
                int i = (int)((p.At + t.BucketSeconds / 2) / bucket);
                if (i < 0 || i >= count) continue;
                sum[i] += value(p);
                n[i]++;
            }
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = n[i] > 0 ? (float)Math.Round(sum[i] / n[i], 1) : float.NaN;
            return result;
        }

        /// <summary>Média dos baldes medidos (NaN se nenhum).</summary>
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

        /// <summary>O balde com o menor valor (-1 se nenhum tem).</summary>
        internal static int Lowest(float[] values)
        {
            int best = -1;
            for (int i = 0; i < values.Length; i++)
                if (!float.IsNaN(values[i]) && (best < 0 || values[i] < values[best])) best = i;
            return best;
        }

        /// <summary>A mediana dos baldes medidos (NaN se nenhum).</summary>
        internal static double Median(float[] values)
        {
            var list = new List<float>();
            foreach (float v in values)
                if (!float.IsNaN(v)) list.Add(v);
            if (list.Count == 0) return double.NaN;
            list.Sort();
            return list[list.Count / 2];
        }
    }

    /// <summary>
    /// Antes e depois no tempo, dentro do cartão do Raio-X: o FPS desta partida (na cor do Performance, por cima) e o da
    /// anterior do mesmo jogo (cinza tracejado, por baixo), no mesmo eixo de minutos desde o começo de cada uma, e o ping
    /// das duas numa faixa baixa embaixo, com as mesmas cores. Passar o mouse mostra os números do trecho. Mesmo
    /// esqueleto do TimelineChart: a faixa que não tem dado some e a outra fica com o espaço.
    /// </summary>
    public class ComparisonChart : GControl
    {
        /// <summary>Altura no cartão com uma faixa só (px a 96 dpi).</summary>
        public const int PreferredHeight = 120;
        /// <summary>Altura com o FPS e o ping (px a 96 dpi): a faixa do ping soma a altura dela e o vão.</summary>
        public const int HeightWithPing = PreferredHeight + (int)(TimelineChart.PingHeight + TimelineChart.BandGap);

        /// <summary>Cor da linha da partida anterior: recua atrás da desta, e o tracejado a separa sem depender da cor.</summary>
        internal static readonly Color BeforeColor = Theme.TextTertiary;

        private ComparisonSeries data;
        private double fpsTop, fpsStep, pingTop, pingStep;
        private bool hasFps, hasPing;
        private int hover = -1;
        private float plotX, plotW;

        public ComparisonChart()
        {
            BackColor = Theme.Surface;
            TabStop = false;
            AccessibleRole = AccessibleRole.Chart;
            AccessibleName = L.T("Esta partida e a anterior no tempo", "This match and the previous one over time");
        }

        internal static Color NowColor
        {
            get { return Theme.PaletteFor(Theme.PerfA).Fill; }
        }

        /// <summary>Altura (px a 96 dpi) do gráfico para essa série: mais alto quando tem as duas faixas.</summary>
        public static int HeightFor(ComparisonSeries series)
        {
            return series != null && series.HasFps && series.HasPing ? HeightWithPing : PreferredHeight;
        }

        public void SetData(ComparisonSeries series)
        {
            data = series;
            hover = -1;
            hasFps = series != null && series.HasFps;
            hasPing = series != null && series.HasPing;
            fpsTop = TimelineChart.NiceTop(hasFps ? Max(series.Now, series.Before) : 0, TimelineChart.FpsSteps, 30, out fpsStep);
            // Com o FPS em cima, o ping tem uma faixa baixa: só o topo e a base.
            pingTop = TimelineChart.NiceTop(hasPing ? Max(series.NowPing, series.BeforePing) : 0, hasFps ? 1 : 2, 10, out pingStep);
            AccessibleDescription = Describe(series);
            Invalidate();
        }

        private static double Max(float[] a, float[] b)
        {
            double max = 0;
            foreach (float v in a) if (!float.IsNaN(v)) max = Math.Max(max, v);
            foreach (float v in b) if (!float.IsNaN(v)) max = Math.Max(max, v);
            return max;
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

        /// <summary>
        /// "12 min · esta 143 FPS, 21 ms · anterior 120 FPS, 25 ms": o minuto do balde e, de cada partida, só o que foi
        /// medido nele.
        /// </summary>
        internal static string HoverText(ComparisonSeries s, int i)
        {
            var parts = new List<string> { TimelineChart.Minutes((i + 0.5) * s.BucketSeconds / 60) + " min" };
            string now = Values(s.Now[i], s.NowPing[i]), before = Values(s.Before[i], s.BeforePing[i]);
            if (now.Length > 0) parts.Add(L.T("esta ", "this ") + now);
            if (before.Length > 0) parts.Add(L.T("anterior ", "previous ") + before);
            if (parts.Count == 1) parts.Add(L.T("sem medida", "not measured"));
            return string.Join(" · ", parts.ToArray());
        }

        private static string Values(float fps, float ping)
        {
            var values = new List<string>();
            if (!float.IsNaN(fps)) values.Add(TimelineChart.Whole(fps) + TimelineChart.FpsUnit);
            if (!float.IsNaN(ping)) values.Add(TimelineChart.Whole(ping) + TimelineChart.PingUnit);
            return string.Join(", ", values.ToArray());
        }

        /// <summary>
        /// O gráfico em texto, para leitor de tela: de cada partida, a média e o trecho mais baixo do FPS e o ping
        /// mediano; e em quantos trechos medidos nas duas esta teve FPS acima.
        /// </summary>
        internal static string Describe(ComparisonSeries s)
        {
            if (s == null) return "";
            var text = new List<string>
            {
                Summary(L.T("Esta partida", "This match"), s.Now, s.NowPing, s),
                Summary(L.T("Anterior", "Previous"), s.Before, s.BeforePing, s)
            };
            int both = 0, above = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (float.IsNaN(s.Now[i]) || float.IsNaN(s.Before[i])) continue;
                both++;
                if (s.Now[i] > s.Before[i]) above++;
            }
            if (both > 0)
                text.Add(L.T("Esta teve FPS acima da anterior em " + above + " de " + both + " trechos.",
                             "This one had higher FPS than the previous one in " + above + " of " + both + " stretches."));
            return string.Join(" ", text.ToArray());
        }

        private static string Summary(string name, float[] fps, float[] ping, ComparisonSeries s)
        {
            var parts = new List<string>();
            int low = ComparisonSeries.Lowest(fps);
            if (s.HasFps && low >= 0)
                parts.Add(L.T("média " + TimelineChart.Whole(ComparisonSeries.Average(fps)) + " FPS, o trecho mais baixo teve " +
                              TimelineChart.Whole(fps[low]) + " FPS, aos " + TimelineChart.Minutes(low * s.BucketSeconds / 60) + " min",
                              "average " + TimelineChart.Whole(ComparisonSeries.Average(fps)) + " FPS, the lowest stretch had " +
                              TimelineChart.Whole(fps[low]) + " FPS, at " + TimelineChart.Minutes(low * s.BucketSeconds / 60) + " min"));
            double median = ComparisonSeries.Median(ping);
            if (s.HasPing && !double.IsNaN(median))
                parts.Add(L.T("ping mediano ", "median ping ") + TimelineChart.Whole(median) + TimelineChart.PingUnit);
            if (parts.Count == 0) return name + L.T(": sem medida.", ": not measured.");
            return name + ": " + string.Join("; ", parts.ToArray()) + ".";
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
        /// o fundo. Mesmo esqueleto do TimelineChart: coluna de valores à esquerda, FPS em cima, ping embaixo e o eixo de
        /// minutos.
        /// </summary>
        internal void Draw(Graphics g, RectangleF bounds, float k, bool withHover)
        {
            if (data == null || data.Count == 0 || (!hasFps && !hasPing)) return;
            Font valueFont = Theme.Num(Theme.TypeScale.Caption);
            Font axisFont = Theme.Ui(Theme.TypeScale.Caption);
            List<string> fpsLabels = hasFps ? TimelineChart.GridLabels(fpsTop, fpsStep, TimelineChart.FpsUnit, true) : new List<string>();
            List<string> pingLabels = hasPing ? TimelineChart.GridLabels(pingTop, pingStep, TimelineChart.PingUnit, false) : new List<string>();
            float gutter = TimelineChart.GutterFor(g, valueFont, k, fpsLabels, pingLabels);

            RectangleF fpsBand, pingBand, axis;
            TimelineChart.Bands(bounds, k, gutter, hasFps, hasPing, out fpsBand, out pingBand, out axis);
            plotX = axis.X;
            plotW = axis.Width;

            if (hasFps)
            {
                TimelineChart.Grid(g, bounds, fpsBand, fpsTop, fpsStep, valueFont, fpsLabels, k);
                DrawPair(g, fpsBand, fpsTop, data.Before, data.Now, k);
            }
            if (hasPing)
            {
                TimelineChart.Grid(g, bounds, pingBand, pingTop, pingStep, valueFont, pingLabels, k);
                DrawPair(g, pingBand, pingTop, data.BeforePing, data.NowPing, k);
            }

            TimelineChart.DrawTimeAxis(g, bounds, axis, axisFont, k, data.TotalSeconds);

            if (withHover && hover >= 0 && hover < data.Count)
            {
                RectangleF main = hasFps ? fpsBand : pingBand;
                float top = main.Y, bottom = pingBand.IsEmpty ? main.Bottom : pingBand.Bottom;
                float hx = X((hover + 0.5) * data.BucketSeconds);
                using (var guide = new SolidBrush(Theme.Alpha(Color.White, 70)))
                    g.FillRectangle(guide, (float)Math.Round(hx), top, 1, bottom - top);
                float d = 7 * k;
                if (hasFps)
                {
                    if (!float.IsNaN(data.Before[hover])) TimelineChart.Dot(g, hx, Y(fpsBand, fpsTop, data.Before[hover]), d, k, BeforeColor);
                    if (!float.IsNaN(data.Now[hover])) TimelineChart.Dot(g, hx, Y(fpsBand, fpsTop, data.Now[hover]), d, k, NowColor);
                }
                if (hasPing)
                {
                    if (!float.IsNaN(data.BeforePing[hover])) TimelineChart.Dot(g, hx, Y(pingBand, pingTop, data.BeforePing[hover]), d, k, BeforeColor);
                    if (!float.IsNaN(data.NowPing[hover])) TimelineChart.Dot(g, hx, Y(pingBand, pingTop, data.NowPing[hover]), d, k, NowColor);
                }
                TimelineChart.HoverLabel(g, bounds, hx, top, HoverText(data, hover), k);
            }
        }

        /// <summary>A anterior por baixo, tracejada e cinza; esta por cima, cheia, na cor do Performance.</summary>
        private void DrawPair(Graphics g, RectangleF band, double top, float[] before, float[] now, float k)
        {
            using (var pen = new Pen(BeforeColor, 1.5f * k) { DashStyle = DashStyle.Dash, DashCap = DashCap.Round, LineJoin = LineJoin.Round })
                DrawLine(g, band, top, before, pen);
            using (var pen = new Pen(NowColor, 1.75f * k) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                DrawLine(g, band, top, now, pen);
        }

        /// <summary>Uma linha por trecho seguido de baldes medidos; um balde sozinho vira um traço da largura dele.</summary>
        private void DrawLine(Graphics g, RectangleF band, double top, float[] values, Pen pen)
        {
            var run = new List<PointF>();
            for (int i = 0; i <= values.Length; i++)
            {
                if (i < values.Length && !float.IsNaN(values[i]))
                {
                    run.Add(new PointF(X((i + 0.5) * data.BucketSeconds), Y(band, top, values[i])));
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
