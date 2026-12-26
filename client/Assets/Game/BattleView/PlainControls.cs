using System;
using Game.Sim;
using Game.Strings;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.BattleView
{
    /// <summary>Wave, speed and pause at the top, and one box under the field for pause and end. A stand-in until T-021.</summary>
    internal sealed class PlainControls
    {
        // 132 high, that is 44 points on a phone 360 points wide.
        private const float Tall = 132, Edge = 32;

        private static readonly Color Night = new Color32(16, 20, 34, 255), Slate = new Color32(32, 40, 64, 255), Line = new Color32(84, 100, 146, 255);
        private static readonly Color Gold = new Color32(240, 200, 112, 255), Bright = new Color32(244, 246, 252, 255);

        private readonly StringTable _texts;
        private readonly Label _wave, _title;
        private readonly Button _speed, _pause, _main;
        private readonly VisualElement _top, _box;
        private (int Wave, int Speed, bool Held, BattleOutcome Outcome) _shown = (-1, 0, false, BattleOutcome.Running);
        private readonly Action _goOn, _again;
        private Action? _press;

        public PlainControls(StringTable texts, Action nextSpeed, Action pause, Action goOn, Action again, Action leave)
        {
            _texts = texts;
            _goOn = goOn;
            _again = again;
            Root = new VisualElement { name = "battle", pickingMode = PickingMode.Ignore };
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;

            _top = new VisualElement { name = "top", pickingMode = PickingMode.Ignore };
            _top.style.flexDirection = FlexDirection.Row;
            _top.style.alignItems = Align.Center;
            _top.style.paddingLeft = _top.style.paddingRight = _top.style.paddingTop = 14;
            _wave = Words("wave", 40);
            _wave.style.flexGrow = 1;
            _wave.style.unityTextAlign = TextAnchor.MiddleLeft;
            _speed = Press("speed", nextSpeed, false);
            _speed.style.marginRight = 16;
            _pause = Press("pause", pause, false);
            _pause.text = texts.Text(TextIds.Pause);
            foreach (var part in new VisualElement[] { _wave, _speed, _pause }) _top.Add(part);

            _box = new VisualElement { name = "box", pickingMode = PickingMode.Ignore };
            _box.style.position = Position.Absolute;
            _box.style.left = _box.style.right = Edge;
            _title = Words("title", 72);
            _title.style.marginBottom = 24;
            _main = Press("main", () => _press?.Invoke(), true);
            _main.style.marginBottom = 24;
            var back = Press("leave", leave, false);
            back.text = texts.Text(TextIds.Leave);
            foreach (var part in new VisualElement[] { _title, _main, back }) _box.Add(part);

            Root.Add(_top);
            Root.Add(_box);
            Visible(_top, false);
            Say(TextIds.Loading, null, null);
        }

        public VisualElement Root { get; }

        /// <summary>The box goes right under the field, where the cards come later. Counted from the top of the safe area.</summary>
        public void Fit(float underField) => _box.style.top = underField + Edge;

        public void CannotStart()
        {
            Visible(_top, false);
            Say(TextIds.CannotStart, null, null);
        }

        public void Show(Fight fight)
        {
            var now = (fight.State.Wave, fight.Clock.Speed, (fight.Clock.Holds & Hold.Player) != 0, fight.State.Outcome);
            if (now == _shown) return;
            _shown = now;
            Visible(_top, true);
            Visible(_speed, !fight.IsOver);
            Visible(_pause, !fight.IsOver);
            _wave.text = _texts.Text(TextIds.Wave, ("wave", fight.State.Wave + 1), ("waves", fight.State.WaveCount));
            _speed.text = _texts.Text(TextIds.Speed, ("speed", fight.Clock.Speed));
            if (fight.IsOver) Say(fight.State.Outcome == BattleOutcome.Victory ? TextIds.Victory : TextIds.Defeat, TextIds.Again, _again);
            else if (now.Item3) Say(TextIds.Paused, TextIds.GoOn, _goOn);
            else Visible(_box, false);
        }

        private void Say(string title, string? button, Action? press)
        {
            Visible(_box, true);
            _title.text = _texts.Text(title);
            _press = press;
            Visible(_main, button != null);
            if (button != null) _main.text = _texts.Text(button);
        }

        /// <summary>Also for the one button on Home.</summary>
        internal static Button Press(string name, Action pressed, bool main)
        {
            var button = new Button(pressed) { name = name };
            var style = button.style;
            style.height = Tall;
            style.minWidth = 220;
            style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0;
            style.fontSize = 40;
            style.unityFontStyleAndWeight = FontStyle.Bold;
            style.color = main ? Night : Bright;
            style.backgroundColor = main ? Gold : Slate;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 3;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = main ? Gold : Line;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 20;
            return button;
        }

        private static Label Words(string name, float size)
        {
            var words = new Label { name = name, pickingMode = PickingMode.Ignore };
            words.style.fontSize = size;
            words.style.color = Bright;
            words.style.whiteSpace = WhiteSpace.Normal;
            words.style.unityTextAlign = TextAnchor.MiddleCenter;
            words.style.unityFontStyleAndWeight = FontStyle.Bold;
            return words;
        }

        private static void Visible(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
