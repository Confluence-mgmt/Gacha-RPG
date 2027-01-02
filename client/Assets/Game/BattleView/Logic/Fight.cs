using System;
using System.Collections.Generic;
using Game.Sim;

namespace Game.BattleView
{
    /// <summary>A hit to be drawn: from whom, on whom, since when.</summary>
    public readonly struct Strike
    {
        public Strike(int source, int target, Element element, HitFlags flags, double since)
        {
            Source = source;
            Target = target;
            Element = element;
            Flags = flags;
            Since = since;
        }

        public int Source { get; }
        public int Target { get; }
        public Element Element { get; }
        public HitFlags Flags { get; }

        /// <summary>On <see cref="FightClock.Time"/>.</summary>
        public double Since { get; }
    }

    /// <summary>
    /// A fight that somebody else runs, as the server does with a raid: it says which ticks there are and what was tapped in them, and the
    /// phone only plays that. All of it is asked for on the thread of the fight.
    /// </summary>
    public interface IFightSource
    {
        /// <summary>The last tick that is known. The phone never plays beyond it.</summary>
        int Tick { get; }

        /// <summary>All taps so far, by their ticks, the oldest first. It only grows at its end.</summary>
        IReadOnlyList<BattleInput> Inputs { get; }

        /// <summary>StateHash after this tick. Null: not known.</summary>
        ulong? HashAfter(int tick);

        /// <summary>The fight is made and at its start. Whoever counts along begins here.</summary>
        void Begins(Fight fight);

        /// <summary>A tap of this player. It counts when it comes back in Inputs.</summary>
        void Press(BattleInput input);

        /// <summary>Once for each picture, before anything is played.</summary>
        void Pass(float seconds);

        /// <summary>The phone came to something else than what is known. Once. What is known counts, the fight on the phone stands still.</summary>
        void Differs(int tick);
    }

    /// <summary>
    /// One fight on the screen, without Unity. It runs the real Game.Sim and never decides anything: what is shown comes from
    /// <see cref="State"/> and <see cref="Events"/>. Everything a player does goes through <see cref="Press"/>.
    /// </summary>
    public sealed class Fight
    {
        public const int MostStrikes = 16;

        /// <summary>
        /// Only with a source. So many ticks behind it the display goes faster, and further behind it leaves out what nobody can catch up with
        /// by watching: the server takes no tap that is more than a second old. News come every third tick.
        /// </summary>
        public const int FasterFrom = 7, FastFrom = 15, SkipsFrom = 27;

        /// <summary>So many ticks are played in one picture while it skips. None may take long.</summary>
        public const int MostSkipped = 120;

        private readonly Battle _battle;
        private readonly Figure[] _figures;
        private readonly List<BattleInput> _pressed = new List<BattleInput>();
        private readonly List<BattleInput> _inputs = new List<BattleInput>();
        private readonly List<Strike> _strikes = new List<Strike>(MostStrikes);
        private BattleInput[] _now = new BattleInput[4];
        private int _heard;
        private bool _skips, _differs;

        /// <param name="ids">The row in the config of each unit, in the order of BattleState.Units.</param>
        /// <param name="speeds">combat.auto.soloSpeeds, or coopSpeeds.</param>
        /// <param name="source">Who runs it. Null: this phone does.</param>
        public Fight(BattleConfig rules, BattleSetup setup, ulong seed, IReadOnlyList<string> ids, IReadOnlyList<int> speeds, IFightSource? source = null)
        {
            Source = source;
            Rules = rules;
            Setup = setup;
            Seed = seed;
            Clock = new FightClock(speeds);
            _battle = Battle.Create(rules, setup, seed);
            if (ids.Count != State.Units.Length) throw new ArgumentException($"{State.Units.Length} units and {ids.Count} ids", nameof(ids));
            _figures = new Figure[ids.Count];
            for (var i = 0; i < _figures.Length; i++) _figures[i] = new Figure(State.Units[i], ids[i]);
            Stands.Give(_figures, rules.Movement.FieldWidthMilli);
            Read(true);
            if (source == null) return;
            SkipMoment();
            source.Begins(this);
        }

        /// <summary>Who runs this fight. Null: this phone does, as in every fight that somebody plays alone.</summary>
        public IFightSource? Source { get; }

        public BattleConfig Rules { get; }
        public BattleSetup Setup { get; }
        public ulong Seed { get; }
        public FightClock Clock { get; }

        /// <summary>Whoever wants to let something shine asks here first.</summary>
        public FlashGuard Flashes { get; } = new FlashGuard();

        /// <summary>And here he asks last, with what he is about to show.</summary>
        public LightGate Gate { get; } = new LightGate();

        /// <summary>How dark the way to the next battle makes the field, 0 to 1, as the last gate lets it.</summary>
        public float WayDark { get; private set; }

