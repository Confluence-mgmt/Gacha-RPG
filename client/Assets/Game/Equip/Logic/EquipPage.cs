using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Equip
{
    /// <summary>The tab Equip: built as the tab of the units, so that everything is where one looks for it. The recording never opens it.</summary>
    public sealed class EquipPage : MenuPage
    {
        public override bool HasBack => false;
        public override string? Title => Desk.Words.Text(TextIds.Title);

        /// <summary>The first team that has somebody.</summary>
        private int Team => Desk.Player.Box.Teams.Where(t => t.Units.Any(u => u != 0)).Select(t => t.Number).DefaultIfEmpty(1).Min();

        public override IEnumerable<Element> Parts()
        {
            var team = UnitsPage.TeamOf(Desk, Team);
            yield return Make.Text("Team", "top", 25, 494, 600, 44, Desk.Words.Text(Units.TextIds.Team, ("number", Team)), "label");
            for (var i = 0; i < team.Length; i++)
                if (team[i] != null || !Desk.Player.Loaded) yield return UnitsPage.Member(Desk, "Member/" + i, team[i], i == 0, 556, 362, null);
            yield return Button(UnitPlaces.Columns, 387, 1201, 306, 291, TextIds.Wear, null, "shield", "round");
            yield return Button(EquipPlaces.Enhance, 36, 1499, 491, 177, TextIds.Enhance, TextIds.EnhanceLine, "up");
            yield return Button(EquipPlaces.Break, 558, 1499, 486, 177, TextIds.Break, TextIds.BreakLine, "summon");
            yield return Button(EquipPlaces.List, 36, 1705, 491, 176, TextIds.List, null, "equip");
            if (MenuPlaces.Find("Items") != null) yield return Button("Items", 40, 1912, 277, 108, TextIds.Items, null, null);
            yield return Button(EquipPlaces.Sell, 761, 1912, 277, 108, TextIds.Sell, null, null);
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith("Member/", System.StringComparison.Ordinal) || id == UnitPlaces.Columns) Desk.Go(UnitPlaces.Columns, Team);
            else Desk.Go(id);
        }

        private Element Button(string place, float x, float y, float width, float height, string text, string? line, string? icon, string form = "") =>
            Make.Part(place, "second-button", "bottom", x, y, width, height, e =>
            {
                (e.Form, e.Text, e.Text2, e.Icon) = (form, Desk.Words.Text(text), line == null ? null : Desk.Words.Text(line), icon);
                if (MenuPlaces.Find(place) is { } to) Desk.Sign(e, to);
            });
    }
}
