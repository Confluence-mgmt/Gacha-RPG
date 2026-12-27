using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;

namespace Game.Motion
{
    /// <summary>
    /// Which sheet each figure of a fight plays, and where in it the picture is. It listens to the fight and changes nothing in it. Nothing here
    /// draws: ask <see cref="Of"/> and <see cref="Leaving"/> in each picture, after Fight.Pass.
    /// </summary>
    public sealed class MotionShow
    {
        private readonly Fight _fight;
        private readonly Seat?[] _seats;
        private double _time;

        /// <param name="sheets">The sheets of a unit by its id (Figure.Id). Null: it has none, and nothing is ever played for it.</param>
        /// <param name="say">What does not belong to this fight, in words. Such an action has no sheet, the others go on.</param>
        public MotionShow(Fight fight, Func<string, MotionSheets?> sheets, Action<string> say)
        {
            _fight = fight;
            _time = fight.Clock.Time;
            _seats = new Seat?[fight.Figures.Count];
            var known = new Dictionary<string, MotionSheets?>();
            for (var i = 0; i < _seats.Length; i++)
            {
                var figure = fight.Figures[i];
                if (!known.TryGetValue(figure.Id, out var all)) known.Add(figure.Id, all = sheets(figure.Id));
                if (all != null) _seats[i] = new Seat(figure, _seats.Length, ClocksOf(all, figure, say));
            }
            Join();
            fight.Ticked += Tick;
            fight.Skipped += Tick;
            fight.Passed += Pass;
        }

        /// <summary>What this figure plays now. Null: nothing, it stands or walks as Figure.Pose says.</summary>
        /// <param name="figure">The place in Fight.Figures.</param>
        public SheetPlay? Of(int figure) => _seats[figure]?.Now;

        /// <summary>What it played before, as long as that burns out. Only for what is painted, never for the body.</summary>
        public SheetPlay? Leaving(int figure) => _seats[figure]?.Leaving;

        public void Stop()
        {
            _fight.Ticked -= Tick;
            _fight.Skipped -= Tick;
            _fight.Passed -= Pass;
        }

        /// <summary>The fight may be in its middle: who acts goes on there, who fell lies there. What earlier hits did nobody told us, so it is not shown.</summary>
        private void Join()
        {
            var tick = _fight.State.Tick;
            foreach (var seat in _seats)
            {
                if (seat == null || !seat.Unit.Present) continue;
                var action = seat.Unit.Action;
                if (!seat.Unit.Alive) seat.Begin(MotionAction.Ko, tick - (seat.LengthOf(MotionAction.Ko) * SimInfo.TicksPerSecond));
                else if (action.Phase == ActionPhase.Performing && ActionOf(action.Slot) is { } kind) seat.Begin(kind, action.StartTick, action.Serial, action.Target);
                seat.Now?.Follow(tick, _fight.Clock.Blend, 0);
            }
        }

        /// <summary>After each tick, also one that nobody sees.</summary>
        private void Tick()
        {
            var events = _fight.Events;
            var tick = _fight.State.Tick;
            for (var i = 0; i < events.Count; i++)
            {
                var what = events[i];
                var source = what.Source < 0 ? null : _seats[what.Source];
                var target = what.Target < 0 ? null : _seats[what.Target];
                switch (what.Type)
                {
                    case BattleEventType.ActionStarted:
                        source?.Leave(tick, tick);
                        if (ActionOf((ActionSlot)what.Kind) is { } action) source?.Begin(action, tick, what.ActionSerial, what.Target);
                        break;
                    case BattleEventType.ActionFinished:
                        if (source?.Now is { } done && done.Serial == what.ActionSerial) done.IsFinished = true;
                        break;
                    case BattleEventType.ActionCancelled:
                        if (source?.Now is { } cut && cut.Serial == what.ActionSerial) source.Leave(tick, tick);
                        break;
                    case BattleEventType.Hit:
                        // As in Impact: light only where a blow did something.
                        if (what.Target >= 0 && (what.Flags & (HitFlags.Missed | HitFlags.Immune)) == 0) source?.Playing(what.ActionSerial)?.Lands(what.HitIndex, what.Target);
                        if (what.Amount > 0) target?.Flinch(tick);
                        break;
                    case BattleEventType.StatusLanded:
                    case BattleEventType.BuffStarted:
                    case BattleEventType.BarrierStarted:
                    case BattleEventType.CoverStarted:
                    case BattleEventType.TauntStarted:
                    case BattleEventType.GeneratorStarted:
                    case BattleEventType.Healed:
                    case BattleEventType.Pushed:
                        source?.Now?.Brings(tick);
                        break;
                    case BattleEventType.UnitDied:
                        target?.Leave(tick, tick);
                        target?.Begin(MotionAction.Ko, tick);
                        break;
                    case BattleEventType.UnitRevived:
                        target?.Leave(tick, tick);
                        break;
                }
            }
            // Asked in each tick: of a walk in ticks that nobody saw nothing is left in the next picture.
            foreach (var seat in _seats) seat?.GiveWay(_fight, tick, tick);
        }

        /// <summary>Before each picture.</summary>
        private void Pass()
        {
            var passed = _fight.Clock.Time - _time;
            _time = _fight.Clock.Time;
            foreach (var seat in _seats) seat?.Pass(_fight, passed);
        }

