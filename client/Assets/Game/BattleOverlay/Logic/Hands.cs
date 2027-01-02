using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;

namespace Game.BattleOverlay
{
    public enum FightButton
    {
        Auto,
        Speed,
        Menu,
    }

    /// <summary>
    /// Turns what the fingers meant into inputs for the sim, and nothing else: it never changes the fight. A tap that comes while the unit
    /// is still busy waits a moment, so that nobody has to hit the very tick in which it is free.
    /// </summary>
    public sealed class Hands : ITouched
    {
        /// <summary>After a flick so long for the next one, when the gauge pays for more. The eye does not wait for it: <see cref="Called"/>.</summary>
        public const float AgainSeconds = 0.35f;

        /// <summary>So long a tap waits for a busy unit.</summary>
        public const float WaitSeconds = 1f;

        /// <summary>
        /// So long after its order an Arts may take to begin, in seconds in which the fight runs. That the sim refuses it, it says itself (<see cref="Refuse"/>). This is for an order that never came anywhere: else his hero would
        /// stand poised for ever. Long, for on a slow line it comes late, and then it had two cut-ins (1.5 in T-258).
        /// </summary>
        public const float ComesWithin = 6;

        public const int Items = 3;

        private readonly Fight _fight;
        private readonly Column[] _columns;
        private TouchPlace _dragged;
        private int _turns;

        /// <param name="mine">The units whose cards these are, from left to right.</param>
        /// <param name="isSolo">Only then a text stops the display.</param>
        public Hands(Fight fight, IReadOnlyList<Figure> mine, bool isSolo)
        {
            _fight = fight;
            IsSolo = isSolo;
            _columns = new Column[mine.Count];
            for (var i = 0; i < mine.Count; i++) _columns[i] = new Column(mine[i].Unit);
            fight.Ticked += Hear;
            fight.Skipped += Hear;
        }

        /// <summary>The fight may go on without these hands.</summary>
        public void Stop()
        {
            _fight.Ticked -= Hear;
            _fight.Skipped -= Hear;
        }

