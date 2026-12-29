using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>
    /// The tab Units: one team of four at the top, a finger turns to the next one, and below it all that units are for. A change is with
    /// the server at once, there is nothing to forget. Places: README.md.
    /// </summary>
    public sealed class UnitsPage : MenuPage
    {
        /// <summary>From one member of the team to the next, as on every screen that shows the four.</summary>
        public const float First = 5, Step = 271, Wide = 257;

        private int _number;

        public override bool HasBack => false;
        public override string? Title => Desk.Words.Text(TextIds.Teams);

        /// <summary>The team that is shown, from 1.</summary>
        public int Number => _number;

        private int Most => Desk.Config.Box?.Teams ?? 1;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (_number == 0 && Desk.Player.Loaded) _number = With is int asked ? asked : FirstTeam();
            var number = Math.Max(1, _number);
            var team = TeamOf(Desk, number);
            yield return Make.Text("Team", "top", 25, 494, 600, 44, words.Text(TextIds.Team, ("number", number)), "label");
            for (var i = 0; i < team.Length; i++)
                // Each team has cards of its own: so the next one comes in and does not only change.
                yield return Member(Desk, "Member/" + number + "/" + i, team[i], i == 0, 556, 362, "Team");
            yield return Arrow("Before", "icon_before", 27, 0);
            yield return Arrow("Next", "icon_next", 1000, 956);
            for (var i = 1; i <= Most; i++)
            {
                var on = i == number;
                yield return Make.Part("Dot/" + i, "art", "top", 1058 - 22 * (Most - i + 1), 1018, 22, 22, e => (e.Art, e.Tint) = (on ? "orb_on" : "orb", on ? "ready" : "edge"));
            }

            yield return Button(UnitPlaces.Columns, "second-button", 387, 1201, 306, 291, TextIds.Equipment, null, "shield", "round");
            yield return Make.Part("Auto", "second-button", "bottom", 36, 1346, 310, 112, e => e.Text = words.Text(TextIds.Auto));
            yield return Make.Part("Keep", "main-button", "bottom", 720, 1337, 148, 134, e => (e.Text, e.Text2) = (words.Text(TextIds.Save), words.Text(TextIds.Load)));
            yield return Button(UnitPlaces.Enhance, "second-button", 36, 1499, 491, 177, TextIds.Enhance, TextIds.EnhanceLine, "up");
            yield return Button(UnitPlaces.Evolve, "second-button", 558, 1499, 486, 177, TextIds.Evolve, TextIds.EvolveLine, "star");
            yield return Button(UnitPlaces.Break, "second-button", 36, 1705, 491, 176, TextIds.Break, TextIds.BreakLine, "summon");
            yield return Button(UnitPlaces.List, "second-button", 558, 1705, 486, 176, TextIds.List, null, "units");
            // The reference has the list of materials here, and two more: one for a thing that we do not have, one to sell units, which nobody can (R61).
            if (MenuPlaces.Find("Items") != null) yield return Button("Items", "second-button", 40, 1912, 277, 108, TextIds.Items, null, null);
        }

        /// <summary>The next team, round the end.</summary>
        public override void Swiped(string name, int way) => Turn(way);

        public override void Tapped(string id)
        {
            var step = id.Split('/');
            switch (step[0])
            {
                case "Before":
                    Turn(-1);
                    break;
                case "Next":
                    Turn(1);
                    break;
                case "Member":
                    if (Desk.Player.Loaded) Pick(int.Parse(step[2]));
                    break;
                case "Auto":
                    if (Desk.Player.Loaded) Auto();
                    break;
                case "Keep":
                    if (Desk.Player.Loaded) Desk.Open(new TeamsPopUp(_number, SaveAs, Load));
                    break;
                case UnitPlaces.Columns:
                    Desk.Go(id, _number);
                    break;
                default:
                    Desk.Go(id);
                    break;
            }
        }

        /// <summary>One of the four, or the free place.</summary>
        public static Element Member(MenuDesk desk, string id, UnitInfo? unit, bool leads, float y, float height, string? swipe)
        {
            var at = int.Parse(id.Substring(id.LastIndexOf('/') + 1));
            return Make.Part(id, unit == null ? "icon-button" : "unit-card", "top", First + Step * at, y, Wide, height, e =>
            {
                e.Swipe = swipe;
                if (!desk.Player.Loaded) e.State = State.Loading;
                if (unit == null)
                {
                    (e.Icon, e.Text, e.Tint) = ("plus", desk.Words.Text(TextIds.Free), "tab");
                    return;
                }
                e.Form = "team";
                (e.Art, e.Icon) = (Things.Figure(unit.Unit), Things.ElementOf(desk.Config, unit.Unit));
                (e.Text, e.Text2) = (desk.Words.Text(TextIds.Level, ("level", unit.Level)), desk.Words.Text(TextIds.LuckOf, ("luck", unit.Luck)));
                if (leads) e.Flag = desk.Words.Text(TextIds.Leader);
            });
        }

        /// <summary>The four of a team in order. Null: the place is free, or the unit is not there any more.</summary>
        public static UnitInfo?[] TeamOf(MenuDesk desk, int number)
        {
            var ids = desk.Player.Box.Teams.FirstOrDefault(t => t.Number == number)?.Units ?? Array.Empty<long>();
            return Enumerable.Range(0, SizeOfTeam).Select(i => i < ids.Length && ids[i] != 0 ? desk.Player.Unit(ids[i]) : null).ToArray();
        }

        public const int SizeOfTeam = 4;

        private int FirstTeam() => Desk.Player.Box.Teams.Where(t => t.Units.Any(u => u != 0)).Select(t => t.Number).DefaultIfEmpty(1).Min();

        private long[] Ids(int number) => TeamOf(Desk, number).Select(u => u?.Id ?? 0).ToArray();

        private void Turn(int way)
        {
            if (!Desk.Player.Loaded) return;
            _number = (_number - 1 + way + Most) % Most + 1;
            Show();
        }

        private void Pick(int place)
        {
            var number = _number;
            UnitListPage list = null!;
            list = UnitListPage.ForTeam(Ids(number)[place], () => Ids(number), unit =>
            {
                // A team of its own for each tap: the one before may still be on its way, or was refused. Who stands in this team already changes places with whoever stands here.
                var team = Ids(number);
                var other = unit == 0 ? -1 : Array.IndexOf(team, unit);
                if (other >= 0) team[other] = team[place];
                team[place] = unit;
                Send(number, team, () =>
                {
                    if (Desk.Stands(list)) Desk.Back(); // else he went somewhere else meanwhile
                });
            });
            Desk.Go(list);
        }

        private void Auto()
        {
            var team = AutoTeam.Of(Desk);
            var (number, now) = (_number, Ids(_number));
            void Go() => Send(number, team);
            if (team.SequenceEqual(now)) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Auto), Desk.Words.Text(TextIds.AutoSame), Desk.Words.Text(TextIds.Shut)));
            else if (now.All(u => u == 0)) Go();
            else Ask(TextIds.Auto, TextIds.AutoAsk, number, Go);
        }

        /// <summary>This team, also under another number. What stood there is asked for first.</summary>
        private void SaveAs(int number)
        {
            var team = Ids(_number);
            void Go() => Send(number, team);
            if (Ids(number).All(u => u == 0)) Go();
            else Ask(TextIds.SaveTitle, TextIds.SaveAsk, number, Go);
        }

        private void Load(int number)
        {
            var (to, team) = (_number, Ids(number));
            void Go() => Send(to, team);
            if (Ids(to).All(u => u == 0)) Go();
            else Ask(TextIds.SaveTitle, TextIds.LoadAsk, number, Go);
        }

        private void Ask(string title, string text, int number, Action go) => Desk.Open(new MessagePopUp(Desk.Words.Text(title),
            Desk.Words.Text(text, ("number", number), ("now", _number)), Desk.Words.Text(TextIds.Shut), Desk.Words.Text(TextIds.Yes), go));

        private void Send(int number, long[] team, Action? then = null) => _ = Desk.ChangeAsync(new SaveTeamRequest { RequestId = Guid.NewGuid(), Number = number, Units = team },
            (s, r) => s.Service<IBoxService>().SaveTeam(r), saved =>
            {
                Desk.Player.Take(saved);
                then?.Invoke();
                Show();
            });

        private Element Button(string place, string part, float x, float y, float width, float height, string text, string? line, string? icon, string form = "") =>
            Make.Part(place, part, "bottom", x, y, width, height, e =>
            {
                (e.Form, e.Text, e.Text2, e.Icon) = (form, Desk.Words.Text(text), line == null ? null : Desk.Words.Text(line), icon);
                if (MenuPlaces.Find(place) is { } to) Desk.Sign(e, to);
            });

        private static Element Arrow(string id, string picture, float x, float hit) => Make.Part(id, "art", "top", x, 950, 54, 63, e =>
        {
            (e.Art, e.Tint) = (picture, "ready");
            e.HitNumbers = new[] { hit, 920f, 124, 124 };
        });
    }
}
