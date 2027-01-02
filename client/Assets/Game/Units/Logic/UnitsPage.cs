using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
        public override bool HasScene => true;

        private readonly TeamPower _power = new TeamPower();
        private readonly TeamLife _life = new TeamLife();
        private int _number;

        /// <summary>So long he has to rest on a team before the server is asked how strong it is. Whoever goes through ten teams quickly would ask eighty times.</summary>
        private const float Rests = 300;
        private float? _since;

        public override bool HasBack => false;
        public override string? Title => Desk.Words.Text(TextIds.Teams);

        /// <summary>The team that is shown, from 1.</summary>
        public int Number => _number;

        public override string? Target => _number.ToString();

        private int Most => Desk.Config.Box?.Teams ?? 1;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (_number == 0 && Desk.Player.Loaded) _number = With is int asked ? asked : FirstTeam();
            var number = Math.Max(1, _number);
            var team = TeamOf(Desk, number);
            var strip = TeamStrip.OverConsole;
            foreach (var e in strip.Ground(Desk, team, _life)) yield return e;
            yield return TeamPower.Name(Desk, number);
            foreach (var e in _power.Parts(Desk, team)) yield return e;
            for (var i = 0; i < team.Length; i++)
                // Each team has cards of its own: so the next one comes in and does not only change.
                yield return strip.Member(Desk, "Member/" + number + "/" + i, team, "Team", _life);
            yield return Arrow("Before", "icon_before", 27, 0);
            yield return Arrow("Next", "icon_next", 1000, 956);
            for (var i = 1; i <= Most; i++)
            {
                var on = i == number;
                yield return Make.Part("Dot/" + i, "art", "bottom", 984 - 22 * (Most - i + 1), strip.Foot + 28, 22, 22, e => (e.Art, e.Tint) = (on ? "orb_on" : "orb", on ? "ready" : "edge"));
            }

            yield return TeamStrip.Console();
            yield return Button(UnitPlaces.Columns, "second-button", 387, 1201, 306, 291, TextIds.Equipment, null, "shield", null, "round");
            yield return Make.Part("Auto", "second-button", "bottom", 36, 1346, 310, 112, e => (e.Tint, e.Text) = (TeamStrip.Plain, words.Text(TextIds.Auto)));
            yield return Make.Part("Keep", "second-button", "bottom", 734, 1346, 310, 112, e => (e.Tint, e.Text) = (TeamStrip.Plain, words.Text(TextIds.SaveTitle)));
            yield return Button(UnitPlaces.Enhance, "second-button", 36, 1499, 491, 177, TextIds.Enhance, TextIds.EnhanceLine, "up", "heal", "big");
            yield return Button(UnitPlaces.Evolve, "second-button", 558, 1499, 486, 177, TextIds.Evolve, TextIds.EvolveLine, "star", "support", "big");
            yield return Button(UnitPlaces.Break, "second-button", 36, 1705, 491, 176, TextIds.Break, TextIds.BreakLine, "limit", "danger", "big");
            yield return Button(UnitPlaces.List, "second-button", 558, 1705, 486, 176, TextIds.List, null, "units", "defense", "big");
            // As in the reference: the list of materials, and to sell. Units cannot be sold (R61), items can.
            if (MenuPlaces.Find("Items") != null) yield return Button("Items", "second-button", 40, 1912, 277, 108, TextIds.Items, null, null, TeamStrip.Quiet);
            if (MenuPlaces.Find(UnitPlaces.Sell) != null) yield return Button(UnitPlaces.Sell, "second-button", 401, 1912, 277, 108, TextIds.Sell, null, null, TeamStrip.Quiet);
        }

        /// <summary>How strong the shown team is. Whatever was done on another page changes it, so it is asked for each time.</summary>
        public override async Task LoadAsync()
        {
            if (!Desk.Player.Loaded) return;
            try { await _power.AskAsync(Desk, TeamOf(Desk, Math.Max(1, _number))); }
            finally { Show(); }
        }

        /// <summary>The next team, round the end.</summary>
        public override void Swiped(string name, int way) => Turn(way);

        public override void Tapped(string id)
        {
            if (TeamPower.Tapped(Desk, id)) return;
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
            _since = 0;
            Show();
        }

        public override void Tick(float milliseconds)
        {
            if (_life.Tick(milliseconds))
                foreach (var e in TeamStrip.OverConsole.Living(Desk, _life, "Member/" + Math.Max(1, _number) + "/", TeamOf(Desk, Math.Max(1, _number)), "Team")) Change(e);
            if (_since == null || (_since += milliseconds) < Rests) return;
            _since = null;
            Desk.Load(this);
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
            if (team.All(u => u == 0)) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Auto), Desk.Words.Text(TextIds.AutoNone), Desk.Words.Text(TextIds.Shut)));
            else if (team.SequenceEqual(now)) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Auto), Desk.Words.Text(TextIds.AutoSame), Desk.Words.Text(TextIds.Shut)));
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
                Desk.Load(this);
            });

        private Element Button(string place, string part, float x, float y, float width, float height, string text, string? line, string? icon, string? tint = TeamStrip.Plain, string form = "") =>
            Make.Part(place, part, "bottom", x, y, width, height, e =>
            {
                (e.Form, e.Text, e.Text2, e.Icon) = (form, Desk.Words.Text(text), line == null ? null : Desk.Words.Text(line), icon);
                e.Tint = tint;
                if (MenuPlaces.Find(place) is { } to) Desk.Sign(e, to);
            });

        private static Element Arrow(string id, string picture, float x, float hit) => Make.Part(id, "art", "bottom", x, TeamStrip.OverConsole.Foot, 54, 63, e =>
        {
            (e.Art, e.Tint) = (picture, "ready");
            e.HitNumbers = new[] { hit, TeamStrip.OverConsole.Foot - 14, 124, 124 };
        });
    }
}
