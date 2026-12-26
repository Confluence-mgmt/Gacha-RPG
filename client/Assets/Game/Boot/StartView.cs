using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Boot
{
    /// <summary>Draws a StartPage: the name of the game, and below it one quiet line or a box with buttons. A stand-in until T-039.</summary>
    internal sealed class StartView
    {
        public const string Name = "start";

        private readonly Label _title;
        private readonly Label _status;
        private readonly VisualElement _box;
        private readonly Label _boxTitle;
        private readonly Label _body;
        private readonly Button _retry;
        private readonly Button _startNew;
        private readonly Button _update;
        private readonly Button _giveUp;

        public StartView(Action retry, Action startNew, Action update, Action giveUp)
        {
            Root = Looks.Screen(Name);
            _title = Looks.Line("title", 92, Looks.Gold, bold: true);
            _title.style.marginBottom = 120;
            _status = Looks.Line("status", 44, Looks.Quiet);
            _box = Looks.Panel("box");
            _boxTitle = Looks.Line("box-title", 60, Looks.Bright, bold: true);
            _boxTitle.style.marginBottom = 32;
            _body = Looks.Line("body", 42, Looks.Quiet);
            _body.style.marginBottom = 24;
            _retry = Looks.Press("retry", retry, main: true);
            _update = Looks.Press("update", update, main: true);
            _startNew = Looks.Press("start-new", startNew, main: false);
            _giveUp = Looks.Press("give-up", giveUp, main: false);
            foreach (var part in new VisualElement[] { _boxTitle, _body, _update, _retry, _startNew, _giveUp }) _box.Add(part);
            foreach (var part in new VisualElement[] { _title, _status, _box }) Root.Add(part);
        }

        public VisualElement Root { get; }

        public void Show(string title, StartPage page)
        {
            Looks.Set(_title, title);
            Looks.Set(_status, page.Status);
            Looks.Show(_box, page.Title != null);
            Looks.Set(_boxTitle, page.Title);
            Looks.Set(_body, page.Body);
            Looks.Set(_retry, page.Retry);
            Looks.Set(_startNew, page.StartNew);
            Looks.Set(_update, page.Update);
            Looks.Set(_giveUp, page.GiveUp);
        }
    }

    /// <summary>The stand-in for Home: a bar at the top with the rank, and the server's time in the middle.</summary>
    internal sealed class HomeView
    {
        public const string Name = "home";

        private readonly Label _rank;
        private readonly Label _time;

        public HomeView()
        {
            Root = Looks.Screen(Name);
            Root.style.justifyContent = Justify.SpaceBetween;
            var bar = Looks.Panel("bar");
            _rank = Looks.Line("rank", 56, Looks.Gold, bold: true);
            _rank.style.unityTextAlign = TextAnchor.MiddleLeft;
            bar.Add(_rank);
            var middle = Looks.Panel("middle");
            _time = Looks.Line("time", 44, Looks.Bright);
            middle.Add(_time);
            Root.Add(bar);
            Root.Add(middle);
            Root.Add(new VisualElement()); // keeps the panel in the middle
        }

        public VisualElement Root { get; }

        public void Show(string rank, string time)
        {
            Looks.Set(_rank, rank);
            Looks.Set(_time, time);
        }
    }

    /// <summary>The few colours and sizes of the stand-ins, for a canvas 1080 wide. The real ones come from T-025 and T-039.</summary>
    internal static class Looks
    {
        public static readonly Color Night = new Color32(16, 20, 34, 255);
        public static readonly Color Slate = new Color32(32, 40, 64, 255);
        public static readonly Color Edge = new Color32(84, 100, 146, 255);
        public static readonly Color Gold = new Color32(240, 200, 112, 255);
        public static readonly Color Bright = new Color32(244, 246, 252, 255);
        public static readonly Color Quiet = new Color32(186, 194, 216, 255);

        public static VisualElement Screen(string name)
        {
            var screen = new VisualElement { name = name };
            screen.style.flexGrow = 1;
            screen.style.justifyContent = Justify.Center;
            screen.style.paddingLeft = screen.style.paddingRight = 48;
            screen.style.paddingTop = screen.style.paddingBottom = 32;
            return screen;
        }

        public static VisualElement Panel(string name)
        {
            var panel = new VisualElement { name = name };
            panel.style.backgroundColor = Slate;
            panel.style.paddingLeft = panel.style.paddingRight = 48;
            panel.style.paddingTop = panel.style.paddingBottom = 40;
            Frame(panel, Edge);
            return panel;
        }

        public static Label Line(string name, float size, Color color, bool bold = false)
        {
            var line = new Label { name = name };
            line.style.fontSize = size;
            line.style.color = color;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            return line;
        }

        /// <summary>132 high, that is 44 points on a phone 360 points wide: a finger hits it.</summary>
        public static Button Press(string name, Action pressed, bool main)
        {
            var button = new Button(pressed) { name = name };
            button.style.minHeight = 132;
            button.style.marginTop = 24;
            button.style.marginLeft = button.style.marginRight = 0;
            button.style.fontSize = 48;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.whiteSpace = WhiteSpace.Normal;
            button.style.color = main ? Night : Bright;
            button.style.backgroundColor = main ? Gold : Slate;
            Frame(button, main ? Gold : Edge);
            return button;
        }

        /// <summary>Null hides it.</summary>
        public static void Set(TextElement element, string? text)
        {
            element.text = text ?? "";
            Show(element, text != null);
        }

        public static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private static void Frame(VisualElement element, Color color)
        {
            var style = element.style;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 3;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = color;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 20;
        }
    }
}
