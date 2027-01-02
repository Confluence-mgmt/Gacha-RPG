using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.RoomScreens;
using Game.UiKit;
using Game.Units;

namespace Game.RaidScreens
{
    /// <summary>
    /// The raid of the week: who is how far, the own row in its color under the list, and two large buttons, to begin a room or to join one.
    /// As in the recording it has no Back: the tabs lead on.
    /// </summary>
    public sealed class RaidPage : MenuPage
    {
        /// <summary>The color of the own row, which no other row has.</summary>
        public const string Own = "button";

        private const string By = "By/", Who = "Who/";
        private static readonly Box First = new Box(47, 867, 986, 124);

        private readonly LongList _list = new LongList("Row", 1, First, 0, 134);
        /// <summary>The leading hero of each player, as large as the row: a list beside the rows that walks with them.</summary>
        private readonly LongList _faces = new LongList("Face", 1, new Box(First.X + 4, First.Y + 4, 116, 116), 0, 134);
        private readonly WeekEnd _week = new WeekEnd();
        private Dictionary<(WeeklyRaidRankingBy By, bool Last), WeeklyRaidRanking> _rankings = new Dictionary<(WeeklyRaidRankingBy, bool), WeeklyRaidRanking>();
        private WeeklyRaidInfo? _info;
        private WeeklyRaidRankingBy _by = WeeklyRaidRankingBy.Wins;
        private string _who = "top";
        private bool _asks;

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override string? TitleCount => _info is { FullWinsPerWeek: > 0 } info ? Desk.Words.Text(TextIds.FullWins, ("left", info.FullWinsLeft), ("most", info.FullWinsPerWeek)) : null;
        public override bool HasBack => false;

        private WeeklyRaidRanking? Now => _rankings.TryGetValue((_by, false), out var ranking) ? ranking : null;

        public override async Task LoadAsync()
        {
            _asks = true;
            try { _info = await Desk.Server.Service<IWeeklyRaidService>().GetWeeklyRaid(); }
            finally { _asks = false; }
            _rankings = new Dictionary<(WeeklyRaidRankingBy, bool), WeeklyRaidRanking>(); // another week, or a fight since
            _week.Heard(_info, Desk.Now);
            Show();
            await RankAsync();
        }

