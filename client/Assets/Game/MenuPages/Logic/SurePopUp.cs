using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>
    /// The question before something that cannot be taken back. Its yes is red, stands at the left and does not answer in the first
    /// moment, so a second tap that was meant for the button below never says yes.
    /// </summary>
    public sealed class SurePopUp : MenuPopUp
    {
        /// <summary>Longer than two fast taps, shorter than reading the question.</summary>
        public const float Rest = 800;

        private readonly string _title, _text, _yes;
        private readonly Action _go;
        private float _since;

        /// <summary>About the name of another player: it stays right, whatever the page below does.</summary>
        public bool OfAReport { get; set; }

        public SurePopUp(string title, string text, string yes, Action go) => (_title, _text, _yes, _go) = (title, text, yes, go);

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("Box", "pop-up", "middle", 60, 740, 960, 780, e => (e.Text, e.Text2) = (_title, _text));
            yield return Make.Part("Sure", "danger-button", "middle", 110, 1350, 410, 130, e =>
            {
                e.Text = _yes;
                if (_since < Rest) e.State = State.Disabled;
            });
            yield return Make.Part("Close", "second-button", "middle", 560, 1350, 410, 130, e => e.Text = Desk.Words.Text(TextIds.No));
        }

        public override void Tick(float milliseconds)
        {
            if (_since >= Rest) return;
            _since += milliseconds;
            if (_since >= Rest) Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Sure" && _since < Rest) return;
            if (id != "Sure" && id != "Close") return;
            Desk.Close(this);
            if (id == "Sure") _go();
        }
    }
}
