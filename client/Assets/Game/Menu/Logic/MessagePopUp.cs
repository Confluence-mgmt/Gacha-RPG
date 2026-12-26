using System;
using System.Collections.Generic;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>A few words and one or two buttons: why something does not work now, or a question.</summary>
    public sealed class MessagePopUp : MenuPopUp
    {
        private readonly string _title, _text;
        private readonly string? _yes, _no;
        private readonly Action? _go;

        /// <param name="yes">The orange button, which does go. Null: only the other one.</param>
        /// <param name="no">Closes it. Null: there is no way round it.</param>
        public MessagePopUp(string title, string text, string? no, string? yes = null, Action? go = null)
        {
            if (yes == null && no == null) throw new ArgumentException("nobody could close it");
            (_title, _text, _no, _yes, _go) = (title, text, no, yes, go);
        }

        public string Says => _text;

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("Box", "pop-up", "middle", 60, 800, 960, 640, e => (e.Text, e.Text2) = (_title, _text));
            var both = _yes != null && _no != null;
            if (_no != null) yield return Make.Part("Close", "second-button", "middle", both ? 110 : 330, 1270, both ? 410 : 420, 130, e => e.Text = _no);
            if (_yes != null) yield return Make.Part("Yes", "main-button", "middle", both ? 560 : 330, 1270, both ? 410 : 420, 130, e => e.Text = _yes);
        }

        public override void Tapped(string id)
        {
            if (id != "Close" && id != "Yes") return;
            Desk.Close(this);
            if (id == "Yes") _go?.Invoke();
        }
    }
}
