using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Element = Game.UiKit.Element;
using State = Game.UiKit.State;

namespace Game.Units
{
    /// <summary>What a unit is looked for. Each has its own title and leads somewhere else.</summary>
    public enum UnitsFor
    {
        Look,
        Enhance,
        Evolve,
        Break,

        /// <summary>A place in a team: see UnitListPage.ForTeam.</summary>
        Team,
    }

    /// <summary>All units, five a row: by element and the strongest first, as in the reference.</summary>
    public sealed class UnitListPage : GridPage
    {
        private readonly UnitsFor _for;
        private Action<long>? _chosen;
        private long _now;
        private Func<long[]> _team = Array.Empty<long>;
        private UnitInfo[] _found = Array.Empty<UnitInfo>();
        private Dictionary<long, int> _teams = new Dictionary<long, int>();

        public UnitListPage(UnitsFor what) => _for = what;

        /// <summary>Who shall stand there. now: who does, 0 nobody. team: all who stand in it, 0 for a free place. chosen gets the id, or 0 to leave the place empty.</summary>
        public static UnitListPage ForTeam(long now, Func<long[]> team, Action<long> chosen) => new UnitListPage(UnitsFor.Team) { _now = now, _team = team, _chosen = chosen };

        public override string? Title => Desk.Words.Text(_for switch
        {
            UnitsFor.Enhance => TextIds.Enhance,
            UnitsFor.Evolve => TextIds.Evolve,
            UnitsFor.Break => TextIds.Break,
            UnitsFor.Team => TextIds.Choose,
            _ => TextIds.List,
        });

        public override string? LeadsTo => MenuFrame.LeadOr(Desk, "Missions"); // whoever has few finds more on the way
        public override string? TitleCount => Desk.Player.Loaded ? Desk.Player.Units.Count + "/" + Desk.Player.Box.UnitPlaces : null;

        /// <summary>Such as "5 stars": what the unit is now, not what it can become. The highest tier only when there is somebody to find.</summary>
        private string[] Rarities => new[] { TextIds.All, TextIds.Rarity3, TextIds.Rarity4, TextIds.Rarity5, TextIds.RarityAwaken }
            .Concat(Desk.Config.Tables.UnitTable.All.Any(u => u.Tier == Tier.Ascended) ? new[] { TextIds.RarityAscend } : Array.Empty<string>()).ToArray();

        protected override (string Name, string[] Choices)[] Rows => new[]
        {
            (Desk.Words.Text(TextIds.Rarity), Rarities.Select(t => Desk.Words.Text(t)).ToArray()),
            (Desk.Words.Text(TextIds.Element), new[] { TextIds.All, TextIds.Fire, TextIds.Water, TextIds.Earth, TextIds.Light, TextIds.Dark }.Select(t => Desk.Words.Text(t)).ToArray()),
        };

        protected override string? Sign(int row, int choice) => row == 1 && choice > 0 ? ((Game.Config.Element)choice).ToString().ToLowerInvariant() : null;

        protected override string[] Orders => new[] { TextIds.ByElement, TextIds.ByLevel, TextIds.ByRarity, TextIds.ByNewest }.Select(t => Desk.Words.Text(t)).ToArray();

        protected override string Nothing => Desk.Words.Text(_for == UnitsFor.Evolve ? TextIds.NoneToEvolve : TextIds.NoUnits);

        protected override int Find()
        {
            _teams = UnitCards.Teams(Desk);
            var fit = Desk.Player.Units.Where(u =>
            {
                var row = UnitCards.Row(Desk, u.Unit);
                return (_for != UnitsFor.Evolve || row != null && u.Tier < (int)row.Tier)
                    && (Filter.First == 0 || u.Tier == Filter.First - 1)
                    && (Filter.Second == 0 || row != null && (int)row.Element == Filter.Second)
                    && (!Filter.Favourites || u.Locked)
                    && (Filter.Search == "" || Filter.Fits(UnitCards.Name(Desk, u)));
            });
            _found = (Filter.Order switch
            {
                1 => fit.OrderByDescending(u => u.Level).ThenByDescending(u => u.Tier).ThenBy(u => u.Id),
                2 => UnitCards.Strongest(fit),
                3 => fit.OrderByDescending(u => u.Id),
                _ => UnitCards.Strongest(fit).GroupBy(u => UnitCards.Row(Desk, u.Unit)?.Element ?? Game.Config.Element.Neutral).OrderBy(g => g.Key).SelectMany(g => g),
            }).ToArray();
            return _found.Length;
        }

        protected override Element Card(int index)
        {
            var unit = _found[index];
            var card = UnitCards.Small(Desk, unit, _teams.TryGetValue(unit.Id, out var team) ? Desk.Words.Text(TextIds.Team, ("number", team)) : null);
            if (_for == UnitsFor.Team && unit.Id == _now) card.State = State.Selected;
            else if (IsDouble(unit)) (card.Tint, card.Flag) = ("off", Desk.Words.Text(TextIds.SameHero));
            return card;
        }

        /// <summary>Another copy of a hero who stands at another place of this team. One who stands in it changes places, and one for whom the hero of this place goes is no double.</summary>
        private bool IsDouble(UnitInfo unit)
        {
            if (_for != UnitsFor.Team) return false;
            var team = _team();
            return !team.Contains(unit.Id) && team.Any(id => id != 0 && id != _now && Desk.Player.Unit(id)?.Unit == unit.Unit);
        }

        protected override IEnumerable<Element> Over()
        {
            if (_for == UnitsFor.Team && _now != 0)
                yield return Make.Part("Empty", "second-button", "over", 300, 1892, 480, 132, e => e.Text = Desk.Words.Text(TextIds.LeaveEmpty));
        }

        public override void Tapped(string id)
        {
            if (id == "Empty") _chosen!(0);
            else base.Tapped(id);
        }

        protected override void Chosen(int index)
        {
            var unit = _found[index].Id;
            switch (_for)
            {
                case UnitsFor.Team:
                    if (IsDouble(_found[index])) Desk.Open(new MessagePopUp(UnitCards.Name(Desk, _found[index]), Refusals.Long(Desk, BoxErrorCodes.TeamSameUnit), Desk.Words.Text(TextIds.Shut)));
                    else _chosen!(unit);
                    break;
                case UnitsFor.Look:
                    Desk.Go(new UnitPage(unit, _found.Select(u => u.Id).ToArray()));
                    break;
                default:
                    Desk.Go(GrowPages.Of(_for, unit));
                    break;
            }
        }
    }
}
