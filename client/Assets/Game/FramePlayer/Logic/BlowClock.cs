using System;

namespace Game.FramePlayer
{
    /// <summary>
    /// Which frame of an action belongs to a tick of the fight. The pictures know one blow, the fight says when each of its hits falls and how long the action lasts: the frame of the
    /// strike is there with every hit, the wind-up is held until then, and he is home again when the action ends. Whatever the config says, nothing has to be drawn anew.
    /// </summary>
    public static class BlowClock
    {
        /// <summary>The frame before the strike is there for so many ticks: a smear. And a gap between two hits that is shorter than Pause has only that in it.</summary>
        private const double Smear = 1.5, Pause = 10, Shortest = 3, LongestBack = 6, Fastest = 2.5;

        /// <summary>For an action that is no blow, 30 ticks a second. From 1.</summary>
        public static int FrameOf(FigureAction action, double ticks)
        {
            var frame = (int)Math.Floor(Math.Max(0, ticks) * Rate(action) + 1e-4);
            if (frame < action.Frames) return frame + 1;
            return action.Loop ? action.LoopFrom + ((frame - action.LoopFrom + 1) % (action.Frames - action.LoopFrom + 1)) : action.Frames;
        }

        /// <param name="ticks">Since the action began.</param>
        /// <param name="hits">At which tick each hit falls, in their order. None: as if there were no fight.</param>
        /// <param name="lasts">The length of the action in ticks.</param>
        public static int FrameOf(FigureAction action, double ticks, int[] hits, int lasts)
        {
            if (hits.Length == 0 || action.Hits.Count == 0) return FrameOf(action, ticks);
            var strike = action.Hits[0];
            var rate = Rate(action);
            if (ticks < hits[0]) return BeforeTheFirst(strike, ticks, hits[0], rate);

            var last = hits.Length - 1;
            for (var i = 0; i < last; i++)
                if (ticks < hits[i + 1]) return Between(strike, hits[i + 1] - ticks, hits[i + 1] - hits[i]);

            // Faster than drawn when little time is left, never slower, and never so fast that a picture is passed over: then he is not home yet when the next thing begins.
            var home = action.Frames - strike;
            var left = lasts - hits[last];
            var pace = left > 0 ? Math.Min(Fastest, Math.Max(rate, (home + 1.0) / left)) : rate;
            return Math.Min(action.Frames, strike + (int)Math.Floor(((ticks - hits[last]) * pace) + 1e-4));
        }

        private static int BeforeTheFirst(int strike, double ticks, double hit, double rate)
        {
            if (strike < 2) return strike;
            if (hit - ticks <= Math.Min(Smear, hit / 3)) return strike - 1;
            if (strike < 3) return 1;
            var pace = Math.Max(rate, (strike - 2) / Math.Max(1, hit - Smear));
            return Math.Min(strike - 2, 1 + (int)Math.Floor((Math.Max(0, ticks) * pace) + 1e-4)); // the last of the wind-up is held
        }

        /// <summary>The smear is in the air, so he never slides: he strikes, hops back, winds up, hops in, strikes. In a flurry he stays there.</summary>
        private static int Between(int strike, double left, double gap)
        {
            if (gap < Shortest || strike < 3) return strike;
            if (left <= Smear) return strike - 1;
            if (gap < Pause) return strike;
            var back = Smear + Math.Min(LongestBack, gap * .35);
            return left <= back ? strike - 2 : left <= back + Smear ? strike - 1 : strike;
        }

        private static double Rate(FigureAction action) => action.Fps / 30.0;
    }
}
