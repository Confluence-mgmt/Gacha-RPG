using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.FirstSession
{
    /// <summary>After the three battles that he led by hand, and before Home: from now on his heroes can also fight by themselves. Once.</summary>
    internal sealed class AutoView : StepView
    {
        protected override bool HasGo => true;

        private string[] Team => Desk.Player.Box.Teams.OrderBy(t => t.Number).Select(t => t.Units.Where(u => u != 0 && Desk.Player.Unit(u) != null).Select(u => Desk.Player.Unit(u)!.Unit).ToArray()).FirstOrDefault(t => t.Length > 0) ?? new string[0];

        public override IEnumerable<Element> Parts()
        {
            foreach (var e in Head(Text(TextIds.AutoTitle), null)) yield return e;
            yield return Picture("Stone", "portal_floor", "bottom", 540, 1270, 1060, 365);
            var team = Team.Take(4).ToArray();
            var row = Stand.Row(team, 540, 1280, 1040);
            for (var i = 0; i < team.Length; i++)
            {
                var (unit, (x, y, wide, high)) = (team[i], row[i]);
                yield return Make.Part("Member/" + (i + 1), "art", "bottom", x, y, wide, high, e => e.Art = Things.Fighter(unit));
            }
            yield return Make.Part("Panel", "panel", "bottom", 60, 1470, 960, 330);
            // The button as he knows it from the fight, with its tick. It only shows.
            yield return Make.Part("Button", "name-plate", "bottom", 96, 1570, 250, 130);
            yield return Picture("Button/Sign", "icon_auto", "bottom", 156, 1635, 64, 64, "sign");
            yield return Make.Text("Button/Word", "bottom", 196, 1595, 140, 80, Text(TextIds.AutoButton), "section", "center");
            yield return Picture("Button/On", "icon_tick", "bottom", 334, 1580, 52, 52, "chosen");
            yield return Make.Text("Says", "bottom", 386, 1500, 600, 270, Text(TextIds.AutoLine), "section", "left", true);
            foreach (var e in Go(Text(TextIds.GoOn))) yield return e;
        }

        public override void Tapped(string id)
        {
            if (id != "Go") return;
            QuestPlaces.ChoiceOf(Desk).Auto = true;
            Page.Mine.HasReadAuto(); // with the next picture the page leads to Home
        }
    }
}
