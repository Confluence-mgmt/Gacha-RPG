using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>A few words of which one is chosen, such as the order of a list. A tap chooses it and closes.</summary>
    public sealed class ChoicePopUp : MenuPopUp
    {
        private readonly string _title;
        private readonly string[] _choices;
        private readonly int _now;
        private readonly Action<int> _chosen;

        public ChoicePopUp(string title, string[] choices, int now, Action<int> chosen) => (_title, _choices, _now, _chosen) = (title, choices, now, chosen);

        public override IEnumerable<Element> Parts()
        {
            var high = 350 + 148 * _choices.Length;
            var top = 1190 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = Desk.Words.Text(_title));
            for (var i = 0; i < _choices.Length; i++)
            {
                var (word, chosen) = (_choices[i], i == _now);
                yield return Make.Part("Choice/" + i, "tab", "middle", 160, top + 150 + 148 * i, 760, 124, e => (e.Means, e.Text, e.State) = (word, word, chosen ? State.Selected : State.Normal));
            }
            yield return Make.Part("Close", "second-button", "middle", 330, top + high - 165, 420, 130, e => e.Text = Desk.Words.Text(TextIds.Shut));
        }

        public override void Tapped(string id)
        {
            Desk.Close(this);
            if (id.StartsWith("Choice/", StringComparison.Ordinal)) _chosen(int.Parse(id.Substring(7)));
        }
    }
}