        /// <summary>To read. Nobody outside the sim changes it.</summary>
        public BattleState State => _battle.State;

        /// <summary>What happened in the last tick, in order. Before the first tick: the start.</summary>
        public EventLog Events => _battle.Events;

        /// <summary>By the place in BattleState.Units, so Figures[event.Target] is who was hit.</summary>
        public IReadOnlyList<Figure> Figures => _figures;

        /// <summary>The last hits, the oldest first. Whoever draws one says how long.</summary>
        public IReadOnlyList<Strike> Strikes => _strikes;

        /// <summary>The taps that were played, for the server: with the seed and the setup they are the whole fight. A Continue is not among
        /// them. It costs crystals, so the server writes it itself, at its own tick, and refuses a list that has one.</summary>
        public IReadOnlyList<BattleInput> Inputs => _inputs;

        public ulong Hash => _battle.StateHash();
        public bool IsOver => State.Outcome != BattleOutcome.Running;

        /// <summary>The party comes in, or the way to the next battle is shown. The sim waits meanwhile.</summary>
        public Moment Moment { get; private set; }

        /// <summary>What was pressed and is not played yet: while the clock is held it waits here.</summary>
        public IReadOnlyList<BattleInput> Waiting => _pressed;

        /// <summary>Once for each picture, when its time has passed and nothing is drawn yet. Also while the clock is held.</summary>
        public event Action? Passed;

        /// <summary>Whoever lays light or words over the field says here whether some of it is still there.</summary>
        public event Func<bool>? Flies;

        /// <summary>Something shines or is written over the field now. Asked only while <see cref="FightClock.RunsOut"/> is on.</summary>
        public bool HasFlying
        {
            get
            {
                if (Flies == null) return false;
                foreach (Func<bool> one in Flies.GetInvocationList())
                    if (one()) return true;
                return false;
            }
        }

        /// <summary>After each tick, when Events and Figures are those of this tick. At 2x often twice in one picture.</summary>
        public event Action? Ticked;

        /// <summary>The same for a tick that nobody sees, because the display was too far behind: only to add something up, nothing to show or to hear.</summary>
        public event Action? Skipped;

        /// <summary>For the next tick. The Tick in it does not matter, it is put in here. A Continue counts after a defeat and nowhere else, everything
        /// else only while the fight runs.</summary>
        public void Press(BattleInput input)
        {
            if (Source != null)
            {
                if (!IsOver && !_differs && input.Action != InputAction.Continue) Source.Press(input);
                return;
            }
            var counts = input.Action == InputAction.Continue
                ? State.Outcome == BattleOutcome.Defeat && !_pressed.Exists(i => i.Action == InputAction.Continue)
                : !IsOver;
            if (counts) _pressed.Add(input);
        }

        /// <summary>So fast the next picture goes, 1 at most: whoever draws the hits keeps two climaxes apart with it (Impact, T-258). A fight together has the time of the server and no other.</summary>
        public float Pace { get; set; } = 1;

        /// <summary>Call it once for each picture.</summary>
        /// <param name="seconds">Since the last one, on a real clock.</param>
        public void Pass(float seconds)
        {
            Flashes.Pass(seconds);
            Gate.Pass(seconds);
            if (Source != null)
            {
                Follow(Source, seconds);
                Darken();
                Passed?.Invoke();
                return;
            }
            Clock.Add(seconds * Pace, SimInfo.TicksPerSecond);
            if (Moment.Kind != MomentKind.None && Clock.Time - Moment.Since >= Moment.Ticks) SkipMoment();
            while (GoesOn && Clock.TakeTick()) Step();
            if (!GoesOn) Clock.StayAtTheLastTick();
            Darken();
            Passed?.Invoke();
        }

        /// <summary>The fight goes on at once, and whoever was still to come is there.</summary>
        public void SkipMoment()
        {
            foreach (var figure in _figures) figure.ArriveBy(Clock.Time);
            Moment = default;
            Clock.TicksWait = false;
        }

        public FigurePlace Place(FieldLayout layout, Figure figure) => layout.Place(
            figure.ColumnAt(Clock.Blend), figure.RowAt(Clock.Blend), figure.IsEnemy, figure.Body, figure.Unit.Index, figure.RunUp + figure.StageX).On(figure.StageY, figure.Front);

        /// <summary>Where he is seen: for whatever hangs on him or comes from him, such as numbers, light and effects. On the ground, also when he leaps.</summary>
        public FigurePlace PlaceSeen(FieldLayout layout, Figure figure) => layout.Place(
            figure.ColumnAt(Clock.Blend), figure.RowAt(Clock.Blend), figure.IsEnemy, figure.Body, figure.Unit.Index, figure.RunUp + figure.StageX + figure.Drawn).On(figure.StageY, figure.Front).Lower(figure.DrawnLower);

