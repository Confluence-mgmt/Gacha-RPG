using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Quests;
using Game.RoomScreens;
using Game.UiKit;
using Grpc.Core;

namespace Game.ArenaScreens
{
    /// <summary>
    /// The Arena: class and way to the next one, tries, season, the defense team, and the opponents below. A fight that is still open stands
    /// where they stand. The ranking has a page of its own. Measures: README.md.
    /// </summary>
    public sealed class ArenaPage : MenuPage
    {
        private const string Row = "Row/";
        private const float First = 1040, Down = 204;

        /// <summary>After so long the server is asked again while the page stands there: the last minutes of a season take no new fight. When its table is being made, sooner.</summary>
        public const int AgainMs = 600_000, TurnsMs = 120_000;

        private bool _asks, _isOver;
        private long _next = long.MaxValue;
        private readonly int _late = 1000 + new Random(Guid.NewGuid().GetHashCode()).Next(MenuDesk.DaySpread - 1000);

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override string? TitleCount => ArenaPlaces.Info is { } info ? info.Tries + "/" + info.TriesCap : null;

        /// <summary>It is a change: it settles what waited. So one that got no answer goes out again as the very same one, also after a new start (ArenaNotes).</summary>
        public override async Task LoadAsync()
        {
            if (_asks) return;
            _asks = true;
            var player = SignIn.Player;
            try
            {
                var again = true;
                while (again)
                {
                    var request = ArenaPlaces.Notes.Ask(out again);
                    try
                    {
                        var reply = await Desk.Server.Service<IArenaService>().OpenArena(request);
                        if (player != SignIn.Player) return;
                        ArenaPlaces.Take(reply);
                        ArenaPlaces.Notes.Answered();
                        _isOver = reply.Now.FightEndsAtMs == null;
                    }
                    catch (RpcException e) when (player == SignIn.Player && ServerFaults.Of(e) == ServerFault.Refused)
                    {
                        ArenaPlaces.Notes.Answered();
                        if (!again) throw;
                    }
                }
            }
            finally { _asks = false; }
            Heard();
            Show();
        }

        /// <summary>When something changes that only the server can say: a try comes back, a fight runs out, the season ends.</summary>
        private void Heard()
        {
            if (!(ArenaPlaces.Info is { } info)) return;
            var now = Desk.Now.ToUnixTimeMilliseconds();
            // Not all phones in the same second after the season.
            _next = new[] { now + (info.SeasonTurns ? TurnsMs : AgainMs), info.NextTryAtMs + 1000, (info.FightEndsAtMs ?? 0) + 1000, info.SeasonEndsAtMs + _late }.Where(at => at > now).Min();
        }

        public override void Left()
        {
            if (ArenaFights.End is { } end) end.IsPutOff = false;
        }

