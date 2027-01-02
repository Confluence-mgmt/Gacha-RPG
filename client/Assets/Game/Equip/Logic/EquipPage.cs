using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Equip
{
    /// <summary>The tab Equip: built as the tab of the units, so that everything is where one looks for it. The recording never opens it.</summary>
    public sealed class EquipPage : MenuPage
    {
        public override bool HasScene => true;

        public override bool HasBack => false;
        public override string? Title => Desk.Words.Text(TextIds.Title);

        /// <summary>The first team that has somebody.</summary>
        private int Team => Desk.Player.Box.Teams.Where(t => t.Units.Any(u => u != 0)).Select(t => t.Number).DefaultIfEmpty(1).Min();

        private readonly TeamPower _power = new TeamPower();
        private readonly TeamLife _life = new TeamLife();

        public override async Task LoadAsync()
        {
            if (!Desk.Player.Loaded) return;
            try { await _power.AskAsync(Desk, UnitsPage.TeamOf(Desk, Team)); }
            finally { Show(); }
        }

        public override IEnumerable<Element> Parts()
        {
            var team = UnitsPage.TeamOf(Desk, Team);
            var strip = TeamStrip.OverConsole;
            foreach (var e in strip.Ground(Desk, team, _life)) yield return e;
            yield return TeamPower.Name(Desk, Team);
            foreach (var e in _power.Parts(Desk, team)) yield return e;
            for (var i = 0; i < team.Length; i++) yield return strip.Member(Desk, "Member/" + i, team, null, _life);
            yield return TeamStrip.Console();
            yield return Button(UnitPlaces.Columns, 387, 1201, 306, 291, TextIds.Wear, null, "shield", null, "round");
            yield return Button(EquipPlaces.Enhance, 36, 1499, 491, 177, TextIds.Enhance, TextIds.EnhanceLine, "up", TeamStrip.Main);
            yield return Button(EquipPlaces.Break, 558, 1499, 486, 177, TextIds.Break, TextIds.BreakLine, "limit", TeamStrip.Main);
            yield return Button(EquipPlaces.List, 36, 1705, 1008, 176, TextIds.List, null, "equip");
            if (MenuPlaces.Find("Items") != null) yield return Button("Items", 40, 1912, 277, 108, TextIds.Items, null, null, TeamStrip.Quiet);
            yield return Button(EquipPlaces.Sell, 401, 1912, 277, 108, TextIds.Sell, null, null, TeamStrip.Quiet);
        }

        public override void Tick(float milliseconds)
        {
            if (!_life.Tick(milliseconds)) return;
            foreach (var e in TeamStrip.OverConsole.Living(Desk, _life, "Member/", UnitsPage.TeamOf(Desk, Team), null)) Change(e);
        }

        public override void Tapped(string id)
        {
            if (TeamPower.Tapped(Desk, id)) return;
            if (id.StartsWith("Member/", System.StringComparison.Ordinal) || id == UnitPlaces.Columns) Desk.Go(UnitPlaces.Columns, Team);
            else Desk.Go(id);
        }

        private Element Button(string place, float x, float y, float width, float height, string text, string? line, string? icon, string? tint = TeamStrip.Plain, string form = "") =>
            Make.Part(place, "second-button", "bottom", x, y, width, height, e =>
            {
                (e.Form, e.Tint, e.Text, e.Text2, e.Icon) = (form, tint, Desk.Words.Text(text), line == null ? null : Desk.Words.Text(line), icon);
                if (MenuPlaces.Find(place) is { } to) Desk.Sign(e, to);
            });
    }
}
