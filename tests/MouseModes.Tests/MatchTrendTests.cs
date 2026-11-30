using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// A tendência de um jogo: as partidas do gráfico, a queda em relação ao habitual e o gráfico em si. Partidas
    /// inventadas, sem ler nem gravar o histórico de verdade.
    /// </summary>
    public class MatchTrendTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 1, 20, 0, 0, DateTimeKind.Utc);

        private static MatchRecord Match(string game, int day, double fps, int fpsCap = 0, bool frames = true, double low = -1)
        {
            return new MatchRecord
            {
                Game = game,
                Ended = T0.AddDays(day),
                DurationSeconds = 1800,
                Frames = frames ? new FrameReport { Frames = (int)(fps * 1800), AverageFps = fps, Low1Fps = low < 0 ? fps * 0.6 : low, Worst = new List<Stutter>() } : null,
                Settings = new MatchSettings { FpsCap = fpsCap }
            };
        }

        [Fact]
        public void TheGameMatchesGoFromTheOldestWithFpsOnly()
        {
            var history = new List<MatchRecord>
            {
                Match("cs2", 5, 150), Match("r5apex", 4, 90), Match("CS2", 3, 140), Match("cs2", 2, 0, frames: false), Match("cs2", 1, 130)
            };
            List<MatchRecord> points = MatchTrend.ForGame(history, "cs2");
            Assert.Equal(new[] { 130.0, 140.0, 150.0 }, points.ConvertAll(r => r.Frames.AverageFps).ToArray());
            Assert.Empty(MatchTrend.ForGame(history, "valorant"));
            Assert.Empty(MatchTrend.ForGame(null, "cs2"));
        }

        [Fact]
        public void OnlyTheLatestMatchesGoInTheChart()
        {
            var history = new List<MatchRecord>();
            for (int i = 0; i < 45; i++) history.Add(Match("cs2", i, 100 + i));
            List<MatchRecord> points = MatchTrend.ForGame(history, "cs2");
            Assert.Equal(MatchTrend.MaxPoints, points.Count);
            Assert.Equal(115, points[0].Frames.AverageFps);   // as 30 mais novas
            Assert.Equal(144, points[points.Count - 1].Frames.AverageFps);
        }

        [Fact]
        public void DropIsAgainstTheMedianOfTheUsualMatches()
        {
            var history = new List<MatchRecord> { Match("cs2", 1, 140), Match("cs2", 2, 150), Match("cs2", 3, 145) };
            MatchRecord now = Match("cs2", 4, 120);
            history.Add(now);

            FpsDrop drop = MatchTrend.Drop(history, now);
            Assert.NotNull(drop);
            Assert.Equal(145, drop.Usual);       // a mediana de 140, 145 e 150
            Assert.Equal(17, drop.Percent);      // 120 é 17% abaixo
            Assert.Equal(3, drop.Matches);
            Assert.Contains("17%", drop.Text());
            Assert.Contains("145", drop.Text());

            Assert.Null(MatchTrend.Drop(history, Match("cs2", 4, 124))); // 14,5% abaixo: dentro do normal
        }

        [Fact]
        public void NoDropWithoutEnoughComparableMatches()
        {
            MatchRecord now = Match("cs2", 10, 100);
            // Só duas anteriores do jogo; as outras são de outro jogo, de outro limite de FPS, sem FPS ou depois dela.
            var history = new List<MatchRecord>
            {
                Match("cs2", 1, 150), Match("cs2", 2, 150), Match("r5apex", 3, 150), Match("cs2", 4, 150, fpsCap: 141),
                Match("cs2", 5, 0, frames: false), Match("cs2", 11, 150), now
            };
            Assert.Null(MatchTrend.Drop(history, now));
            Assert.Null(MatchTrend.Drop(history, Match("cs2", 10, 0, frames: false)));
            Assert.Null(MatchTrend.Drop(null, now));

            history.Add(Match("cs2", 6, 150)); // a terceira comparável
            Assert.NotNull(MatchTrend.Drop(history, now));
        }

        [Fact]
        public void UsualIsTheLastTenAndAnEvenCountAveragesTheMiddle()
        {
            var history = new List<MatchRecord>();
            for (int i = 0; i < 6; i++) history.Add(Match("cs2", i, 60)); // antigas, fora das últimas 10
            for (int i = 6; i < 16; i++) history.Add(Match("cs2", i, i < 11 ? 100 : 120));
            FpsDrop drop = MatchTrend.Drop(history, Match("cs2", 20, 80));
            Assert.NotNull(drop);
            Assert.Equal(10, drop.Matches);
            Assert.Equal(110, drop.Usual); // cinco 100 e cinco 120: a média dos dois do meio
        }

        // ---------------------------------------------------------------- gráfico

        private class ProbeChart : TrendChart
        {
            public void PaintOnce()
            {
                using (var bmp = new Bitmap(Width, Height))
                using (Graphics g = Graphics.FromImage(bmp))
                    OnPaint(new PaintEventArgs(g, ClientRectangle));
            }

            public void MouseAt(int x)
            {
                OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, x, 10, 0));
            }

            public void MouseOut()
            {
                OnMouseLeave(EventArgs.Empty);
            }
        }

        [Fact]
        public void ChartFindsTheMatchUnderTheMouse()
        {
            Assert.Equal(0, TrendChart.IndexAt(5, 40, 400, 40));
            Assert.Equal(4, TrendChart.IndexAt(5, 40, 400, 440));
            Assert.Equal(2, TrendChart.IndexAt(5, 40, 400, 240));
            Assert.Equal(-1, TrendChart.IndexAt(5, 40, 400, 39));
            Assert.Equal(-1, TrendChart.IndexAt(0, 40, 400, 100));
        }

        [Fact]
        public void HoverAndScreenReaderTexts()
        {
            MatchRecord r = Match("cs2", 0, 143.4, low: 91.6);
            Assert.Equal(r.When() + " · 143 FPS · 1% low 92", TrendChart.HoverText(r));
            Assert.Equal(143.4, TrendChart.Low(Match("cs2", 0, 143.4, low: 0)), 6);   // sem 1% low: sem faixa
            Assert.Equal(143.4, TrendChart.Low(Match("cs2", 0, 143.4, low: 200)), 6); // nunca acima do médio
            Assert.Equal(r.When().Split(' ')[0], TrendChart.ShortDate(r));

            var list = new List<MatchRecord> { Match("cs2", 0, 120), Match("cs2", 1, 150), Match("cs2", 2, 140) };
            string text = TrendChart.Describe(list);
            Assert.Contains("3 ", text);
            Assert.Contains("120", text);
            Assert.Contains("150", text);
            Assert.EndsWith("140.", text);
        }

        [Fact]
        public void ChartDrawsAndFollowsTheMouse()
        {
            using (var chart = new ProbeChart { Size = new Size(480, TrendChart.PreferredHeight) })
            {
                chart.SetData(new List<MatchRecord> { Match("cs2", 0, 120) }); // uma partida só: só o ponto
                chart.PaintOnce();
                var list = new List<MatchRecord>();
                for (int i = 0; i < 12; i++) list.Add(Match("cs2", i, 120 + i * 3));
                chart.SetData(list);
                chart.PaintOnce();
                Assert.Equal(-1, chart.HoverIndex);
                chart.MouseAt(460); // perto da borda direita, dentro da área do gráfico
                Assert.Equal(11, chart.HoverIndex);
                chart.PaintOnce(); // com o rótulo do mouse
                chart.MouseOut();
                Assert.Equal(-1, chart.HoverIndex);
                Assert.Equal(AccessibleRole.Chart, chart.AccessibleRole);
                Assert.False(string.IsNullOrEmpty(chart.AccessibleDescription));
            }
        }
    }
}
