using System;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>
    /// One of the twelve items: the thing itself large at the right, cut by the edge of the plate, its name over it and whom it reaches at the top left.
    /// The plate has the color of its kind when it can be used, and is nearly black with a bar that fills from the left while it waits.
    /// </summary>
    public sealed class ItemPanel
    {
        private const string NameRole = "small";
        private const float Edge = 7, Shake = 9, ShakeSeconds = 0.3f, Shaded = 0.55f, Aside = 0.4f, PopSeconds = 0.25f;

        private readonly Group _ready, _waiting;
        private readonly Mark _bar, _seconds;
        private readonly UnitState _unit;
        private readonly ActionConfig _action;
        private readonly FlowRules _rules;
        private float _shook = float.PositiveInfinity, _popped = float.PositiveInfinity;
        private bool _wasReady = true;

        internal ItemPanel(Sheet sheet, Element element, Box box, Figure owner, ActionSlot slot, FlowRules rules, FightWords words, Func<string, string, float> width)
        {
            _unit = owner.Unit;
            Slot = slot;
            _rules = rules;
            _action = _unit.Config.ActionIn(slot) ?? throw new ArgumentException("nothing is worn there", nameof(slot));
            Facts = words.Facts(_action);
            _ready = Built(sheet, element, element.Id, box, "item-" + Facts.Kind, "", width);
            _waiting = Built(sheet, element, element.Id + " waits", box, "card-waiting", "off", width);
            var line = new Box(box.X + 12, box.Bottom - 60, 160, 14);
            _waiting.Picture("/Wait", line, "bar", "edge", "box");
            _bar = _waiting.Picture("/Wait/Fill", line.Grown(-3), "bar_fill", Facts.Kind);
            _seconds = _waiting.Word("/Seconds", new Box(box.X + 58, box.Y + 14, 90, 54), "numberBig", "left");
        }

        /// <summary>Of the kit's own button only the plate: that knows where a finger hits it.</summary>
        private Group Built(Sheet sheet, Element element, string id, Box box, string plate, string tint, Func<string, string, float> width)
        {
            var e = element.Copy();
            e.Id = id;
            var group = sheet.Add(id, box);
            foreach (var piece in Parts.Build(e, box, sheet.Look))
                if (piece.Id == id) group.Add(piece);
            (group[""].Picture, group[""].Tint) = (plate, "");
            group.Picture("/Item", box.Grown(-Edge), Facts.Picture + "_cut", tint);
            group.Picture("/Target", new Box(box.X + 9, box.Y + 9, 46, 46), "icon_target_" + Facts.Reach, "sign", "mark");
            group.Word("/Name", new Box(box.X + 12, box.Bottom - 46, box.Width - 20, 40), NameRole, "left", Short(Facts.Name, t => width(t, NameRole), box.Width - 20));
            return group;
        }

        /// <summary>A name that is too long for its plate keeps its last words, which say what it is. The text of the item has the whole name.</summary>
        public static string Short(string name, Func<string, float> width, float room)
        {
            while (width(name) > room && name.IndexOf(' ') is var cut && cut >= 0) name = name.Substring(cut + 1);
            return name;
        }

        public ActionSlot Slot { get; }
        public ItemFacts Facts { get; }

        /// <summary>A tap uses it.</summary>
        public bool IsReady { get; private set; }

        public void Refuse() => _shook = 0;

        internal void Draw(float seconds, Hands? hands, Gestures? gestures, TouchPlace place, float tick)
        {
            var charged = CardPanel.Charged(_unit.Action.ReadyAt(Slot), _action.CooldownTicks, tick + (float)_unit.Action.AheadBp(Slot) / SimInfo.FullBp);
            IsReady = charged >= 1 && _unit.CanAct && !_unit.Status.Has(StatusKind.Curse);
            _ready.On = charged >= 1;
            _waiting.On = charged < 1;
            if (charged < 1)
            {
                _bar.Fill(charged);
                // The bar is the share that is over. The number is the time until then at the speed of now.
                var left = Readiness.RestOf(_unit, Slot, _rules, tick);
                _seconds.On = left < SimInfo.TicksPerSecond * 1000; // once in a fight: there is no time to tell
                if (_seconds.On) _seconds.Say((long)Math.Ceiling(left / SimInfo.TicksPerSecond));
            }
            if (charged >= 1 && !_wasReady) _popped = 0;
            _wasReady = charged >= 1;
            _shook += seconds;
            _popped += seconds;

            var group = charged < 1 ? _waiting : _ready;
            group.X = _shook < ShakeSeconds ? (float)Math.Sin(_shook / ShakeSeconds * Math.PI * 4) * Shake * (1 - _shook / ShakeSeconds) : 0;
            var isDown = gestures != null && gestures.IsDown(place);
            group.Scale = isDown ? .96f : _popped < PopSeconds ? 1 + .06f * (float)Math.Sin(_popped / PopSeconds * Math.PI) : 1;
            var isDragged = hands != null && hands.Dragged.Kind == PlaceKind.Item;
            var isAside = isDragged && !hands!.Dragged.Equals(place) && !hands.Takes(place.Column);
            group.Dark = isAside ? Shaded : !IsReady && charged >= 1 ? Shaded : 0;
            group.Alpha = isDragged && hands!.Dragged.Equals(place) ? Aside : 1;
        }
    }
}
