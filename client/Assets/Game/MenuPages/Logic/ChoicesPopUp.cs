using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>Somebody or something out of a list, and what can be done with it, below each other.</summary>
    internal sealed class ChoicesPopUp : MenuPopUp
    {
        private readonly string _title, _text;
        private readonly (string Id, string Word, string Part, Action Go)[] _choices;

        /// <summary>The title is what a player is called.</summary>
        public bool OfAPlayer { get; set; }

        /// <param name="choices">Part: second-button, main-button or danger-button. At most four.</param>
        public ChoicesPopUp(string title, string text, params (string Id, string Word, string Part, Action Go)[] choices) => (_title, _text, _choices) = (title, text, choices);

        public override IEnumerable<Element> Parts()
        {
            // Up to 200 signs of a guild. So few in a line that capitals fit too, or the last line would run into the buttons.
            var words = Math.Max(160, 48 * (_text.Length / 36 + 1));
            var high = 310 + words + 150 * _choices.Length;
            var top = 1140 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => (e.Text, e.Role) = (_title, OfAPlayer ? PlayerNames.Role(Desk.Look, _title, 808, "numberBig", "number") : null));
            yield return Make.Text("Words", "middle", 110, top + 140, 860, words, _text, "body", "center", true);
            for (var i = 0; i < _choices.Length; i++)
            {
                var choice = _choices[i];
                yield return Make.Part(choice.Id, choice.Part, "middle", 190, top + 150 + words + 150 * i, 700, 130, e => e.Text = choice.Word);
            }
            yield return Make.Part("Close", "second-button", "middle", 330, top + high - 150, 420, 126, e => e.Text = Desk.Words.Text(Menu.TextIds.Close));
        }

        public override void Tapped(string id)
        {
            if (id == "Close")
            {
                Desk.Close(this);
                return;
            }
            if (!(_choices.FirstOrDefault(c => c.Id == id).Go is { } go)) return;
            Desk.Close(this);
            go();
        }
    }

    /// <summary>A code to type. It stays open until the server has taken it, so nobody types it twice for one mistake.</summary>
    internal sealed class CodePopUp : MenuPopUp
    {
        private readonly string _title, _text;
        private readonly Action<string, CodePopUp> _send;
        private readonly Field _code = new Field(24, TypingKind.Code);

        public CodePopUp(string title, string text, Action<string, CodePopUp> send) => (_title, _text, _send) = (title, text, send);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 740, 960, 800, e => (e.Text, e.Text2) = (_title, _text));
            yield return Make.Part("Code", "list-row", "middle", 104, 1130, 872, 150, e => (e.Icon, e.Text, e.Text2) = ("search", _code.Text == "" ? words.Text(TextIds.CodeEmpty) : _code.Text, words.Text(TextIds.CodeWord)));
            yield return Make.Part("Close", "second-button", "middle", 110, 1370, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Send", "main-button", "middle", 560, 1370, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Send);
                if (_code.Text.Trim() == "") e.Tint = "off";
            });
        }

        public override void Tick(float milliseconds)
        {
            if (_code.Tick()) Show();
        }

        public override void Left() => _code.End();

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Code" || id == "Send" && _code.Text.Trim() == "") _code.Begin(Desk.Words.Text(TextIds.CodeWord));
            else if (id == "Send") _send(_code.Text.Trim(), this);
        }
    }
}