        public override void Tick(float milliseconds)
        {
            if (Desk.PopUp == null && ArenaPlaces.Notes.TakeExpired() is { } gone)
                Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Expired), gone.RatingMoved == 0 ? Desk.Words.Text(TextIds.ExpiredAbout) : Desk.Words.Text(TextIds.ExpiredRating, ("rating", ArenaPlaces.Signed(gone.RatingMoved))), Desk.Words.Text(Menu.TextIds.Close)));
            // It ended on this phone and at the server, and the answer in between was lost: the player has not read it yet.
            else if (_isOver && Desk.PopUp == null && ArenaFights.End is { IsPutOff: false } end) Desk.Go(new ArenaEndPage(end));
            if (Desk.Now.ToUnixTimeMilliseconds() < _next) return;
            _next = long.MaxValue; // once for each answer: when none comes the desk has said so
            Desk.Load(this);
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var info = ArenaPlaces.Info;
            yield return Make.Part("League/Sign", "art", "top", 47, 492, 150, 150, e => e.Art = "icon_arena");
            yield return Make.Part("League", "name-plate", "top", 216, 492, 816, 84, e =>
            {
                e.Role = "title";
                if (info == null) e.State = State.Loading;
                else e.Text = ArenaPlaces.League(Desk, info.League, info.Rank);
            });
            if (info != null)
            {
                foreach (var e in Progress(info)) yield return e;
                yield return Make.Text("Season", "top", 47, 656, 986, 52, Season(info), "label", "center");
                yield return Make.Text("Tries/Word", "top", 60, 712, 170, 60, words.Text(TextIds.Tries), "section");
                yield return Make.Part("Tries", "star-row", "top", 240, 710, 64 * Math.Max(1, info.TriesCap), 64, e => (e.Form, e.Count, e.Max) = ("orbs", info.Tries, info.TriesCap));
                if (info.NextTryAtMs > 0) yield return Make.Text("Tries/Next", "top", 600, 712, 432, 60, words.Text(TextIds.NextTry, ("time", Desk.Left(info.NextTryAtMs))), "label", "right");
            }
            yield return Make.Part("Defense", "list-row", "top", 47, 786, 986, 124, e =>
            {
                e.Icon = "shield";
                if (info == null) (e.Text, e.State) = ("", State.Loading);
                else if (info.Defense.Length == 0) (e.Text, e.Text2, e.Tint) = (words.Text(TextIds.DefenseNone), words.Text(TextIds.DefenseNoneAbout), "title");
                else (e.Text, e.Text2) = (words.Text(TextIds.Defense), words.Text(TextIds.DefenseAbout, ("power", Written.Number(info.DefensePower))));
            });
            yield return Make.Part("Board", "panel", "tall", 25, 926, 1030, 972);
            yield return Make.Room("Below", "bottom", 1896); // the list ends inside the board
            yield return Make.Part("Ranking", "second-button", "top", 47, 936, 460, 92, e => (e.Text, e.HitNumbers) = (words.Text(TextIds.Ranking), new[] { 47f, 912, 460, 124 }));
            foreach (var e in info == null ? Coming() : info.FightEndsAtMs is { } ends ? OpenFight(ends) : info.SeasonTurns ? Nothing(words.Text(TextIds.SeasonOver), words.Text(Menu.TextIds.Refused + ArenaErrorCodes.SeasonTurns)) : Opponents(info)) yield return e;
            yield return Make.Part("Rewards", "icon-button", "bottom", 270, 1908, 134, 124, e => (e.Icon, e.Text, e.Tint) = ("gift", words.Text(TextIds.Rewards), "magic"));
            if (MenuPlaces.Find(QuestPlaces.Shop) is { } shop)
                yield return Make.Part("Shop", "second-button", "bottom", 529, 1912, 513, 112, e =>
                {
                    (e.Icon, e.Text) = (Things.Icon(ArenaPlaces.Medal), words.Text(TextIds.Shop, ("count", Written.Number(Desk.Player.Count(ArenaPlaces.Medal)))));
                    Desk.Sign(e, shop);
                });
        }

        private IEnumerable<Element> Progress(ArenaInfo info)
        {
            var words = Desk.Words;
            if (info.League == ArenaLeague.Master) yield return Make.Text("Progress", "top", 216, 584, 816, 60, words.Text(TextIds.Rating, ("rating", Written.Number(info.Rating ?? 0))), "number", "center");
            else
            {
                var isFighter = info.League == ArenaLeague.Fighter;
                var (count, most) = isFighter ? (info.Badges, info.BadgesNeeded) : (info.Wins, info.WinsNeeded);
                yield return Make.Part("Progress", "progress-bar", "top", 216, 572, 816, 84, e => (e.Text, e.Value) = (words.Text(isFighter ? TextIds.Badges : TextIds.Wins, ("count", count), ("most", most)), most > 0 ? Math.Min(1, (float)count / most) : 0));
            }
        }

        private string Season(ArenaInfo info)
        {
            if (info.SeasonTurns) return Desk.Words.Text(TextIds.SeasonOver);
            var time = Desk.Left(info.SeasonEndsAtMs);
            return info.SeasonWins < info.SeasonWinsNeeded ? Desk.Words.Text(TextIds.Season, ("time", time), ("wins", info.SeasonWins), ("needed", info.SeasonWinsNeeded))
                : Desk.Words.Text(TextIds.SeasonDone, ("time", time), ("wins", info.SeasonWins));
        }

        private static IEnumerable<Element> Coming()
        {
            for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "list-row", "list", 47, First + Down * i, 986, 190, e => (e.Text, e.State) = ("", State.Loading));
        }

        private static IEnumerable<Element> Nothing(string text, string about)
        {
            yield return Make.Part("None", "empty-state", "list", 160, First + 10, 760, 380, e => (e.Icon, e.Text, e.Text2) = ("arena", text, about));
        }

        private IEnumerable<Element> OpenFight(long ends)
        {
            foreach (var e in Nothing(Desk.Words.Text(TextIds.Open), Desk.Words.Text(TextIds.OpenAbout, ("time", Desk.Left(ends))))) yield return e;
            yield return Make.Part("GoOn", "main-button", "list", 300, First + 410, 480, 132, e => e.Text = Desk.Words.Text(TextIds.GoOn));
        }

        private IEnumerable<Element> Opponents(ArenaInfo info)
        {
            var words = Desk.Words;
            var rests = info.NewListAtMs > Desk.Now.ToUnixTimeMilliseconds();
            if (info.Opponents.Length == 0)
            {
                foreach (var e in Nothing(words.Text(TextIds.Empty), words.Text(TextIds.EmptyAbout))) yield return e;
                yield return Make.Part("Find", "main-button", "list", 300, First + 410, 480, 132, e => (e.Text, e.State) = Find());
                yield break;
            }
            yield return Make.Part("Find", "second-button", "top", 523, 936, 510, 92, e =>
            {
                (e.Text, e.State) = Find();
                e.HitNumbers = new[] { 523f, 912, 510, 124 };
            });
            for (var i = 0; i < info.Opponents.Length; i++)
            {
                var (his, y) = (info.Opponents[i], First + Down * i);
                yield return Make.Part(Row + i, "list-row", "list", 47, y, 986, 190, e =>
                {
                    (e.Means, e.Text) = (his.Id.ToString(), "");
                    if (info.Refused != null) e.Tint = "off"; // a tap says why
                });
                yield return Make.Part(Row + i + "/Sign", "art", "list", 66, y + 45, 100, 100, e => e.Art = his.House != null ? "icon_home" : "icon_arena");
                yield return Make.Text(Row + i + "/Name", "list", 180, y + 14, 344, 52, ArenaPlaces.NameOf(Desk, his), ArenaPlaces.RoleOf(Desk, his, "section", 344));
                yield return Make.Text(Row + i + "/Power", "list", 180, y + 68, 330, 48, words.Text(TextIds.Power, ("power", Written.Number(his.Power))), "number");
                var gives = his.TooWeak ? words.Text(TextIds.TooWeak) : words.Text(TextIds.WinGives, ("things", ArenaPlaces.Things(Desk, ArenaPlaces.WinOver(Desk, his, info.League))));
                yield return Make.Text(Row + i + "/Gives", "list", 180, y + 122, 330, 48, his.Rating is { } rating ? words.Text(TextIds.Rating, ("rating", Written.Number(rating))) : gives, "quiet");
                for (var u = 0; u < his.Units.Length; u++)
                {
                    var (unit, x) = (his.Units[u], 1016 - 124 * (his.Units.Length - u));
                    yield return Make.Part(Row + i + "/Unit/" + u, "art", "list", x, y + 37, 116, 116, e => e.Art = Menu.Things.Face(unit));
                }
            }

            (string, State) Find() => rests ? (words.Text(TextIds.FindIn, ("time", Desk.Left(info.NewListAtMs))), State.Disabled) : (words.Text(TextIds.Find), State.Normal);
        }

        public override void Tapped(string id)
        {
            if (id == "Shop") Desk.Go(QuestPlaces.Shop, ArenaPlaces.Shop);
            else if (id == "Rewards") Desk.Open(new ArenaRewardsPopUp());
            else if (id == "Ranking") Desk.Go(new ArenaRankingPage());
            else if (!(ArenaPlaces.Info is { } info))
            {
                if (!_asks) Desk.Load(this); // it did not come the first time. When it does not come now either, the desk says so
            }
            else if (id == "Defense") Defend(info);
            else if (id == "GoOn") Desk.Open(new OpenFightPopUp());
            else if (id == "Find") Find();
            else if (id.StartsWith(Row, StringComparison.Ordinal)) Choose(info, int.Parse(id.Substring(Row.Length)));
        }

        private void Choose(ArenaInfo info, int row)
        {
            if (row >= info.Opponents.Length || _asks) return;
            if (info.Refused == null) Desk.Go(new ArenaTeamPage(info.Opponents[row]));
            else if (info.Refused == ArenaErrorCodes.FightOpen) Desk.Open(new OpenFightPopUp());
            // The team page does not open now, and a name can be a bad one all the same: so the reason stands in the window about him.
            else if (ArenaPlaces.ReportOf(Desk, info.Opponents[row], info.Opponents[row].Id, () => Desk.Load(this)) is { } report && Desk.Words.HasText(Menu.TextIds.Refused + info.Refused))
                report.Open(Desk.Words.Text(Menu.TextIds.Refused + info.Refused), info.Refused == ArenaErrorCodes.NoDefense
                    ? new (string, string, string, Action)[] { ("Defend", Desk.Words.Text(TextIds.Defense), "main-button", () => Defend(info)) } : Array.Empty<(string, string, string, Action)>());
            else if (info.Refused == ArenaErrorCodes.NoDefense) Defend(info);
            else Desk.Say(info.Refused);
        }

        private void Defend(ArenaInfo info)
        {
            if (!Desk.Player.Loaded) return;
            var now = info.Defense.Where(id => Desk.Player.Unit(id) != null).ToArray();
            ArenaPlaces.Choose(Desk, now.Length > 0 ? now : RoomPlaces.Team(Desk, ArenaPlaces.TeamSize(Desk)), units =>
                Ask(new SetDefenseRequest { RequestId = Guid.NewGuid(), Units = units }, (s, r) => s.Service<IArenaService>().SetDefense(r)));
        }

        private void Find() => Ask(new FindOpponentsRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IArenaService>().FindOpponents(r));

        private void Ask<TRequest>(TRequest request, Func<GameConnection, TRequest, MagicOnion.UnaryResult<ArenaReply>> call) where TRequest : IChangeRequest => _ = Desk.ChangeAsync(request, call, reply =>
        {
            ArenaPlaces.Take(reply);
            Heard();
            Show();
        }, refusal =>
        {
            ArenaPlaces.Refused(refusal);
            Show();
            return false;
        });
    }
}
