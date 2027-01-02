using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>
    /// Before fights that follow by themselves: this stage again or on to the next ones, how many, what they cost and what makes them stop. Prepare
    /// opens it, and so does the page after a win.
    /// </summary>
    public sealed class ByItselfPopUp : MenuPopUp
    {
        /// <summary>0: no limit.</summary>
        public static readonly int[] Choices = { 3, 5, 10, 0 };

        private readonly string _stage;
        private readonly string? _next;
        private readonly Action<string, bool, int> _go;

        /// <summary>The price that stands there.</summary>
        private int _said;

        /// <param name="stage">The one to repeat.</param>
        /// <param name="next">Where "on to the next" begins. Null: there is no way on from here.</param>
        /// <param name="go">Gets the first stage, whether it goes on from there, and how many.</param>
        public ByItselfPopUp(string stage, string? next, Action<string, bool, int> go) => (_stage, _next, _go) = (stage, next, go);

        private QuestPlaces.Choice Choice => QuestPlaces.ChoiceOf(Desk);
        private bool IsNext => Choice.Next && _next != null;
        private string First => IsNext ? _next! : _stage;

        public override string? Target => IsNext + " " + Choice.Many;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 620, 960, 1140, e => e.Text = words.Text(TextIds.KeepGoing));
            yield return Make.Text("About", "middle", 110, 746, 860, 96, words.Text(TextIds.KeepAbout), "body", "center", true);
            yield return Make.Part("Go/again", "tab", "middle", 110, 852, 420, 112, e => (e.Text, e.State) = (words.Text(TextIds.KeepAgain), IsNext ? State.Normal : State.Selected));
            yield return Make.Part("Go/next", "tab", "middle", 550, 852, 420, 112, e =>
                (e.Text, e.State) = (words.Text(_next == null ? TextIds.KeepNoNext : TextIds.KeepNext), _next == null ? State.Disabled : IsNext ? State.Selected : State.Normal));
            var way = ByItself.Way(Desk, First, IsNext, Choice.Many);
            var (first, last) = (Stages.Name(Desk, First), way.Count == 0 ? "" : Stages.Name(Desk, way[way.Count - 1].Id));
            var text = first == last ? first : words.Text(TextIds.KeepWay, ("first", first), ("last", last));
            var two = text.Length > 50; // the names of two Hard ones are longer than a line
            if (two) text = words.Text(TextIds.KeepWayLong, ("first", first), ("last", last));
            yield return Make.Text("Way", "middle", 110, two ? 976 : 984, 860, two ? 84 : 56, text, "label", "center", two);
            yield return Make.Text("Many", "middle", 110, 1060, 860, 56, words.Text(TextIds.KeepMany), "section", "center");
            for (var i = 0; i < Choices.Length; i++)
            {
                var many = Choices[i];
                yield return Make.Part("Many/" + many, "tab", "middle", 110 + 220 * i, 1134, 200, 104, e =>
                    (e.Means, e.Text, e.State) = (many.ToString(), many == 0 ? words.Text(TextIds.KeepNoLimit) : words.Text(TextIds.KeepTimes, ("count", many)), many == Choice.Many ? State.Selected : State.Normal));
            }
            // Without a limit one stage has no sum, only a price for each time.
            var each = !IsNext && Choice.Many == 0;
            var costs = way.Select(s => Stages.Cost(Desk, s)).ToArray();
            var held = Desk.Player.EnergyAt(Desk.Now).Points;
            var cost = _said = costs.Sum();
            foreach (var e in Row("Price", 1262, words.Text(each ? TextIds.KeepCostEach : TextIds.KeepCost), cost, "number")) yield return e;
            foreach (var e in Row("Held", 1324, words.Text(TextIds.KeepHeld), held, cost > held ? "low" : "number")) yield return e;
            if (cost <= held && !each) foreach (var e in Row("Left", 1386, words.Text(TextIds.KeepLeft), held - cost, "number")) yield return e;
            var enough = each ? cost == 0 ? 0 : held / cost : Enough(costs, held);
            if (each && cost > 0 || cost > held) yield return Make.Text("Enough", "middle", 110, 1394, 860, 48, words.Text(TextIds.KeepEnough, ("count", enough)), cost > held ? "low" : "label", "center");
            yield return Make.Text("Stops", "middle", 110, 1462, 860, 96, words.Text(TextIds.KeepStops), "quiet", "center", true);
            yield return Make.Part("Close", "second-button", "middle", 110, 1586, 410, 130, e => e.Text = words.Text(TextIds.Cancel));
            yield return Make.Part("Start", "main-button", "middle", 560, 1586, 410, 130, e => e.Text = words.Text(TextIds.KeepStart));
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Go/again" || id == "Go/next") Choice.Next = id == "Go/next";
            else if (id.StartsWith("Many/", StringComparison.Ordinal)) Choice.Many = int.Parse(id.Substring(5));
            else if (id == "Start" && Price() == _said) // another one is shown first, and he taps again
            {
                Desk.Close(this);
                _go(First, IsNext, Choice.Many);
            }
            Show();
        }

        /// <summary>The free week can end while the sheet stands there.</summary>
        public override void Tick(float milliseconds)
        {
            if (Price() != _said) Show();
        }

        private int Price() => ByItself.Way(Desk, First, IsNext, Choice.Many).Sum(s => Stages.Cost(Desk, s));

        private static IEnumerable<Element> Row(string id, float y, string text, int number, string role)
        {
            yield return Make.Part(id + "/Strip", "art", "middle", 110, y, 860, 58, e => (e.Art, e.Tint) = ("band", "shade"));
            if (id == "Price") yield return Make.Part(id + "/Sign", "art", "middle", 180, y + 5, 48, 48, e => (e.Art, e.Tint) = ("icon_energy", "energy"));
            yield return Make.Text(id + "/Word", "middle", 240, y, 410, 58, text);
            yield return Make.Text(id, "middle", 660, y, 230, 58, Written.Number(number), role, "right");
        }

        private static int Enough(int[] costs, int held)
        {
            var many = 0;
            foreach (var cost in costs)
            {
                if ((held -= cost) < 0) break;
                many++;
            }
            return many;
        }
    }
}
