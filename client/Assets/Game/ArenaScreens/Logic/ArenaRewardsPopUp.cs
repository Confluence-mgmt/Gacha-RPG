using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ArenaScreens
{
    /// <summary>What a win gives, the next rank and the end of the season, and what the last season brought. The numbers are those of the config.</summary>
    public sealed class ArenaRewardsPopUp : MenuPopUp
    {
        private const float Side = 48, Width = 984;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
            yield return Make.Part("Name", "name-plate", "top", 50, 394, 980, 88, e => (e.Text, e.Role) = (words.Text(TextIds.Rewards), "title"));
            yield return Make.Room("Foot", "bottom", 1880);
            yield return Make.Part("Close", "main-button", "bottom", 405, 1893, 270, 112, e => e.Text = words.Text(Menu.TextIds.Close));
            var y = 520f;
            var rows = Rows().ToArray();
            for (var i = 0; i < rows.Length; i++, y += 128)
            {
                var (icon, text, about) = rows[i];
                yield return Make.Part("Line/" + i, "list-row", "list", Side, y, Width, 116, e => (e.Form, e.Icon, e.Text, e.Text2) = ("button", icon, text, about));
            }
            yield return Make.Room("End", "list", y, 40);
        }

        private IEnumerable<(string Icon, string Text, string About)> Rows()
        {
            var words = Desk.Words;
            var info = ArenaPlaces.Info;
            if (info?.LastSeason is { } last)
            {
                var league = ArenaPlaces.League(Desk, last.League, last.Rank);
                yield return ("clock", words.Text(TextIds.RewardsLast, ("month", last.Month), ("year", last.Year)), last.Gives.Length > 0 ? words.Text(TextIds.RewardsLastAbout, ("league", league), ("things", ArenaPlaces.Things(Desk, last.Gives))) : words.Text(TextIds.RewardsLastNone, ("league", league)));
            }
            if (!(Desk.Config.Arena is { } arena)) yield break;
            var now = info?.League ?? ArenaLeague.Beginner;
            yield return ("arena", words.Text(TextIds.RewardsWin), Of(now == ArenaLeague.Beginner ? arena.Wins.Beginner : now == ArenaLeague.Fighter ? arena.Wins.Fighter : arena.Wins.Master));
            yield return ("home", words.Text(TextIds.RewardsHouse), Of(arena.Wins.House));
            if (now == ArenaLeague.Beginner) yield return ("gift", words.Text(TextIds.RewardsSeason), Of(arena.BeginnerSeason));
            if (now != ArenaLeague.Master)
            {
                var at = arena.Ranks.Select((rank, i) => rank.Id == info?.Rank ? i : -1).Max();
                foreach (var rank in arena.Ranks.Skip(at + 1)) yield return ("star", words.Text(TextIds.RewardsFirst, ("rank", ArenaPlaces.Rank(rank.Id))), Of(rank.First));
                yield return ("star", words.Text(TextIds.RewardsFirstMaster), Of(arena.FirstMaster));
                if (at >= 0) yield return ("gift", words.Text(TextIds.RewardsSeason), Of(arena.Ranks[at].Season));
                yield break;
            }
            foreach (var place in arena.Places)
                yield return ("gift", place.UpTo is { } most ? words.Text(TextIds.RewardsPlace, ("place", Written.Number(most))) : words.Text(TextIds.RewardsPlaceAll),
                    place.MinRating > 0 ? words.Text(TextIds.RewardsPlaceRating, ("things", Of(place.Gives)), ("rating", Written.Number(place.MinRating))) : Of(place.Gives));
        }

        private string Of(IEnumerable<Game.Config.Cost> gives) => ArenaPlaces.Things(Desk, ArenaPlaces.Counts(gives));

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
        }
    }
}
