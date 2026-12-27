using System;
using System.Collections.Generic;
using Game.Sim;

namespace Game.Motion
{
    /// <summary>
    /// Turns ticks of an action into seconds of its sheet: the start and each hit of the sheet lie on their tick of the sim, all between two of
    /// them is stretched evenly, and after the last one a second is a second.
    /// </summary>
    public sealed class SheetClock
    {
        /// <summary>A sheet that would run faster or slower than this does not belong to that ability (docs/MOTION.md).</summary>
        public const double Fastest = 1.6, Slowest = .6;

        private readonly int[] _ticks;
        private readonly double[] _seconds;

        /// <param name="ticks">Of the hits in the sim, after the start. Throws FormatException when they do not belong together.</param>
        public SheetClock(MotionSheet sheet, IReadOnlyList<int> ticks)
        {
            if (Fault(sheet, ticks) is { } fault) throw new FormatException(fault);
            Sheet = sheet;
            _ticks = new int[ticks.Count + 1];
            _seconds = new double[ticks.Count + 1];
            _seconds[0] = sheet.Start;
            for (var i = 0; i < ticks.Count; i++) (_ticks[i + 1], _seconds[i + 1]) = (ticks[i], sheet.Hits[i]);
        }

        public MotionSheet Sheet { get; }

        /// <summary>When the last hit lands. 0 without hits.</summary>
        public int LastTick => _ticks[_ticks.Length - 1];

        /// <param name="ticks">Since the action began.</param>
        public double SecondsAt(double ticks)
        {
            if (!(ticks > 0)) return _seconds[0];
            var at = _ticks.Length - 1;
            while (at > 0 && _ticks[at] > ticks) at--;
            if (at == _ticks.Length - 1) return _seconds[at] + ((ticks - _ticks[at]) / SimInfo.TicksPerSecond);
            return _seconds[at] + ((ticks - _ticks[at]) / (_ticks[at + 1] - _ticks[at]) * (_seconds[at + 1] - _seconds[at]));
        }

        /// <summary>Why this sheet and these hits do not belong together, or null.</summary>
        public static string? Fault(MotionSheet sheet, IReadOnlyList<int> ticks)
        {
            if (sheet.Hits.Length != ticks.Count) return $"the sheet has {Hits(sheet.Hits.Length)}, and in the config '{sheet.Ability}' has {ticks.Count}";
            for (var i = 0; i < ticks.Count; i++)
            {
                var (since, tick) = i == 0 ? (sheet.Start, 0) : (sheet.Hits[i - 1], ticks[i - 1]);
                double seconds = sheet.Hits[i] - since, sim = (double)(ticks[i] - tick) / SimInfo.TicksPerSecond;
                if (seconds == 0 && sim == 0) continue; // it strikes as it begins
                var speed = sim > 0 ? seconds / sim : double.PositiveInfinity;
                if (speed <= Fastest + 1e-9 && speed >= Slowest - 1e-9) continue;
                var from = i == 0 ? "the start" : $"hit {i - 1}";
                return $"from {from} to hit {i} the sheet takes {Row.Say(seconds)} s and the sim {Row.Say(sim)} s. It would run {(speed > 1 ? "too fast" : "too slow")}: {(double.IsInfinity(speed) ? "endless" : Row.Say(speed))} times, and from {Row.Say(Slowest)} to {Row.Say(Fastest)} is allowed";
            }
            return null;

            static string Hits(int count) => count == 1 ? "1 hit" : $"{count} hits";
        }
    }
}
