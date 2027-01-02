using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>All teams of the player: the one on the screen goes under another number, or another one comes here.</summary>
    public sealed class TeamsPopUp : MenuPopUp
    {
        private readonly int _now;
        private readonly Action<int> _save, _load;

        public TeamsPopUp(int now, Action<int> save, Action<int> load) => (_now, _save, _load) = (now, save, load);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
            yield return Make.Part("Tab", "tab", "top", 50, 398, 420, 96, e => (e.Text, e.State) = (words.Text(TextIds.SaveTitle), State.Selected));
            var y = 512f;
            for (var number = 1; number <= (Desk.Config.Box?.Teams ?? 1); number++)
            {
                if (number == _now) continue;
                var n = number;
                var team = UnitsPage.TeamOf(Desk, n);
                var whose = string.Join(" ", team.Select(u => u?.Id.ToString() ?? "free"));
                // An empty one is a line and no box: what is there stands out, and more of them fit.
                var empty = team.All(u => u == null);
                var high = empty ? 140f : 234;
                yield return Make.Part("Row/" + n, "list-row", "list", 48, y, 984, high, e => (e.Form, e.Text) = ("button", ""));
                yield return Make.Text("Row/" + n + "/Name", "list", 76, empty ? y + 46 : y + 8, 200, 48, words.Text(TextIds.Team, ("number", n)), "label");
                if (empty) yield return Make.Text("Row/" + n + "/Empty", "list", 290, y + 46, 480, 48, words.Text(TextIds.NoneYet), "quiet");
                for (var i = 0; i < team.Length; i++)
                {
                    if (!(team[i] is { } unit)) continue;
                    var at = i;
                    yield return Make.Part("Row/" + n + "/Face " + i, "art", "list", 76 + 128 * i, y + 78, 116, 116, e => e.Art = Things.Face(unit.Unit));
                    yield return Make.Part("Row/" + n + "/Element " + i, "element-badge", "list", 72 + 128 * at, y + 70, 44, 44, e => e.Icon = Things.ElementOf(Desk.Config, unit.Unit));
                }
                // The last button of a row stands at its right edge, Save of an empty one where Load stands in the others.
                yield return Make.Part("Save/" + n, "second-button", "list", empty ? 816 : 604, y + (empty ? 8 : 60), 200, 124, e => (e.Means, e.Text) = (whose, words.Text(TextIds.Save)));
                if (!empty) yield return Make.Part("Load/" + n, "main-button", "list", 816, y + 60, 200, 124, e => (e.Means, e.Text) = (whose, words.Text(TextIds.Load)));
                y += high + 12;
            }
            yield return Make.Room("Teams/End", Placing.List, y, 10);
            yield return Make.Room("Foot", "bottom", 1890);
            yield return Make.Part("Close", "second-button", "bottom", 330, 1896, 420, 124, e => e.Text = words.Text(TextIds.Shut));
        }

        public override void Tapped(string id)
        {
            var step = id.Split('/');
            if (step[0] != "Close" && step[0] != "Save" && step[0] != "Load") return;
            Desk.Close(this);
            if (step[0] == "Save") _save(int.Parse(step[1]));
            if (step[0] == "Load") _load(int.Parse(step[1]));
        }
    }
}
