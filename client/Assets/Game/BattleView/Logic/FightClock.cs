using System;
using System.Collections.Generic;

namespace Game.BattleView
{
    /// <summary>Why the display stands still. Several can hold it at once, and it goes on when the last one lets go.</summary>
    [Flags]
    public enum Hold
    {
        None = 0,
        /// <summary>The pause button.</summary>
        Player = 1,
        /// <summary>The text of an item is open.</summary>
        Reading = 2,
        /// <summary>A cut-in runs (ruling R6).</summary>
        CutIn = 4,
        /// <summary>The phone is late with keeping the taps (Resume/README.md).</summary>
        Saving = 8,
    }

    /// <summary>
    /// Turns the time of the screen into ticks of the sim. A tick is always 1/30 of a second of the fight: 2x plays more of them,
    /// never longer ones, and a hold plays none. So neither speed nor pause can change a result.
    /// </summary>
    public sealed class FightClock
    {
        /// <summary>After a hiccup the fight is late, instead of jumping ahead.</summary>
        public const float LongestFrame = 0.1f;

        /// <summary>No tick comes while the way to the next battle is shown, so there nothing can jump ahead: it goes by real time. Else its dark of half a second took two at three pictures a second (T-264).</summary>
        private const float LongestOnTheWay = 1;

        private readonly IReadOnlyList<int> _speeds;
        private double _waiting;
        private bool _over, _ticksWait;
        private int _speed;

        /// <param name="speeds">combat.auto.soloSpeeds, or coopSpeeds. The first one is on.</param>
        public FightClock(IReadOnlyList<int> speeds)
        {
            if (speeds.Count == 0) throw new ArgumentException("A fight needs a speed", nameof(speeds));
            _speeds = speeds;
        }

        public int Speed => _speeds[_speed];
        public Hold Holds { get; private set; }
        public bool IsHeld => Holds != Hold.None;

        /// <summary>How far the screen is between the tick before (0) and the last one (1).</summary>
        public float Blend => (float)Math.Min(1, _waiting);

        /// <summary>Of the display, in ticks. It runs on after the end and between two battles, so that a last fall is seen. Never part of the fight.</summary>
        public double Time { get; private set; }

        /// <summary>The display goes on and the fight waits: the party comes in, or the way to the next battle is shown.</summary>
        internal bool TicksWait
        {
            get => _ticksWait;
            set
            {
                _ticksWait = value;
                if (value) DropLeftOver();
            }
        }

        /// <summary>
        /// The display goes on and the fight waits, as between two battles: what flies lands, what burns goes out, a number is read. Whoever wants the field clean before he stops the time turns it on
        /// and waits until <see cref="Fight.HasFlying"/> says no. Only alone: the time of a server waits for nobody.
        /// </summary>
        public bool RunsOut { get; set; }

        /// <summary>1, or less: the fight goes on so much slower and hardly seems to move, while a painting waits for its light (Impact). <see cref="Fight.Pace"/> is another matter: who strikes when.</summary>
        public float Breath { get; set; } = 1;

        public void NextSpeed() => _speed = (_speed + 1) % _speeds.Count;

        public void Set(Hold why, bool on)
        {
            Holds = on ? Holds | why : Holds & ~why;
            if (on) DropLeftOver();
        }

        internal void Add(float seconds, int ticksPerSecond)
        {
            // Also for a time that is no number: nothing passes.
            if (IsHeld || !(seconds > 0)) return;
            var passed = (double)Math.Min(seconds, TicksWait ? LongestOnTheWay : LongestFrame) * ticksPerSecond * Speed * Breath;
            if (!TicksWait && !RunsOut) _waiting += passed;
            Time += passed;
        }

        internal bool TakeTick()
        {
            if (IsHeld || TicksWait || RunsOut || _waiting < 1) return false;
            _over = false;
            _waiting--;
            return true;
        }

        /// <summary>No tick comes any more: stay at the last one.</summary>
        internal void StayAtTheLastTick()
        {
            _over = true;
            _waiting = Math.Min(1, _waiting);
        }

        /// <summary>
        /// A slow picture brings time for several ticks. When one of them stops the fight, the rest must not run behind the stop (ruling R6)
        /// nor after it. What is less than a tick stays: it is where the figures are drawn.
        /// </summary>
        private void DropLeftOver()
        {
            if (!_over) _waiting -= Math.Floor(_waiting);
        }
    }
}