        /// <summary>What becomes of the Arts that are ordered: one begins, the sim refuses it, or its hero falls, is stunned or has nobody left to strike on his way there.</summary>
        private void Hear()
        {
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == BattleEventType.InputRejected && (InputAction)e.Amount is >= InputAction.Arts and <= InputAction.SuperArts) Refuse(e.Source, (ActionRefusal)e.Kind);
                else if (e.Type == BattleEventType.ActionStarted && IsArts((ActionSlot)e.Kind)) Begun(e.Source);
                else if (e.Type == BattleEventType.ActionCancelled && (CancelReason)e.Kind != CancelReason.Replaced && e.Source >= 0 && IsArts(_fight.State.Units[e.Source].Action.Slot))
                    Refuse(e.Source, (CancelReason)e.Kind == CancelReason.Down ? ActionRefusal.UnitDown : (CancelReason)e.Kind == CancelReason.NoTarget ? ActionRefusal.BadTarget : ActionRefusal.CannotAct);
            }
        }

        private void Begun(int unit)
        {
            foreach (var c in _columns)
                if (c.Unit.Index == unit) c.IsOrdered = false;
        }

        /// <summary>The Arts that this unit was to begin does not come, in the sim of the server as in ours.</summary>
        private void Refuse(int unit, ActionRefusal why)
        {
            for (var i = 0; i < _columns.Length; i++)
                if (_columns[i].Unit.Index == unit && _columns[i].IsOrdered) TakeBack(i, why);
        }

        /// <summary>What was ordered does not come. The field hears it, and the card says it to the player.</summary>
        private void TakeBack(int column, ActionRefusal why)
        {
            _columns[column].IsOrdered = false;
            Dropped?.Invoke(column);
            Refused?.Invoke(new TouchPlace(PlaceKind.Card, column), why);
        }

        public event Action<FightButton>? Button;

        /// <summary>
        /// In the moment of each flick that counts, long before the sim hears of it (T-258): which column, which Arts it is by now, and whether the hero can begin soon. A second flick raises it.
        /// </summary>
        public event Action<int, ActionSlot, bool>? Called;

        /// <summary>What was called does not come after all. Its card says so too, with <see cref="Refused"/> in the same moment: no Arts that a card has answered ends without a word.</summary>
        public event Action<int>? Dropped;

        /// <summary>It cannot be done now: the card or the item shakes its head.</summary>
        public event Action<TouchPlace, ActionRefusal>? Refused;

        /// <summary>For the ring of light under a finger.</summary>
        public event Action<TouchPlace, float, float>? Touched;

        /// <summary>The same moment as <see cref="Called"/>, for its sound.</summary>
        public event Action<int>? Swiped;

        public bool IsSolo { get; }

        /// <summary>The place in Fight.Figures of the one whose card this is.</summary>
        public int UnitOf(int column) => _columns[column].Unit.Index;

        /// <summary>The text of this one is open.</summary>
        public TouchPlace Reading { get; private set; }

        /// <summary>The item in the hand. Kind None: no item is dragged.</summary>
        public TouchPlace Dragged => _dragged;

        /// <summary>The Arts that the flicks so far have chosen, 0 to 3. Also while it waits for its turn: it can still be raised.</summary>
        public int LevelOf(int column) => Math.Max(_columns[column].Level, OrderedLevel(_columns[column]));

        private static int OrderedLevel(Column c) => c.HasWish && IsArts(c.WishSlot) ? c.WishSlot - ActionSlot.Arts + 1 : 0;
        private static bool IsArts(ActionSlot slot) => slot >= ActionSlot.Arts && slot <= ActionSlot.SuperArts;

        /// <summary>A tap waits until this unit is free.</summary>
        public bool Waits(int column) => _columns[column].HasWish;

        /// <summary>Does the item in the hand do something over this column?</summary>
        public bool Takes(int column)
        {
            if (_dragged.Kind != PlaceKind.Item || column < 0 || column >= _columns.Length) return false;
            var action = ActionOf(_dragged);
            if (action == null) return false;
            return Readiness.IsForOneAlly(action) ? Readiness.IsFor(action, _columns[column].Unit) : column == _dragged.Column;
        }

        public ActionRefusal RefusalOf(int column, ActionSlot slot) =>
            Readiness.Of(_columns[column].Unit, slot, _fight.State.Tick + 1, _fight.Rules.Flow.SkillCancelsBasic);

        /// <param name="seconds">On a real clock.</param>
        /// <param name="isPulled">A finger is on this card and pulls it up.</param>
        public void Pass(float seconds, Func<int, bool>? isPulled = null)
        {
            for (var i = 0; i < _columns.Length; i++)
            {
                var c = _columns[i];
                if (_fight.IsOver)
                {
                    var waited = LevelOf(i) > 0 || c.IsOrdered;
                    Forget(c);
                    if (waited) Refused?.Invoke(new TouchPlace(PlaceKind.Card, i), ActionRefusal.CannotAct);
                    continue;
                }
                if (c.Level > 0)
                {
                    c.SinceFlick += seconds;
                    if (c.SinceFlick >= AgainSeconds && (isPulled == null || !isPulled(i))) CastArts(i);
                }
                Expect(i, seconds);
                if (!c.HasWish) continue;
                if (Runs) c.WishAge += seconds;
                TryWish(i);
            }
        }

        public void Pressed(TouchPlace place, float x, float y) => Touched?.Invoke(place, x, y);

        public void Tapped(TouchPlace place)
        {
            if (place.Kind == PlaceKind.Button) Button?.Invoke((FightButton)place.Row);
            else if (place.Kind == PlaceKind.Card) Wish(place, ActionSlot.Skill, BattleInput.AnyTarget);
            else if (place.Kind == PlaceKind.Item) Wish(place, SlotOf(place), BattleInput.AnyTarget);
        }

        public void Flicked(int column)
        {
            if (_fight.IsOver) return;
            var c = _columns[column];
            if (c.PressedAt == _fight.State.Tick && IsArts(c.PressedSlot)) return; // his is on its way in this very tick
            var most = Readiness.ArtsLevel(c.Unit);
            if (most == 0)
            {
                // One that waits goes on waiting: the gauge can come back until its turn, and if not, it says so itself.
                Refused?.Invoke(new TouchPlace(PlaceKind.Card, column), RefusalOf(column, ActionSlot.Arts));
                return;
            }
            // Stunned, or down: it will not come, and waiting for a second flick would only say so later.
            if (RefusalOf(column, ActionSlot.Arts) is var refusal && refusal != ActionRefusal.None && refusal != ActionRefusal.Busy)
            {
                Forget(c);
                Refused?.Invoke(new TouchPlace(PlaceKind.Card, column), refusal);
                return;
            }
            if (LevelOf(column) == 0) c.Turn = ++_turns; // raised, he keeps it
            c.Level = Math.Min(most, LevelOf(column) + 1);
            if (OrderedLevel(c) > 0) c.HasWish = false; // it is raised before the sim has heard of it
            c.SinceFlick = 0;
            (c.IsCalled, c.IsOrdered) = (true, false); // this one counts now
            c.Calls++;
            Swiped?.Invoke(column);
            Called?.Invoke(column, Readiness.Arts(c.Level), ComesSoon(c.Unit));
            if (c.Level == most) CastArts(column); // nothing higher to wait for
        }

        /// <summary>Nobody sees a cut-in now and its deed long after: whoever is busy for longer, or on the way to the next battle, is only lit.</summary>
        private bool ComesSoon(UnitState unit)
        {
            if (_fight.Moment.Kind != MomentKind.None) return false;
            var action = unit.Action;
            if (action.Phase == ActionPhase.None || action.Slot == ActionSlot.Basic) return true;
            return action.Phase == ActionPhase.Performing && unit.RunningAction is { } runs &&
                action.StartTick + runs.DurationTicks - _fight.State.Tick <= WaitSeconds * SimInfo.TicksPerSecond * _fight.Clock.Speed;
        }

        /// <summary>How many flicks this card has answered with a level. His card shows each of them.</summary>
        public int CallsOf(int column) => _columns[column].Calls;

        private void Forget(Column c)
        {
            (c.Level, c.HasWish) = (0, false);
            c.IsCalled |= c.IsOrdered;
            c.IsOrdered = false;
            Drop(c);
        }

        private void Drop(Column c)
        {
            if (!c.IsCalled) return;
            c.IsCalled = false;
            Dropped?.Invoke(Array.IndexOf(_columns, c));
        }

        /// <summary>His Arts is ordered. It begins (<see cref="Hear"/>), or after <see cref="ComesWithin"/> it does not come any more.</summary>
        private void Expect(int column, float seconds)
        {
            var c = _columns[column];
            if (c.IsOrdered && Runs && (c.OrderAge += seconds) > ComesWithin) TakeBack(column, ActionRefusal.Busy);
        }

        /// <summary>The fight goes on in this picture.</summary>
        private bool Runs => !_fight.Clock.IsHeld && _fight.Moment.Kind == MomentKind.None;

        /// <summary>
        /// Only a text holds the picture, and no cut-in is there that could raise an Arts. The lessons of the first fight hold it the same way until they hear the order: it goes out now, or both would
        /// wait for each other for ever (T-255).
        /// </summary>
        private bool IsReading => _fight.Clock.Holds == Hold.Reading && _fight.Moment.Kind == MomentKind.None;

        public void Reads(TouchPlace place)
        {
            Reading = place;
            if (IsSolo) _fight.Clock.Set(Hold.Reading, true);
        }

        /// <summary>
        /// A lesson holds the time with the same hold as a text: whoever lets go of the card he read must not let the fight go on behind it, not for a single tick. A blow in that tick would stand on the
        /// glass as long as the lesson does.
        /// </summary>
        public bool IsTaught { get; set; }

        public void ReadIt()
        {
            Reading = default;
            if (IsSolo) _fight.Clock.Set(Hold.Reading, IsTaught);
        }

        public void DragBegan(TouchPlace item)
        {
            var refusal = RefusalOf(item.Column, SlotOf(item));
            if (refusal == ActionRefusal.None || refusal == ActionRefusal.Busy) _dragged = item;
            else Refused?.Invoke(item, refusal);
        }

        public void DragEnded(TouchPlace item, int column)
        {
            if (!_dragged.Equals(item) || _dragged.Kind == PlaceKind.None) return;
            var takes = Takes(column);
            _dragged = default;
            if (!takes) return;
            var action = ActionOf(item)!;
            Wish(item, SlotOf(item), Readiness.IsForOneAlly(action) ? _columns[column].Unit.Slot : BattleInput.AnyTarget);
        }

        public void DragLost() => _dragged = default;

        public static ActionSlot SlotOf(TouchPlace item) => ActionSlot.Equip1 + item.Row;

        private ActionConfig? ActionOf(TouchPlace item) => _columns[item.Column].Unit.Config.ActionIn(SlotOf(item));

        private void CastArts(int column)
        {
            var c = _columns[column];
            // The gauge can have gone down since: then the lower one that it still pays for.
            var level = Math.Min(c.Level, Readiness.ArtsLevel(c.Unit));
            c.Level = 0;
            var card = new TouchPlace(PlaceKind.Card, column);
            if (level > 0) Wish(card, Readiness.Arts(level), BattleInput.AnyTarget);
            else
            {
                Drop(c);
                Refused?.Invoke(card, RefusalOf(column, ActionSlot.Arts));
            }
        }

        /// <summary>
        /// Of two taps the newest one counts. An Arts that was called goes before any tap: it can wait for seconds until the others have struck, and people tap on meanwhile. Such a tap is refused like any other
        /// that a busy hero cannot take. To keep it for later would need a second place to wait, and it would be over its <see cref="WaitSeconds"/> before the Arts is done (T-264).
        /// </summary>
        private void Wish(TouchPlace place, ActionSlot slot, int target)
        {
            if (_fight.IsOver || _columns[place.Column].Unit.Config.ActionIn(slot) == null) return;
            var c = _columns[place.Column];
            var (hadOne, old) = (c.HasWish, c.WishPlace);
            if (!IsArts(slot) && LevelOf(place.Column) > 0)
            {
                Refused?.Invoke(place, ActionRefusal.Busy);
                return;
            }
            (c.HasWish, c.WishPlace, c.WishSlot, c.WishTarget, c.WishAge) = (true, place, slot, target, 0);
            if (hadOne && !old.Equals(place)) Refused?.Invoke(old, ActionRefusal.Busy); // it will not come any more, and says so
            TryWish(place.Column);
        }

        private void TryWish(int column)
        {
            var c = _columns[column];
            var tick = _fight.State.Tick;
            // An Arts is ordered when the picture goes on: until then it can be raised, and nothing is paid for a level that nobody asked for.
            var isArts = IsArts(c.WishSlot);
            if (isArts && _fight.Source == null && ((!Runs && !IsReading) || !IsItsTurn(c))) return;
            // What was pressed since the last tick is not in the state yet: a second one would be thrown away by the sim.
            var refusal = c.PressedAt == tick ? ActionRefusal.Busy : RefusalOf(column, c.WishSlot);
            if (refusal == ActionRefusal.Busy && (isArts || c.WishAge < WaitSeconds)) return; // no flick is lost, however long he is busy
            c.HasWish = false;
            if (refusal != ActionRefusal.None)
            {
                if (isArts) Drop(c);
                Refused?.Invoke(c.WishPlace, refusal);
                return;
            }
            c.PressedAt = tick;
            c.PressedSlot = c.WishSlot;
            if (isArts) (c.IsCalled, c.IsOrdered, c.OrderAge) = (false, true, 0); // a skill that goes before it changes nothing for an Arts that was called
            var setup = c.Unit.Setup;
            _fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputOf(c.WishSlot), c.WishTarget));
        }

        /// <summary>
        /// One peak after the other, in the order of the flicks (T-264): the heaviest blow of the next one falls so many ticks after that of the one before him. Their run-ups and light blows overlap, for to wait for all of it
        /// cost the party a fifth more blows of the enemy. Only this player's orders wait, the sim knows nothing of it, and each flick is answered at once (<see cref="Called"/>). Whom Auto would send anyway goes at once, or Auto
        /// would take another Arts than the one he was asked for. Who strikes nobody goes at once too: a healer who waits comes too late.
        /// </summary>
        private bool IsItsTurn(Column c)
        {
            if (c.Unit.Auto[AutoSlot.Arts] != AutoMode.Off) return true;
            if (Climax.Of(_fight, c.Unit, c.WishSlot) is not { } mine) return true;
            foreach (var other in _columns)
            {
                if (other == c) continue;
                if (other.HasWish && IsArts(other.WishSlot) && other.Turn < c.Turn && CouldGo(other)) return false;
                var his = other.PressedAt == _fight.State.Tick && IsArts(other.PressedSlot) ? Climax.Of(_fight, other.Unit, other.PressedSlot) : Climax.Left(_fight, other.Unit);
                if (his is { } left && mine < left + Climax.TicksApart(_fight.Clock.Speed)) return false;
            }
            return true;
        }

        /// <summary>Nothing but the others keeps him. Whoever still has a skill to finish lets the next one go before him.</summary>
        private bool CouldGo(Column c) => Readiness.Of(c.Unit, c.WishSlot, _fight.State.Tick + 1, _fight.Rules.Flow.SkillCancelsBasic) == ActionRefusal.None;

        private static InputAction InputOf(ActionSlot slot) => InputAction.Skill + (slot - ActionSlot.Skill);

        private sealed class Column
        {
            public Column(UnitState unit) => Unit = unit;

            public UnitState Unit { get; }
            public int Level;
            public float SinceFlick;
            public bool HasWish;
            public TouchPlace WishPlace;
            public ActionSlot WishSlot;
            public int WishTarget;
            public float WishAge;
            public int PressedAt = -1;
            public ActionSlot PressedSlot;
            public bool IsCalled, IsOrdered;
            public float OrderAge;
            public int Calls, Turn;
        }
    }
}
