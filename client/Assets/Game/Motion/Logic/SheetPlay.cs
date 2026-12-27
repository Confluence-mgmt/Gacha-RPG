using System;

namespace Game.Motion
{
    /// <summary>
    /// A sheet that is played by one figure. It has no clock of its own: <see cref="MotionShow"/> tells it before each picture where the fight is,
    /// and what the sim said about its hits. The object is used again for the next action, so ask for it anew in each picture.
    /// </summary>
    public sealed class SheetPlay
    {
        /// <summary>What still flies when the action is over burns out in .2 s of the fight.</summary>
        public const float BurnsOutTicks = 6;

        /// <summary>A picture never reaches the next tick before the sim does: there a hit may lie that is never going to happen.</summary>
        private const double MostBlend = .999;

        private readonly int[] _first;
        private readonly bool[] _struck;
        private readonly int _figures;
        private SheetClock? _clock;
        private double _start, _leftAt, _leftSeconds, _burnt;
        private bool _isFree, _gave, _hasGifts;

        internal SheetPlay(int figure, int figures, int mostHits)
        {
            Figure = figure;
            _figures = figures;
            _first = new int[mostHits];
            _struck = new bool[mostHits * figures];
        }

        /// <summary>Whose it is: the place in Fight.Figures.</summary>
        public int Figure { get; }
        public MotionSheet Sheet => Clock.Sheet;
        public MotionAction Action => Sheet.Action;

        /// <summary>Since the action began, on the ticks of the sim.</summary>
        public double Ticks { get; private set; }

        /// <summary>The second of the sheet that is to be seen now.</summary>
        public double Seconds => Clock.SecondsAt(Ticks);

        /// <summary>The same for a figure that a hit-stop holds back: give it Figure.Late.</summary>
        public double SecondsAt(float late) => Clock.SecondsAt(Ticks - late);

        /// <summary>At whom it is aimed, the place in Fight.Figures. The sim may change it when the first one falls. Below 0: nobody.</summary>
        public int Target { get; private set; }

        /// <summary>The action is over or was cut off. The body belongs to something else already, and what flies burns out.</summary>
        public bool IsLeaving { get; private set; }

        /// <summary>For everything that is painted: 1, and when it leaves down to 0.</summary>
        public float Strength => !IsLeaving ? 1 : (float)Math.Max(0, 1 - (_burnt / BurnsOutTicks));

        /// <summary>The action is over in the sim, and what is still played is the tail. Whoever fights at arm's length already walks home there.</summary>
        public bool IsFinished { get; internal set; }

        internal SheetClock Clock => _clock!;
        internal int Serial { get; private set; }

        internal bool IsBurnt => _burnt >= BurnsOutTicks;

        /// <summary>
        /// Is this line to be seen now? Not before its time, not without its hit, not when it shows a gift that nobody got, and what had not begun when the action was cut off never comes. A line that
        /// begins before that moment comes with it and is that old already.
        /// </summary>
        /// <param name="age">Seconds since its "at".</param>
        /// <param name="longer">So many seconds more than the file says, for whoever lets something sink back.</param>
        public bool Shows(SheetLine line, out float age, float longer = 0)
        {
            var since = Seconds - line.At;
            age = (float)since;
            if (line.Hit >= 0 && _first[line.Hit] < 0) return false;
            if ((line.Gives && !_gave) || (IsLeaving && line.At > _leftSeconds)) return false;
            return since >= 0 && since < line.Lasts + line.Leaves + longer;
        }

        /// <summary>Did this hit strike this figure? No for a miss, and as long as it has not happened.</summary>
        public bool Struck(int hit, int figure) => hit >= 0 && hit < _clock!.Sheet.Hits.Length && figure >= 0 && figure < _figures && _struck[(hit * _figures) + figure];

        /// <summary>Who is meant by "enemy" in this line: who was struck by its hit, before others the one it was aimed at. Below 0: nobody.</summary>
        public int TargetOf(SheetLine line) => line.Hit < 0 || Struck(line.Hit, Target) ? Target : _first[line.Hit];

        internal void Begin(SheetClock clock, double start, int serial, int target)
        {
            _clock = clock;
            _hasGifts = clock.Sheet.HasGifts;
            _start = start;
            Serial = serial;
            Target = target;
            (Ticks, _burnt, _isFree, _gave, IsLeaving, IsFinished) = (0, 0, false, false, false, false);
            Array.Clear(_struck, 0, _struck.Length);
            for (var i = 0; i < _first.Length; i++) _first[i] = -1;
        }

        /// <summary>A hit that did something to somebody.</summary>
        internal void Lands(int serial, int hit, int target)
        {
            if (serial != Serial || hit < 0 || hit >= Sheet.Hits.Length) return;
            if (_first[hit] < 0) _first[hit] = target;
            _struck[(hit * _figures) + target] = true;
        }

        /// <summary>Is this the tick in which it brings what lines wait for? With the last hit (R92), and without hits at the moment of "gives".</summary>
        internal bool IsGiving(int tick) => _hasGifts && tick - _start == Clock.LastTick;

        /// <summary>Somebody got something.</summary>
        internal void Gave() => _gave = true;

        internal void AimAt(int target) => Target = target;

        /// <summary>Is a hit still to come, or the moment at which it gives?</summary>
        internal bool IsPending(int tick) => Sheet.Moments.Length > 0 && tick - _start < Clock.LastTick;

        /// <summary>How far it is in this tick, also when no picture was made since.</summary>
        internal double TicksIn(int tick) => Math.Max(Ticks, tick - _start);
        internal double SecondsIn(int tick) => Clock.SecondsAt(TicksIn(tick));

        /// <param name="passed">Of the clock of the display, since the last picture.</param>
        internal void Follow(int tick, float blend, double passed)
        {
            var there = tick - _start + Math.Min(MostBlend, blend);
            // Up to the last hit only the sim says how far it is. Then nothing is left that may not happen, so the clock of the display goes on, also
            // when the fight is over or waits. It never falls behind the sim, which can skip ticks.
            Ticks = Math.Max(0, _isFree ? Math.Max(Ticks + passed, there) : there);
            _isFree = !IsPending(tick);
        }

        /// <param name="at">In ticks of the sim.</param>
        internal void Leave(int tick, double at)
        {
            Ticks = TicksIn(tick);
            _leftAt = at;
            _leftSeconds = Seconds;
            _isFree = false;
            IsLeaving = true;
        }

        internal void Burn(int tick, float blend, double passed)
        {
            var there = Math.Max(0, tick + Math.Min(MostBlend, blend) - _leftAt);
            var burnt = _isFree ? Math.Max(_burnt + passed, there) : there;
            _isFree = true;
            Ticks += burnt - _burnt;
            _burnt = burnt;
        }
    }
}
