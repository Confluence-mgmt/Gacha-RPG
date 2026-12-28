using System;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>One of the twelve items: a plate in the color of its kind when it can be used, nearly black with a bar that fills from the left while it waits.</summary>
    public sealed class ItemPanel
    {
        private const string NameRole = "small";
        private const float Shake = 9, ShakeSeconds = 0.3f, Shaded = 0.55f, Aside = 0.4f, PopSeconds = 0.25f;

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
            var e = element.Copy();
            (e.Text, e.Icon, e.Tint, e.Art) = (Short(Facts.Name, t => width(t, NameRole), box.Width - 16), Facts.Icon, Facts.Kind, Facts.Reach);
            _ready = sheet.Add(e, box);
            e = e.Copy();
            // Built just before it is ready, so that its bar is drawn as long as it can be.
            (e.Id, e.Value, e.Text2) = (element.Id + " waits", 0.0001f, "0");
            _waiting = sheet.Add(e, box);
            _bar = _waiting["/Wait/Fill"];
            _seconds = _waiting["/Seconds"];
        }

        /// <summary>A name that is too long for its plate keeps its last words, which say what it is. The text of the item has the whole name.</summary>
        public static string Short(string name, Func<string, float> width, float room)
        {
            while (width(name) > room && name.IndexOf(' ') is var cut && cut >= 0) name = name.Substring(cut + 1);
            return name;
        }

        public ActionSlot Slot { get; }
        public ItemFacts Facts { get; }

        /// <summary>The picture that a finger carries away.</summary>
        public Mark Icon => _ready["/Icon"];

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
