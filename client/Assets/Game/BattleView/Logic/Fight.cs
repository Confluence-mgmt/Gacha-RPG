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
    /// One fight on the screen, without Unity. It runs the real Game.Sim and never decides anything: what is shown comes from
    /// <see cref="State"/> and <see cref="Events"/>. Everything a player does goes through <see cref="Press"/>.
    /// </summary>
    public sealed class Fight
    {
        public const int MostStrikes = 16;

        private readonly Battle _battle;
        private readonly Figure[] _figures;
        private readonly List<BattleInput> _pressed = new List<BattleInput>();
        private readonly List<BattleInput> _inputs = new List<BattleInput>();
        private readonly List<Strike> _strikes = new List<Strike>(MostStrikes);
        private BattleInput[] _now = new BattleInput[4];

        /// <param name="ids">The row in the config of each unit, in the order of BattleState.Units.</param>
        /// <param name="speeds">combat.auto.soloSpeeds, or coopSpeeds.</param>
        public Fight(BattleConfig rules, BattleSetup setup, ulong seed, IReadOnlyList<string> ids, IReadOnlyList<int> speeds)
        {
            Rules = rules;
            Setup = setup;
            Seed = seed;
            Clock = new FightClock(speeds);
            _battle = Battle.Create(rules, setup, seed);
            if (ids.Count != State.Units.Length) throw new ArgumentException($"{State.Units.Length} units and {ids.Count} ids", nameof(ids));
            _figures = new Figure[ids.Count];
            for (var i = 0; i < _figures.Length; i++) _figures[i] = new Figure(State.Units[i], ids[i]);
            Read(true);
        }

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

        /// <summary>After each tick, when Events and Figures are those of this tick. At 2x often twice in one picture.</summary>
        public event Action? Ticked;

        /// <summary>For the next tick. The Tick in it does not matter, it is put in here. A Continue counts after a defeat and nowhere else, everything
        /// else only while the fight runs.</summary>
        public void Press(BattleInput input)
        {
            var counts = input.Action == InputAction.Continue
                ? State.Outcome == BattleOutcome.Defeat && !_pressed.Exists(i => i.Action == InputAction.Continue)
                : !IsOver;
            if (counts) _pressed.Add(input);
        }

        /// <summary>Call it once for each picture.</summary>
        /// <param name="seconds">Since the last one, on a real clock.</param>
        public void Pass(float seconds)
        {
            Flashes.Pass(seconds);
            Gate.Pass(seconds);
            Clock.Add(seconds, SimInfo.TicksPerSecond);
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
            figure.XAt(Clock.Blend), figure.RowAt(Clock.Blend), figure.IsEnemy, figure.IsGiant, figure.Unit.Index);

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
            Ticked?.Invoke();
        }

        private void Read(bool isStart)
        {
            var now = Clock.Time;
            if (isStart) Moment = new Moment(MomentKind.Opening, now, 0, State.WaveCount);
            for (var i = 0; i < Events.Count && !isStart; i++)
                if (Events[i].Type == BattleEventType.WaveStarted) Moment = new Moment(MomentKind.Between, now, Events[i].Kind, State.WaveCount);
            Clock.TicksWait = Moment.Kind != MomentKind.None;
            foreach (var figure in _figures)
            {
                var comesAt = !isStart ? now + Moment.NextComeAt : figure.IsEnemy ? now - Figure.ArriveTicks : now + (figure.Unit.Slot * Moment.ComesEvery);
                figure.Read(Events, now, comesAt, Clock.TicksWait, State.Outcome);
            }
            for (var i = 0; i < Events.Count; i++)
            {
                var what = Events[i];
                if (what.Type != BattleEventType.Hit || what.Source < 0 || what.Target < 0) continue;
                if (_strikes.Count == MostStrikes) _strikes.RemoveAt(0);
                _strikes.Add(new Strike(what.Source, what.Target, (Element)what.Kind, what.Flags, now));
            }
        }
    }
}