        /// <summary>What the tabs ask for now, if it is not here yet.</summary>
        private async Task RankAsync()
        {
            var all = _rankings;
            for (var last = 0; last < (_who == "me" ? 2 : 1); last++)
            {
                var key = (_by, last == 1);
                if (all.ContainsKey(key)) continue;
                var ranking = await Desk.Server.Service<IWeeklyRaidService>().GetWeeklyRaidRanking(new GetWeeklyRaidRankingRequest { By = key._by, LastWeek = key.Item2 });
                if (all != _rankings) return; // it was asked before a new beginning, and that one asks for itself
                all[key] = ranking;
                Show();
            }
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var boss = _info is { Boss: { Length: > 0 } } info ? info.Boss : Now?.Boss ?? "";
            if (boss != "")
            {
                // Wider than a phone, so that a tablet has no edge either. The left half is dark: there his name stands. The foot of it goes over into the page.
                if (_info is { Levels: { Length: > 0 } levels }) yield return Make.Part("Boss/Picture", "art", "top", -180, 336, 1440, 600, e => (e.Art, e.Form) = (RaidPlaces.Picture(Desk, levels[0].Raid), "cover")); // cover: it is a ground, and the list begins where it wants
                yield return Make.Text("Boss", "top", 47, 496, 700, 84, words.Name("raid." + boss), "title");
                var ends = _info?.EndsAtMs ?? 0;
                if (ends > 0) yield return Make.Text("Ends", "top", 47, 582, 700, 52, words.Text(TextIds.Ends, ("left", _info?.FullWinsLeft ?? 0), ("time", Desk.Left(ends))), "label");
            }
            yield return Tab("wins", TextIds.Wins, _by == WeeklyRaidRankingBy.Wins, 47, 478);
            yield return Tab("damage", TextIds.Damage, _by == WeeklyRaidRankingBy.Damage, 557, 476);
            yield return Make.Part("Board", "panel", "tall", 25, 745, 1030, 822);
            yield return Choice("top", TextIds.Top, 47, 321);
            yield return Choice("friends", TextIds.Friends, 380, 322);
            yield return Choice("me", TextIds.You, 713, 320);

            var ranking = Now;
            if (ranking == null)
                for (var i = 0; i < 5; i++) yield return RaidPlaces.Coming(i, new Box(First.X, First.Y + 134 * i, First.Width, First.Height));
            else if (ranking.Refused is { } why)
                yield return Make.Part("None", "empty-state", "list", 160, First.Y + 10, 760, 420, e => (e.Icon, e.Text2) = ("raid", words.Text(Menu.TextIds.Refused + why)));
            else if (Count(ranking) == 0)
                yield return Make.Part("None", "empty-state", "list", 160, First.Y + 10, 760, 420, e => (e.Icon, e.Text, e.Text2) = ("raid", words.Text(TextIds.None), words.Text(TextIds.NoneAbout)));
            else
            {
                foreach (var e in _list.Parts(Count(ranking), Row, Pushed)) yield return e;
                if (_who != "me")
                    foreach (var e in _faces.Parts(Count(ranking), Face, Pushed)) yield return e;
                for (var i = 0; i < 3; i++)
                    if (At(i) is { Place: <= 3 } first)
                        foreach (var e in Crowned(i, first.Place)) yield return e;
            }

            yield return Make.Part("Mine", "list-row", "bottom", First.X, 1577, First.Width, 114, e =>
            {
                (e.Form, e.Tint) = ("still", Own);
                if (ranking == null) (e.Text, e.State) = ("", State.Loading);
                else Fill(e, ranking.Me);
            });
            if (ranking?.Me is { } me) yield return Make.Part("Mine/Head", "art", "bottom", First.X + 5, 1582, 104, 104, e => e.Art = FaceOf(me));
            yield return Make.Part("Mine/Edge", "art", "bottom", First.X, 1577, First.Width, 114, e => (e.Art, e.Form, e.Tint) = ("edge_metal", "plate", "ready"));
            if (_info?.Refused != null) // a tap says why
                yield return Make.Part("Start", "second-button", "bottom", 43, 1704, 482, 183, e => (e.Icon, e.Text, e.Text2, e.Tint) = ("raid", words.Text(TextIds.Start), words.Text(TextIds.StartAbout), "off"));
            else
            {
                yield return Make.Part("Start", "art", "bottom", 43, 1704, 482, 183, e => (e.Art, e.HitNumbers) = ("raid_open", new[] { 43f, 1704, 482, 183 }));
                // At the places of the words on the button beside it.
                yield return Make.Text("Start/Word", "bottom", 57, 1716, 440, 85, words.Text(TextIds.Start), "title", "center");
                yield return Make.Text("Start/About", "bottom", 57, 1803, 440, 70, words.Text(TextIds.StartAbout), "small", "center");
            }
            yield return Make.Part("Join", "second-button", "bottom", 553, 1704, 482, 183, e =>
            {
                (e.Icon, e.Text, e.Text2) = ("friend", words.Text(TextIds.Join), words.Text(TextIds.JoinAbout));
                if (_info?.Refused != null) e.Tint = "off";
            });
            yield return Make.Part("Rewards", "icon-button", "bottom", 53, 1908, 134, 124, e => (e.Icon, e.Text) = ("chest", words.Text(TextIds.Rewards)));
            yield return Make.Part("Cores", "second-button", "bottom", 529, 1912, 513, 112, e => (e.Icon, e.Text) = (Things.Icon("raid_core"), words.Text(TextIds.Cores, ("count", Written.Number(Desk.Player.Count("raid_core"))))));
        }

        private Element Tab(string id, string text, bool chosen, float x, float width) => Make.Part(By + id, "tab", "top", x, 657, width, 88, e =>
        {
            e.Text = Desk.Words.Text(text);
            e.HitNumbers = new[] { x, 621, width, 124 }; // the small ones begin right below
            if (chosen) e.State = State.Selected;
        });

        private Element Choice(string id, string text, float x, float width) => Make.Part(Who + id, "second-button", "top", x, 759, width, 94, e =>
        {
            e.Text = Desk.Words.Text(text);
            e.HitNumbers = new[] { x, 745, width, 124 };
            if (_who == id) e.State = State.Selected;
        });

        private int Count(WeeklyRaidRanking ranking) => _who == "top" ? ranking.Top.Length : _who == "friends" ? ranking.Friends.Length : 2;

        private Element Row(int index)
        {
            var e = new Element { Part = "list-row", Form = "still" }; // it only shows
            if (_who != "me")
            {
                if (!(At(index) is { } place)) return e;
                if (place.Name != "" && !place.IsMe) e.Form = "";
                Fill(e, place);
                return e;
            }
            var week = Desk.Words.Text(index == 0 ? TextIds.ThisWeek : TextIds.LastWeek);
            if (!_rankings.TryGetValue((_by, index == 1), out var his)) (e.Text, e.State) = (week, State.Loading);
            else
            {
                Fill(e, his.Me);
                (e.Art, e.Icon, e.Text, e.Text2) = (null, "clock", week, his.Me == null ? Desk.Words.Text(TextIds.NoPlace) : Desk.Words.Text(TextIds.Place, ("place", Written.Number(his.Me.Place))));
            }
            return e;
        }