        private static MotionAction? ActionOf(ActionSlot slot) => slot switch
        {
            ActionSlot.Basic => MotionAction.Basic,
            ActionSlot.Skill => MotionAction.Skill,
            ActionSlot.Arts => MotionAction.Arts,
            ActionSlot.TrueArts => MotionAction.TrueArts,
            ActionSlot.SuperArts => MotionAction.SuperArts,
            _ => null, // an item, or something only enemies do
        };

        private static SheetClock?[] ClocksOf(MotionSheets all, Figure figure, Action<string> say)
        {
            var clocks = new SheetClock?[MotionSheets.Actions.Length];
            for (var i = 0; i < clocks.Length; i++)
            {
                if (!(all.Of((MotionAction)i) is { } sheet)) continue;
                var ticks = Array.Empty<int>();
                if (sheet.Ability != null)
                {
                    var action = figure.Unit.Config.Actions.FirstOrDefault(a => ActionOf(a.Slot) == sheet.Action);
                    if (action == null) continue; // it cannot do that in this fight
                    // An ability without hits has one in the sim all the same when it brings something to an enemy. It has no power, and nobody is told of it.
                    if (sheet.Hits.Length > 0 || action.Hits.Any(h => h.RateBp > 0)) ticks = action.Hits.Select(h => h.AtTick).ToArray();
                }
                if (SheetClock.Fault(sheet, ticks) is { } fault) say($"{all.Unit}/{MotionSheets.FileName}, {MotionSheets.Actions[i].Word}: {fault}");
                else clocks[i] = new SheetClock(sheet, ticks);
            }
            return clocks;
        }

        /// <summary>One figure that has sheets.</summary>
        private sealed class Seat
        {
            private readonly Figure _figure;
            private readonly SheetClock?[] _clocks;
            private readonly SheetPlay _one, _two;

            public Seat(Figure figure, int figures, SheetClock?[] clocks)
            {
                _figure = figure;
                _clocks = clocks;
                var most = clocks.Max(c => c == null ? 0 : c.Sheet.Hits.Length);
                (_one, _two) = (new SheetPlay(figure.Unit.Index, figures, most), new SheetPlay(figure.Unit.Index, figures, most));
            }

            public UnitState Unit => _figure.Unit;
            public SheetPlay? Now { get; private set; }
            public SheetPlay? Leaving { get; private set; }

            public double LengthOf(MotionAction action) => _clocks[(int)action] is { } clock ? clock.Sheet.Length - clock.Sheet.Start : 0;

            public SheetPlay? Playing(int serial) => serial == 0 ? null : Now?.Serial == serial ? Now : Leaving?.Serial == serial ? Leaving : null;

            /// <summary>Whoever begins leaves before.</summary>
            public void Begin(MotionAction action, double start, int serial = 0, int target = -1)
            {
                if (!(_clocks[(int)action] is { } clock)) return;
                Now = Leaving == _one ? _two : _one;
                Now.Begin(clock, start, serial, target);
            }

            public void Leave(int tick, double at)
            {
                if (Now == null) return;
                Leaving = Now;
                Now = null;
                Leaving.Leave(tick, at);
            }

            /// <summary>Struck. It is seen when he does nothing else, and not begun anew by each of many quick hits, as in Figure.</summary>
            public void Flinch(int tick)
            {
                if (_clocks[(int)MotionAction.Hit] == null || !Unit.Alive || Unit.Action.Phase == ActionPhase.Performing) return;
                if (Now != null && !(Now.Action == MotionAction.Hit ? Now.TicksIn(tick) >= Poses.Ticks(Pose.Hit) : Now.IsFinished && Now.SecondsIn(tick) >= Now.Sheet.Tail)) return;
                Leave(tick, tick);
                Begin(MotionAction.Hit, tick);
            }

            public void Pass(Fight fight, double passed)
            {
                var (tick, blend) = (fight.State.Tick, fight.Clock.Blend);
                if (Leaving != null)
                {
                    Leaving.Burn(tick, blend, passed);
                    if (Leaving.IsBurnt) Leaving = null;
                }
                Now?.Follow(tick, blend, passed);
                if (Now != null && Unit.Action.Phase == ActionPhase.Performing && Unit.Action.Serial == Now.Serial && Unit.Action.Target >= 0) Now.AimAt(Unit.Action.Target);
                GiveWay(fight, tick, tick + blend);
                if (fight.State.Outcome == BattleOutcome.Victory && !_figure.IsEnemy && Unit.Alive && Unit.Present && (Now == null || (Now.Serial > 0 && Now.Seconds >= Now.Sheet.Tail)))
                {
                    Leave(tick, tick + blend);
                    Begin(MotionAction.Victory, tick + blend);
                }
            }

            /// <summary>To whatever counts now in place of its sheet.</summary>
            public void GiveWay(Fight fight, int tick, double at)
            {
                if (Now != null && IsOver(fight, Now, tick)) Leave(tick, at);
            }

            private bool IsOver(Fight fight, SheetPlay play, int tick)
            {
                if (play.Action == MotionAction.Ko || play.Action == MotionAction.Victory) return false; // he stays like that
                var seconds = play.SecondsIn(tick);
                if (seconds >= play.Sheet.Length) return true;
                if (play.Action == MotionAction.Hit) return _figure.Pose == Pose.Move || fight.State.Outcome != BattleOutcome.Running;
                if (fight.State.Outcome != BattleOutcome.Running) return play.IsPending(tick); // these hits never come
                return play.IsFinished && (_figure.IsHelpless || (_figure.Pose == Pose.Move && seconds >= play.Sheet.Tail));
            }
        }
    }
}
