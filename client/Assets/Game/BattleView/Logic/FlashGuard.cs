using System;

namespace Game.BattleView
{
    /// <summary>
    /// The one guard for all light of the battle screen: hits, cut-ins and the big words ask it, each before it shines, and do without if it
    /// says no. Never more than three flashes in any one second (spec 15.5; WCAG 2.3.1), and of those that fill a large part of the glass never
    /// more than two. On a real clock: eyes do not care whether the fight runs at 2x or stands still.
    /// </summary>
    public sealed class FlashGuard
    {
        /// <summary>The limit of the spec. The config may only ask for less.</summary>
        public const int Limit = 3, WholeLimit = 2;

        // A little more than a second, so that no rounding of picture times makes one more.
        private const double Second = 1.02;

        private readonly double[] _flashes = new double[Limit], _changes = new double[32];
        private int _nextFlash, _nextChange;

        public FlashGuard()
        {
            for (var i = 0; i < _flashes.Length; i++) _flashes[i] = double.NegativeInfinity;
            for (var i = 0; i < _changes.Length; i++) _changes[i] = double.NegativeInfinity;
        }

        /// <summary>In seconds.</summary>
        public double Now { get; private set; }

        public int PerSecond { get; private set; } = Limit;
        public int WholePerSecond { get; private set; } = WholeLimit;

        /// <summary>What impact.json asks for.</summary>
        public void Allow(int perSecond, int wholePerSecond) => (PerSecond, WholePerSecond) = (Math.Min(perSecond, Limit), Math.Min(wholePerSecond, WholeLimit));

        /// <summary>A small light, on one figure.</summary>
        /// <param name="most">Only if there were fewer than so many: what counts less leaves room for what counts more.</param>
        public bool Ask(int most = Limit)
        {
            var count = 0;
            foreach (var time in _flashes)
                if (Now - time < Second) count++;
            if (count >= Math.Min(most, PerSecond)) return false;
            _flashes[_nextFlash] = Now; // the oldest one, for they come in order
            _nextFlash = (_nextFlash + 1) % _flashes.Length;
            return true;
        }

        /// <summary>A light over a large part of the glass, that is gone after so many seconds.</summary>
        /// <param name="keeps">So many changes must still be free afterwards, for what cannot be refused: a cut-in comes and goes.</param>
        public bool AskWhole(float seconds, int keeps)
        {
            if (!HasRoom(2 + keeps) || !Ask()) return false;
            Change();
            Change(seconds);
            return true;
        }

        /// <summary>
        /// A large part of the glass gets brighter or darker, whatever the reason. Two of them are one flash, and a cut-in or a dark field that
        /// comes and goes is one as well. It is not asked, only counted, so that light gives way to it.
        /// </summary>
        public void Change(float inSeconds = 0)
        {
            _changes[_nextChange] = Now + inSeconds;
            _nextChange = (_nextChange + 1) % _changes.Length;
        }

        /// <summary>Whether so many more changes fit into this second.</summary>
        public bool HasRoom(int changes)
        {
            foreach (var time in _changes)
                if (Now - time < Second) changes++;
            return changes <= 2 * WholePerSecond;
        }

        internal void Pass(float seconds)
        {
            if (seconds > 0) Now += seconds; // also for a time that is no number
        }
    }
}
