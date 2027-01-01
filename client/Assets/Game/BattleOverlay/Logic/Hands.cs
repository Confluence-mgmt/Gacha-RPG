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
        /// <summary>After a flick so long for the next one, when the gauge pays for more.</summary>
        public const float AgainSeconds = 0.35f;

        /// <summary>So long a tap waits for a busy unit.</summary>
        public const float WaitSeconds = 1f;

        public const int Items = 3;

        private readonly Fight _fight;
        private readonly Column[] _columns;
        private TouchPlace _dragged;

        /// <param name="mine">The units whose cards these are, from left to right.</param>
        /// <param name="isSolo">Only then a text stops the display.</param>
        public Hands(Fight fight, IReadOnlyList<Figure> mine, bool isSolo)
        {
            _fight = fight;
            IsSolo = isSolo;
            _columns = new Column[mine.Count];
            for (var i = 0; i < mine.Count; i++) _columns[i] = new Column(mine[i].Unit);
        }

        public event Action<FightButton>? Button;

        /// <summary>It cannot be done now: the card or the item shakes its head.</summary>
        public event Action<TouchPlace, ActionRefusal>? Refused;

        /// <summary>For the ring of light under a finger.</summary>
        public event Action<TouchPlace, float, float>? Touched;

        /// <summary>The Arts of this column is ordered: the finger has just left upwards.</summary>
        public event Action<int>? Swiped;

        public bool IsSolo { get; }

        /// <summary>The text of this one is open.</summary>
        public TouchPlace Reading { get; private set; }

        /// <summary>The item in the hand. Kind None: no item is dragged.</summary>
        public TouchPlace Dragged => _dragged;

        /// <summary>The Arts that the flicks so far have chosen, 0 to 3.</summary>
        public int LevelOf(int column) => _columns[column].Level;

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
                    c.Level = 0;
                    c.HasWish = false;
                    continue;
                }
                if (c.Level > 0)
                {
                    c.SinceFlick += seconds;
                    if (c.SinceFlick >= AgainSeconds && (isPulled == null || !isPulled(i))) CastArts(i);
                }
                if (!c.HasWish) continue;
                if (!_fight.Clock.IsHeld && _fight.Moment.Kind == MomentKind.None) c.WishAge += seconds;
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
            var most = Readiness.ArtsLevel(c.Unit);
            if (most == 0)
            {
                c.Level = 0;
                Refused?.Invoke(new TouchPlace(PlaceKind.Card, column), RefusalOf(column, ActionSlot.Arts));
                return;
            }
            Swiped?.Invoke(column);
            c.Level = Math.Min(most, c.Level + 1);
            c.SinceFlick = 0;
            if (c.Level == most) CastArts(column); // nothing higher to wait for
        }

        public void Reads(TouchPlace place)
        {
            Reading = place;
            if (IsSolo) _fight.Clock.Set(Hold.Reading, true);
        }

        public void ReadIt()
        {
            Reading = default;
            if (IsSolo) _fight.Clock.Set(Hold.Reading, false);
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
            else Refused?.Invoke(card, RefusalOf(column, ActionSlot.Arts));
        }

        /// <summary>The newest one counts: whoever taps again has changed his mind.</summary>
        private void Wish(TouchPlace place, ActionSlot slot, int target)
        {
            if (_fight.IsOver || _columns[place.Column].Unit.Config.ActionIn(slot) == null) return;
            var c = _columns[place.Column];
            var (hadOne, old) = (c.HasWish, c.WishPlace);
            (c.HasWish, c.WishPlace, c.WishSlot, c.WishTarget, c.WishAge) = (true, place, slot, target, 0);
            if (hadOne && !old.Equals(place)) Refused?.Invoke(old, ActionRefusal.Busy); // it will not come any more, and says so
            TryWish(place.Column);
        }

        private void TryWish(int column)
        {
            var c = _columns[column];
            var tick = _fight.State.Tick;
            // What was pressed since the last tick is not in the state yet: a second one would be thrown away by the sim.
            var refusal = c.PressedAt == tick ? ActionRefusal.Busy : RefusalOf(column, c.WishSlot);
            if (refusal == ActionRefusal.Busy && c.WishAge < WaitSeconds) return;
            c.HasWish = false;
            if (refusal != ActionRefusal.None)
            {
                Refused?.Invoke(c.WishPlace, refusal);
                return;
            }
            c.PressedAt = tick;
            var setup = c.Unit.Setup;
            _fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputOf(c.WishSlot), c.WishTarget));
        }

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
        }
    }
}