        /// <summary>One of the first three: a crown on the head and a rim, all in gold, silver or bronze. These rows never walk, so these parts just lie on them.</summary>
        private static IEnumerable<Element> Crowned(int row, int place)
        {
            var (id, y) = ("First/" + row, First.Y + 134 * row);
            yield return Make.Part(id + "/Edge", "art", "list", First.X, y, First.Width, First.Height, e => (e.Art, e.Form, e.Tint) = ("edge_metal", "plate", place == 1 ? "ready" : place == 2 ? "silver" : "bronze"));
            yield return Make.Part(id + "/Crown", "art", "list", First.X + 20, y + 1, 84, 58, e => e.Art = "raid_crown_" + place);
        }

        /// <summary>Who stands in this row. Null: nobody, or it is the own week.</summary>
        private WeeklyRaidPlace? At(int index)
        {
            var places = _who == "top" ? Now?.Top : _who == "friends" ? Now?.Friends : null;
            return places != null && index < places.Length ? places[index] : null;
        }

        /// <summary>A name can be reported. About somebody without one there is nothing more to see than the row says.</summary>
        private void Look(int index)
        {
            if (!(At(index) is { Name: { Length: > 0 }, IsMe: false } place)) return;
            var line = Desk.Words.Text(TextIds.Place, ("place", Written.Number(place.Place)));
            new NameReport(Desk, NamePlace.WeeklyRaid, Guid.Empty, place.Name, place.Tag, () => Desk.Load(this)).Open(line);
        }

        private void Fill(Element e, WeeklyRaidPlace? place)
        {
            var words = Desk.Words;
            if (place == null)
            {
                (e.Icon, e.Text, e.Text2) = ("units", words.Text(TextIds.You), words.Text(TextIds.NoPlace));
                return;
            }
            // The server does not say why somebody is not shown, so neither do we.
            e.Means = place.Tag.ToString();
            e.Text = place.IsMe ? words.Text(TextIds.You) : place.Tag == 0 ? words.Text(TextIds.Hidden) : PlayerNames.Short(words, place.Name, place.Tag);
            var at = words.Text(TextIds.Place, ("place", Written.Number(place.Place)));
            e.Text2 = place.IsMe || place.Tag == 0 ? at : PlayerNames.Line(words, at, place.Name, place.Tag);
            e.Text3 = Written.Number(place.Value);
            e.Art = "clear"; // his face lies there
            e.Tint = place.IsMe ? Own : "rank"; // as in the ranking of the arena
        }

        /// <summary>Whoever is not shown has the same head under a hood as all others of them, and whoever leads with nobody we know a shadow.</summary>
        private static string FaceOf(WeeklyRaidPlace place) => place.Tag == 0 ? "icon_hooded" : Menu.Things.Head(place.Leader);

        private Element Face(int index) => new Element { Part = "art", Art = At(index) is { } place ? FaceOf(place) : "clear" };

        public override void Tick(float milliseconds)
        {
            foreach (var e in _list.Walked(Pushed)) Change(e);
            if (_who != "me")
                foreach (var e in _faces.Walked(Pushed)) Change(e);
            if (_week.IsDue(Desk.Now)) Desk.Load(this);
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(By, StringComparison.Ordinal)) Turn(id == By + "wins" ? WeeklyRaidRankingBy.Wins : WeeklyRaidRankingBy.Damage, _who);
            else if (id.StartsWith(Who, StringComparison.Ordinal)) Turn(_by, id.Substring(Who.Length));
            else if (_list.IndexOf(id) is { } index) Look(index);
            else if (id == "Cores") Desk.Go(UnitPlaces.Evolve);
            else if (_info == null)
            {
                if (!_asks) Desk.Load(this); // it did not come the first time. When it does not come now either, the desk says so
            }
            else if (id == "Rewards" && _info.Levels.Length > 0) Desk.Open(new RewardsPopUp(_info));
            else if (_info.Refused is { } why) RaidPlaces.Refuse(Desk, why);
            else if (id == "Start") Desk.Go(new LevelsPage(_info));
            else if (id == "Join") Desk.Go(RoomPlaces.Join);
        }

        private async void Turn(WeeklyRaidRankingBy by, string who)
        {
            if (by == _by && who == _who) return;
            (_by, _who) = (by, who);
            Desk.ToTop(this);
            Show();
            try { await RankAsync(); }
            catch (Exception) { Desk.Load(this); } // the desk asks again, and says it when that does not work either
        }
    }
}
