using System;
using System.Collections.Generic;
using System.Linq;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>A few words and one or two buttons: why something does not work now, or a question.</summary>
    public sealed class MessagePopUp : MenuPopUp
    {
        private readonly string _title, _text;
        private readonly string? _yes, _no;
        private readonly Action? _back;
        private Action? _go;

        /// <param name="yes">The orange button, which does go. Null: only the other one.</param>
        /// <param name="no">Closes it. Null: there is no way round it.</param>
        /// <param name="back">What the button that closes it does besides. Null: nothing.</param>
        public MessagePopUp(string title, string text, string? no, string? yes = null, Action? go = null, Action? back = null)
        {
            if (yes == null && no == null) throw new ArgumentException("nobody could close it");
            (_title, _text, _no, _yes, _go, _back) = (title, text, no, yes, go, back);
        }

        public string Says => _text;

        /// <summary>The way out is as its maker said: when nobody knows whether something was paid, there is none.</summary>
        public override bool HasClose => _no != null;

        /// <summary>About something that was to change. It comes before those that wait: what it brings must not be lost.</summary>
        internal bool OfAChange { get; set; }

        /// <summary>About the name of another player that was reported. Nothing is lost when a page closes it.</summary>
        public bool OfAReport { get; set; }

        /// <summary>About a question that got no good answer.</summary>
        internal bool OfAQuestion { get; set; }

        /// <summary>It only says something, or asks again. False: its button does what the player wants, perhaps for a price that is old by now.</summary>
        internal bool Stays => _yes == null || OfAChange || OfAQuestion;

        /// <summary>
        /// True: this one says it already, so the other one need not come. Two questions that failed in the same way are one
        /// message, and its Retry asks both again.
        /// </summary>
        internal bool Covers(MessagePopUp other)
        {
            if ((_title, _text, _yes, _no) != (other._title, other._text, other._yes, other._no)) return false;
            if (OfAQuestion && other.OfAQuestion) _go += other._go;
            else if (_yes != null) return false; // what its button does may be something else
            return true;
        }

        private const float Middle = 1120, Least = 440, WordsFrom = 148, Line = 50;

        /// <summary>Rather one too many than one too few: a line holds some fifty letters, and a word that does not fit goes to the next one.</summary>
        private static int Lines(string text) => text.Split('\n').Sum(part => 1 + part.Length / 44);

        public override IEnumerable<Element> Parts()
        {
            // As high as its words: title, lines, buttons.
            var high = Math.Max(Least, WordsFrom + Line * Lines(_text) + 210);
            float top = Middle - high / 2, foot = top + high - 170;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => (e.Text, e.Text2) = (_title, _text));
            var both = _yes != null && _no != null;
            if (_no != null) yield return Make.Part("Close", "second-button", "middle", both ? 110 : 330, foot, both ? 410 : 420, 130, e => e.Text = _no);
            if (_yes != null) yield return Make.Part("Yes", "main-button", "middle", both ? 560 : 330, foot, both ? 410 : 420, 130, e => e.Text = _yes);
        }

        public override void Tapped(string id)
        {
            if (id != "Close" && id != "Yes") return;
            Desk.Close(this);
            (id == "Yes" ? _go : _back)?.Invoke();
        }
    }
}
