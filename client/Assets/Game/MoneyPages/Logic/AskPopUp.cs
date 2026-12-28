using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.MoneyPages
{
    /// <summary>
    /// Words of any length, as high as they are, with one button that does something and one that closes. Its yes does not answer in the first
    /// moment, so a second tap that was meant for the page below never says yes.
    /// </summary>
    internal sealed class AskPopUp : MenuPopUp
    {
        public const float Rest = 800;

        private readonly string _title, _text;
        private readonly string? _yes;
        private readonly Action? _go;
        private float _since;

        /// <param name="yes">Null: it only says something.</param>
        public AskPopUp(string title, string text, string? yes = null, Action? go = null) => (_title, _text, _yes, _go) = (title, text, yes, go);

        public override IEnumerable<Element> Parts()
        {
            var words = Said.High(Desk, _text, 840);
            var high = words + 380;
            var top = 1140 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = _title);
            foreach (var e in Said.Paragraphs(Desk, "Words", "middle", top + 156, 840, _text, "center")) yield return e;
            if (_yes != null)
                yield return Make.Part("Yes", "main-button", "middle", 560, top + high - 176, 410, 130, e =>
                {
                    e.Text = _yes;
                    if (_since < Rest) e.State = State.Disabled;
                });
            yield return Make.Part("Close", "second-button", "middle", _yes == null ? 330 : 110, top + high - 176, _yes == null ? 420 : 410, 130, e => e.Text = Desk.Words.Text(Menu.TextIds.Close));
        }

        public override void Tick(float milliseconds)
        {
            if (_since >= Rest) return;
            _since += milliseconds;
            if (_since >= Rest) Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Yes" && _since < Rest || id != "Yes" && id != "Close") return;
            Desk.Close(this);
            if (id == "Yes") _go?.Invoke();
        }
    }
}