        /// <summary>Where this figure is seen, when the camera is near: for whatever lies over the field and belongs to somebody in it.</summary>
        public FigurePlace PlaceOnGlass(FieldLayout layout, Figure figure) => Gate.View.OnGlass(PlaceSeen(layout, figure));

        /// <summary>
        /// The time is the server's: nothing holds it, no way between two battles stops it, and a display that is behind hurries.
        /// </summary>
        private void Follow(IFightSource source, float seconds)
        {
            source.Pass(seconds);
            Clock.Set(Clock.Holds, false);
            var behind = source.Tick - State.Tick;
            _skips |= behind >= SkipsFrom;
            if (_skips) Skip(source, MostSkipped);
            Clock.Add(seconds * (behind >= FastFrom ? 2 : behind >= FasterFrom ? 1.25f : 1), SimInfo.TicksPerSecond);
            while (!_skips && MayFollow(source) && Clock.TakeTick()) Step();
            if (_skips || !MayFollow(source)) Clock.StayAtTheLastTick();
            if (IsOver && source.Tick > State.Tick) Differ(source, State.Tick); // over there it goes on
        }

        /// <summary>Up to where the source is, at once and without a word. For a fight that is joined in its middle, before anybody sees it.</summary>
        public void SkipAll()
        {
            if (Source != null) Skip(Source, int.MaxValue);
        }

        private void Skip(IFightSource source, int most)
        {
            _skips = true;
            for (var i = 0; i < most && MayFollow(source); i++) Step();
            _skips = MayFollow(source);
        }

        private bool MayFollow(IFightSource source) => !_differs && !IsOver && State.Tick < source.Tick;

        private void Differ(IFightSource source, int tick)
        {
            if (_differs) return;
            _differs = true;
            source.Differs(tick);
        }

        private bool GoesOn => !IsOver || (State.Outcome == BattleOutcome.Defeat && _pressed.Exists(i => i.Action == InputAction.Continue));

        /// <summary>First of all in each picture: the next enemies come while it is dark.</summary>
        private void Darken()
        {
            var dark = Moment.DarkAtTime(Clock.Time);
            if (dark == WayDark) return;
            Gate.Paint(LightSheet.Way).Lay(LightBox.Everywhere, 0, dark);
            if (Gate.Shows()) WayDark = dark;
        }

        private void Step()
        {
            var tick = State.Tick + 1;
            if (Source != null)
                for (; _heard < Source.Inputs.Count && Source.Inputs[_heard].Tick <= tick; _heard++) _pressed.Add(Source.Inputs[_heard]);
            var count = _pressed.Count;
            if (_now.Length < count) _now = new BattleInput[count];
            for (var i = 0; i < count; i++)
            {
                var input = _pressed[i];
                _now[i] = new BattleInput(tick, input.PlayerSlot, input.UnitSlot, input.Action, input.TargetSlot);
                if (input.Action != InputAction.Continue) _inputs.Add(_now[i]);
            }
            _pressed.Clear();
            _battle.Step(new ReadOnlySpan<BattleInput>(_now, 0, count));
            Read(false);
            if (Source != null) SkipMoment(); // the server waits for no picture
            if (_skips) Skipped?.Invoke();
            else Ticked?.Invoke();
            if (Source?.HashAfter(tick) is { } hash && hash != Hash) Differ(Source, tick);
        }

        private void Read(bool isStart)
        {
            var now = Clock.Time;
            if (isStart) Moment = new Moment(MomentKind.Opening, now, 0, State.WaveCount);
            for (var i = 0; i < Events.Count && !isStart; i++)
                if (Events[i].Type == BattleEventType.WaveStarted) Moment = new Moment(MomentKind.Between, now, Events[i].Kind, State.WaveCount);
            Clock.TicksWait = Moment.Kind != MomentKind.None;
            foreach (var figure in _figures) figure.Go();
            foreach (var figure in _figures)
            {
                var comesAt = !isStart ? now + Moment.NextComeAt : figure.IsEnemy ? now - Figure.ArriveTicks : now + (figure.Unit.Slot * Moment.ComesEvery);
                var foe = Figure.Foe.None;
                foreach (var other in _figures) foe = foe.With(figure, other, _figures);
                figure.Read(Events, foe, now, comesAt, Clock.TicksWait, State.Outcome);
            }
            for (var i = 0; i < Events.Count && !_skips; i++)
            {
                var what = Events[i];
                if (what.Type != BattleEventType.Hit || what.Source < 0 || what.Target < 0) continue;
                if (_strikes.Count == MostStrikes) _strikes.RemoveAt(0);
                _strikes.Add(new Strike(what.Source, what.Target, (Element)what.Kind, what.Flags, now));
            }
        }
    }
}
