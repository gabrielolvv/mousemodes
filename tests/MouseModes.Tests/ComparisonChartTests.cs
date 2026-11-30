using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// O gráfico do "Antes e depois": as duas partidas em baldes iguais, o mouse, o texto para leitor de tela e o gráfico
    /// no cartão. Partidas inventadas; nada grava o histórico de verdade nem abre o app.
    /// </summary>
    public class ComparisonChartTests
    {
        /// <summary>
        /// Uma partida de minutes em baldes de bucket s, com FPS fps (e sem quadros entre gapFrom e gapTo, em s) e ping
        /// ping em todos os baldes (-1 = rede não medida).
        /// </summary>
        private static MatchTimeline Timeline(double minutes, double bucket, float fps, double gapFrom = -1, double gapTo = -1, int ping = 20)
        {
            var t = new MatchTimeline { BucketSeconds = bucket };
            for (double at = 0; at < minutes * 60; at += bucket)
            {
                var p = new TimelinePoint { At = at, Ping = ping };
                if (!(at >= gapFrom && at < gapTo))
                {
                    p.Fps = fps;
                    p.Low1Fps = fps * 0.6f;
                }
                t.Points.Add(p);
            }
            return t;
        }

        private static MatchRecord Record(double minutes, MatchTimeline timeline, double fps, int hours)
        {
            var report = new MatchReport
            {
                Game = "cs2",
                Duration = TimeSpan.FromMinutes(minutes),
                Culprits = new List<Culprit>(),
                Frames = new FrameReport
                {
                    Frames = (int)(fps * minutes * 60), AverageFps = fps, Low1Fps = fps * 0.6, Low01Fps = fps * 0.4, MedianMs = 1000 / fps,
                    StutterCount = 2, Worst = new List<Stutter>()
                },
                Timeline = timeline
            };
            var settings = new MatchSettings { PointerSpeed = 10, PowerPlan = PowerPlanOption.AltoDesempenho };
            return MatchRecord.From(report, settings, new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc).AddHours(hours));
        }

        private class ProbeChart : ComparisonChart
        {
            public void MouseAt(int x)
            {
                OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, x, 10, 0));
            }

            public void MouseOut()
            {
                OnMouseLeave(EventArgs.Empty);
            }

            public void PaintOnce()
            {
                using (var bmp = new Bitmap(Width, Height))
                using (Graphics g = Graphics.FromImage(bmp))
                    OnPaint(new PaintEventArgs(g, ClientRectangle));
            }
        }

        private static List<T> Find<T>(Control root) where T : Control
        {
            var found = new List<T>();
            foreach (Control c in root.Controls)
            {
                if (c is T) found.Add((T)c);
                found.AddRange(Find<T>(c));
            }
            return found;
        }

        [Fact]
        public void BothMatchesShareTheSameBuckets()
        {
            // 20 min em baldes de 5 s e 30 min em baldes de 10 s: o eixo vai até 30 min, e os baldes servem às duas.
            ComparisonSeries s = ComparisonSeries.Build(Timeline(20, 5, 150), 1200, Timeline(30, 10, 120), 1800);
            Assert.NotNull(s);
            Assert.Equal(1800, s.TotalSeconds);
            Assert.True(s.BucketSeconds >= 10);
            Assert.Equal(0, s.BucketSeconds % 5);
            Assert.True(s.Count <= ComparisonSeries.MaxPoints, s.Count + " baldes");
            Assert.Equal(s.Now.Length, s.Before.Length);
            Assert.True(s.Count * s.BucketSeconds >= s.TotalSeconds);

            // A mais curta acaba antes: os baldes depois dos 20 min ficam sem FPS nela, e com FPS na anterior.
            int last = s.Count - 1;
            Assert.True(float.IsNaN(s.Now[last]));
            Assert.Equal(120, s.Before[last]);
            Assert.Equal(150, s.Now[0]);
        }

        [Fact]
        public void LongMatchesStayWithinTheMaximumNumberOfPoints()
        {
            foreach (double minutes in new[] { 1.0, 7.5, 45, 90, 240 })
            {
                double bucket = MatchTimeline.BucketFor(minutes * 60);
                ComparisonSeries s = ComparisonSeries.Build(Timeline(minutes, bucket, 140), minutes * 60, Timeline(minutes / 2, 5, 130), minutes * 30);
                Assert.True(s.Count <= ComparisonSeries.MaxPoints, minutes + " min: " + s.Count);
                Assert.True(s.Count * s.BucketSeconds >= s.TotalSeconds - 1e-6, minutes + " min");
                Assert.True(s.BucketSeconds >= bucket);
            }
        }

        [Fact]
        public void EachNewBucketIsTheAverageOfTheBucketsInsideIt()
        {
            var t = new MatchTimeline { BucketSeconds = 5 };
            float[] fps = { 100, 120, float.NaN, 140, 160, 180 };
            for (int i = 0; i < fps.Length; i++) t.Points.Add(new TimelinePoint { At = i * 5, Fps = fps[i] });
            float[] r = ComparisonSeries.Resample(t, 15, 2);
            Assert.Equal(110, r[0]);  // 100 e 120 (o balde sem quadros não conta)
            Assert.Equal(160, r[1]);  // 140, 160 e 180
            Assert.True(float.IsNaN(ComparisonSeries.Resample(t, 15, 3)[2]));
        }

        [Fact]
        public void PausesStayGapsInTheComparison()
        {
            ComparisonSeries s = ComparisonSeries.Build(Timeline(20, 10, 150, 300, 420), 1200, Timeline(20, 10, 120), 1200);
            int inGap = (int)(360 / s.BucketSeconds);
            Assert.True(float.IsNaN(s.Now[inGap]));
            Assert.Equal(120, s.Before[inGap]);
        }

        [Fact]
        public void NoChartWithoutAMeasureInBothMatches()
        {
            MatchTimeline fps = Timeline(20, 10, 150);
            Assert.Null(ComparisonSeries.Build(fps, 1200, null, 1200));          // a anterior é de uma versão sem a série
            Assert.Null(ComparisonSeries.Build(null, 1200, fps, 1200));
            Assert.Null(ComparisonSeries.Build(fps, 1200, new MatchTimeline { BucketSeconds = 5 }, 1200));
            // Uma só com FPS e a outra só com ping: nada em comum.
            MatchTimeline fpsNoPing = Timeline(20, 10, 150, ping: TimelinePoint.NoPing);
            MatchTimeline pingNoFps = Timeline(20, 10, 150, 0, 99999);
            Assert.Null(ComparisonSeries.Build(fpsNoPing, 1200, pingNoFps, 1200));
        }

        [Fact]
        public void EachBandOnlyWhenBothMatchesHaveIt()
        {
            // Sem a permissão do Caça-travadinhas numa delas: só o ping.
            ComparisonSeries pingOnly = ComparisonSeries.Build(Timeline(20, 10, 150), 1200, Timeline(20, 10, 150, 0, 99999), 1200);
            Assert.NotNull(pingOnly);
            Assert.False(pingOnly.HasFps);
            Assert.True(pingOnly.HasPing);
            Assert.True(float.IsNaN(pingOnly.Now[3])); // o FPS desta não vai sozinho para o gráfico
            Assert.Equal(ComparisonChart.PreferredHeight, ComparisonChart.HeightFor(pingOnly));

            // Rede desligada numa delas: só o FPS.
            ComparisonSeries fpsOnly = ComparisonSeries.Build(Timeline(20, 10, 150), 1200, Timeline(20, 10, 120, ping: TimelinePoint.NoPing), 1200);
            Assert.True(fpsOnly.HasFps);
            Assert.False(fpsOnly.HasPing);
            Assert.True(float.IsNaN(fpsOnly.NowPing[3]));
            Assert.Equal(ComparisonChart.PreferredHeight, ComparisonChart.HeightFor(fpsOnly));

            // As duas medidas nas duas: as duas faixas, e o gráfico mais alto.
            ComparisonSeries both = ComparisonSeries.Build(Timeline(20, 10, 150, ping: 18), 1200, Timeline(20, 10, 120, ping: 31), 1200);
            Assert.True(both.HasFps && both.HasPing);
            Assert.Equal(18, both.NowPing[3]);
            Assert.Equal(31, both.BeforePing[3]);
            Assert.Equal(ComparisonChart.HeightWithPing, ComparisonChart.HeightFor(both));
            Assert.True(ComparisonChart.HeightWithPing > ComparisonChart.PreferredHeight);
        }

        [Fact]
        public void PingIsTheAverageOfTheBucketsInsideIt()
        {
            var t = new MatchTimeline { BucketSeconds = 5 };
            int[] ping = { 20, 30, TimelinePoint.NoPing, 40, 50, 60 };
            for (int i = 0; i < ping.Length; i++) t.Points.Add(new TimelinePoint { At = i * 5, Ping = ping[i] });
            float[] r = ComparisonSeries.ResamplePing(t, 15, 2);
            Assert.Equal(25, r[0]); // o balde sem ping não conta
            Assert.Equal(50, r[1]);
        }

        [Fact]
        public void MouseFindsTheBucketUnderIt()
        {
            ComparisonSeries s = ComparisonSeries.Build(Timeline(20, 10, 150), 1200, Timeline(20, 10, 120), 1200);
            Assert.Equal(0, ComparisonChart.IndexAt(s, 40, 360, 40));
            Assert.Equal(s.Count - 1, ComparisonChart.IndexAt(s, 40, 360, 400));
            Assert.Equal(s.Count / 2, ComparisonChart.IndexAt(s, 40, 360, 40 + 180.5f));
            Assert.Equal(-1, ComparisonChart.IndexAt(s, 40, 360, 39));
            Assert.Equal(-1, ComparisonChart.IndexAt(s, 40, 360, 401));
            Assert.Equal(-1, ComparisonChart.IndexAt(null, 40, 360, 100));
        }

        [Fact]
        public void HoverShowsBothMatchesAndOnlyWhatWasMeasured()
        {
            var s = new ComparisonSeries
            {
                BucketSeconds = 60,
                TotalSeconds = 240,
                Now = new[] { 143.4f, float.NaN, float.NaN, float.NaN },
                Before = new[] { 120f, 118f, float.NaN, float.NaN },
                NowPing = new[] { 21f, float.NaN, 19.6f, float.NaN },
                BeforePing = new[] { 25f, 24f, float.NaN, float.NaN }
            };
            string now = L.T("esta", "this"), before = L.T("anterior", "previous");
            Assert.Equal("0 min · " + now + " 143 FPS, 21 ms · " + before + " 120 FPS, 25 ms", ComparisonChart.HoverText(s, 0));
            Assert.Equal("1 min · " + before + " 118 FPS, 24 ms", ComparisonChart.HoverText(s, 1));
            Assert.Equal("2 min · " + now + " 20 ms", ComparisonChart.HoverText(s, 2));
            Assert.Equal("3 min · " + L.T("sem medida", "not measured"), ComparisonChart.HoverText(s, 3));
        }

        [Fact]
        public void HoverFollowsTheMouseAndGoesAwayWhenItLeaves()
        {
            ComparisonSeries s = ComparisonSeries.Build(Timeline(20, 10, 150), 1200, Timeline(25, 10, 120), 1500);
            using (var chart = new ProbeChart { Size = new Size(408, ComparisonChart.PreferredHeight) })
            {
                chart.SetData(s);
                chart.PaintOnce();
                Assert.Equal(-1, chart.HoverIndex);
                chart.MouseAt(400);
                Assert.Equal(s.Count - 1, chart.HoverIndex);
                chart.MouseAt(2); // na coluna dos valores
                Assert.Equal(-1, chart.HoverIndex);
                chart.MouseAt(200);
                Assert.True(chart.HoverIndex > 0);
                chart.PaintOnce(); // desenha o ponto e o rótulo sem erro
                chart.MouseOut();
                Assert.Equal(-1, chart.HoverIndex);
            }
        }

        [Fact]
        public void ScreenReaderGetsBothMatchesInWords()
        {
            ComparisonSeries s = ComparisonSeries.Build(Timeline(20, 10, 150, 300, 400, 18), 1200, Timeline(20, 10, 120, ping: 31), 1200);
            using (var chart = new ComparisonChart())
            {
                chart.SetData(s);
                string text = chart.AccessibleDescription;
                Assert.Contains(L.T("Esta partida: média 150 FPS", "This match: average 150 FPS"), text);
                Assert.Contains(L.T("Anterior: média 120 FPS", "Previous: average 120 FPS"), text);
                Assert.Contains(L.T("ping mediano 18 ms", "median ping 18 ms"), text);
                Assert.Contains(L.T("ping mediano 31 ms", "median ping 31 ms"), text);
                int both = 0;
                for (int i = 0; i < s.Count; i++) if (!float.IsNaN(s.Now[i])) both++;
                Assert.Contains(L.T(both + " de " + both + " trechos", both + " of " + both + " stretches"), text);
                Assert.Equal(AccessibleRole.Chart, chart.AccessibleRole);
                Assert.False(string.IsNullOrEmpty(chart.AccessibleName));
            }
        }

        [Fact]
        public void ComparisonCardHasTheChartWhenBothMatchesHaveTheSeries()
        {
            MatchRecord before = Record(25, Timeline(25, 10, 120), 120, 0);
            MatchRecord now = Record(20, Timeline(20, 5, 150), 150, 2);
            using (var form = new MatchReportForm(now.ToReport(), new AppConfig(), null, now, before))
            {
                ComparisonChart chart = Assert.Single(Find<ComparisonChart>(form));
                Control card = chart.Parent;
                Assert.IsType<Card>(card);
                Assert.Equal(ComparisonChart.HeightWithPing, chart.Height); // as duas têm FPS e ping
                Assert.True(chart.Right <= card.Width && chart.Bottom <= card.Height);

                // A legenda dele fica logo abaixo, no mesmo cartão, e cabe nele.
                ChartLegend legend = Find<ChartLegend>(card).Find(l => l.Top >= chart.Bottom);
                Assert.NotNull(legend);
                Assert.Equal(new[] { L.T("Esta partida", "This match"), L.T("Anterior", "Previous") },
                             new List<LegendItem>(legend.Items).ConvertAll(i => i.Text).ToArray());
                Assert.Equal(ComparisonChart.NowColor, legend.Items[0].Color);
                Assert.Equal(ComparisonChart.BeforeColor, legend.Items[1].Color);
                Assert.True(legend.Bottom <= card.Height);

                // Os números ficam por cima e a nota dos ajustes por baixo, sem nada sobreposto ao gráfico.
                foreach (Control c in card.Controls)
                {
                    if (c == chart || c == legend) continue;
                    Assert.False(c.Bounds.IntersectsWith(chart.Bounds), "sobre o gráfico: " + c.GetType().Name + " '" + c.Text + "'");
                    Assert.False(c.Bounds.IntersectsWith(legend.Bounds), "sobre a legenda: " + c.GetType().Name + " '" + c.Text + "'");
                }

                foreach (Label c in Find<Label>(form))
                {
                    if (string.IsNullOrEmpty(c.Text)) continue;
                    Size needed = TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, int.MaxValue), TextFormatFlags.WordBreak);
                    Assert.True(needed.Height <= c.Height + 2, "cortado: " + c.Text);
                }
            }
        }

        [Fact]
        public void ComparisonCardHasNoChartWhenThePreviousMatchHasNoSeries()
        {
            MatchRecord before = Record(25, null, 120, 0);
            MatchRecord now = Record(20, Timeline(20, 5, 150), 150, 2);
            using (var form = new MatchReportForm(now.ToReport(), new AppConfig(), null, now, before))
            {
                Assert.Empty(Find<ComparisonChart>(form));
                Assert.Contains("120 → 150", Texts(form)); // o cartão continua, com os números
            }
        }

        private static string Texts(Control root)
        {
            var text = new System.Text.StringBuilder();
            foreach (Control c in root.Controls)
            {
                text.Append(c.Text).Append('\n');
                text.Append(Texts(c));
            }
            return text.ToString();
        }
    }
}
