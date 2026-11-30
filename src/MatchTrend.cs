using System;
using System.Collections.Generic;
using System.Globalization;

namespace MouseModes
{
    /// <summary>Uma partida bem abaixo do FPS habitual do jogo.</summary>
    public sealed class FpsDrop
    {
        /// <summary>Quanto abaixo do habitual, em % (arredondado).</summary>
        public int Percent;
        /// <summary>O FPS médio habitual: a mediana das partidas comparadas.</summary>
        public double Usual;
        /// <summary>Quantas partidas entraram na conta.</summary>
        public int Matches;

        /// <summary>"FPS 18% abaixo do habitual neste jogo (143 nas últimas 8 partidas)."</summary>
        public string Text()
        {
            string usual = Math.Round(Usual).ToString(CultureInfo.InvariantCulture);
            return L.T("FPS " + Percent + "% abaixo do habitual neste jogo (" + usual + " nas últimas " + Matches + " partidas).",
                       "FPS " + Percent + "% below usual for this game (" + usual + " over the last " + Matches + " matches).");
        }
    }

    /// <summary>
    /// A tendência de um jogo no histórico: as partidas dele com FPS medido, em ordem de tempo, e se uma partida ficou bem
    /// abaixo do habitual. Só lê o histórico.
    /// </summary>
    public static class MatchTrend
    {
        /// <summary>Partidas no gráfico de tendência (as mais novas).</summary>
        internal const int MaxPoints = 30;
        /// <summary>Partidas anteriores que formam o "habitual".</summary>
        internal const int UsualMatches = 10;
        /// <summary>Com menos que isso, não há habitual para comparar.</summary>
        internal const int MinUsualMatches = 3;
        /// <summary>Abaixo disto do habitual (85%), a queda vai no aviso do fim da partida.</summary>
        internal const double DropRatio = 0.85;

        /// <summary>As partidas do jogo com FPS medido, da mais antiga para a mais nova, no máximo as MaxPoints mais novas.</summary>
        public static List<MatchRecord> ForGame(IList<MatchRecord> history, string game)
        {
            var list = new List<MatchRecord>();
            if (history == null || string.IsNullOrEmpty(game)) return list;
            foreach (MatchRecord r in history)
                if (r != null && HasFps(r) && string.Equals(r.Game, game, StringComparison.OrdinalIgnoreCase)) list.Add(r);
            list.Sort((a, b) => a.Ended.CompareTo(b.Ended));
            if (list.Count > MaxPoints) list.RemoveRange(0, list.Count - MaxPoints);
            return list;
        }

        /// <summary>
        /// A partida <paramref name="now"/> ficou bem abaixo do habitual do jogo? Habitual = a mediana do FPS médio das
        /// UsualMatches partidas anteriores do mesmo jogo com o mesmo limite de FPS (outro limite muda o FPS de propósito).
        /// null se não ficou, se ela não mediu FPS ou se há menos de MinUsualMatches para comparar.
        /// </summary>
        public static FpsDrop Drop(IList<MatchRecord> history, MatchRecord now)
        {
            if (now == null || !HasFps(now) || history == null) return null;
            var before = new List<MatchRecord>();
            foreach (MatchRecord r in history)
            {
                if (r == null || ReferenceEquals(r, now) || !HasFps(r) || r.Ended >= now.Ended) continue;
                if (!string.Equals(r.Game, now.Game, StringComparison.OrdinalIgnoreCase)) continue;
                if (r.Settings != null && now.Settings != null && r.Settings.FpsCap != now.Settings.FpsCap) continue;
                before.Add(r);
            }
            if (before.Count < MinUsualMatches) return null;
            before.Sort((a, b) => b.Ended.CompareTo(a.Ended));
            if (before.Count > UsualMatches) before.RemoveRange(UsualMatches, before.Count - UsualMatches);

            var fps = before.ConvertAll(r => r.Frames.AverageFps);
            fps.Sort();
            double usual = fps.Count % 2 == 1 ? fps[fps.Count / 2] : (fps[fps.Count / 2 - 1] + fps[fps.Count / 2]) / 2;
            if (!(usual > 0) || now.Frames.AverageFps >= usual * DropRatio) return null;
            return new FpsDrop
            {
                Percent = (int)Math.Round((1 - now.Frames.AverageFps / usual) * 100),
                Usual = usual,
                Matches = before.Count
            };
        }

        private static bool HasFps(MatchRecord r)
        {
            return r.Frames != null && r.Frames.AverageFps > 0 && !double.IsNaN(r.Frames.AverageFps) && !double.IsInfinity(r.Frames.AverageFps);
        }
    }
}
