using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;

namespace Game.BattleOverlay
{
    public enum Count
    {
        Dealt,
        Taken,
        Healed,
        Break,
    }

    /// <summary>What each unit of the party did so far, added up from the events of the sim. The page after the fight (T-078) reads it too.</summary>
    public sealed class Tally
    {
        public const int Counts = (int)Count.Break + 1;

        private readonly long[] _sums;
        private readonly Fight _fight;

        /// <summary>From the very first tick on: made before the fight begins.</summary>
        public Tally(Fight fight)
        {
            _fight = fight;
            _sums = new long[fight.State.PlayerCount * Counts];
            fight.Ticked += Read;
            fight.Skipped += Read;
        }

        /// <param name="unit">Its place in BattleState.Units.</param>
        public long Of(int unit, Count what) => _sums[unit * Counts + (int)what];

        public long MostOf(IReadOnlyList<Figure> units, Count what)
        {
            long most = 0;
            foreach (var figure in units)
                if (Of(figure.Unit.Index, what) > most) most = Of(figure.Unit.Index, what);
            return most;
        }

        public void Stop()
        {
            _fight.Ticked -= Read;
            _fight.Skipped -= Read;
        }

        private void Read()
        {
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case BattleEventType.Hit:
                    case BattleEventType.DamageOverTime:
                        Add(e.Source, Count.Dealt, e.Amount);
                        Add(e.Target, Count.Taken, e.Amount);
                        break;
                    case BattleEventType.Healed:
                        Add(e.Source, Count.Healed, e.Amount);
                        break;
                    case BattleEventType.BreakDamaged:
                        Add(e.Source, Count.Break, e.Amount);
                        break;
                }
            }
        }

        private void Add(int unit, Count what, long amount)
        {
            if (unit >= 0 && unit < _fight.State.PlayerCount) _sums[unit * Counts + (int)what] += amount;
        }
    }
}
