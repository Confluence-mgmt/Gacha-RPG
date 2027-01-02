using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.ArenaScreens
{
    /// <summary>
    /// The Masters of this season and of the last one: the first three on metal, the others below as far as a finger goes, and at the foot the own place between
    /// its neighbours with what is missing to the next one. Measures and rules: README.md, "The ranking".
    /// </summary>
    public sealed class ArenaRankingPage : MenuPage
    {
        public const float Side = 47, Width = 986, FirstRow = PodiumTop + 388 + Head, FirstName = FirstRow + 12, Down = 132;
        private const float PodiumTop = 664, Head = 50, High = 120, End = 1890;
        // At rest the list ends with a whole row: with the third one on a tall phone, with the second one on a small one, whose podium is lower and who sees only the one above.
        private const string Tab = "Season/", Podium = "First/";

        /// <summary>The longest window of a list, as LongList has it. So far below the finger the next page is asked for.</summary>
        private const float Ahead = 1700;

        private readonly RankingList?[] _lists = new RankingList?[2];
        private RankingColumns _columns = new RankingColumns(FirstRow, Down, High);
        private readonly int _late = 1000 + new Random(Guid.NewGuid().GetHashCode()).Next(MenuDesk.DaySpread - 1000);
        private bool _low, _last, _asks, _wantsNext, _failed;
        private string? _why;
        private int _round;
        private long _next = long.MaxValue;
        private ArenaNearPopUp? _near;

        public override string? Title => Desk.Words.Text(TextIds.Ranking);
        public override float SoftAtRest => 28;

        private float PodiumHigh => _low ? 344 : 388;

        /// <summary>Where the rows begin.</summary>
        private float Rows => PodiumTop + PodiumHigh + Head;

        /// <summary>How far the rows are pushed up: the podium goes first.</summary>
        private float RowsPushed => Pushed - (Rows - PodiumTop);

        private RankingList? List => _lists[_last ? 1 : 0];

        /// <summary>The first page of the season that is chosen, or the next one of it when the finger is near the end. Whatever is not asked for any more is thrown away.</summary>
        public override async Task LoadAsync()
        {
            var (round, last, before) = (++_round, _last, List);
            (_asks, _failed, _why) = (true, false, null);
            try
            {
                var list = _wantsNext && before != null ? await before.NextAsync(Ask, last)
                    : await RankingList.LoadAsync(Ask, last, before == null ? 1 : Math.Max(1, Math.Min(before.Pages, (int)Math.Ceiling(Seen() / RankingPageSize))));
                if (round != _round) return;
                Take(list);
            }
            catch (RpcException e) when (round != _round || ServerFaults.CodeOf(e) == ArenaErrorCodes.RankingOver)
            {
                if (round == _round) Over();
                return;
            }
            catch (Exception e)
            {
                if (round != _round) return;
                (_failed, _why) = (true, e is RpcException refusal && ServerFaults.Of(refusal) == ServerFault.Refused ? ServerFaults.CodeOf(refusal) : null);
                throw; // the desk says why
            }
            finally
            {
                if (round == _round)
                {
                    _asks = false;
                    Show();
                }
            }
        }

        private const float RankingPageSize = 50;

        private async Task<ArenaRanking> Ask(GetArenaRankingRequest request) => await Desk.Server.Service<IArenaRankingService>().GetArenaRanking(request);

        private void Take(RankingList list)
        {
            _wantsNext = false;
            _lists[_last ? 1 : 0] = list;
            // The other one is of another month by now.
            if (_lists[_last ? 0 : 1] is { } other && other.First.Season != list.First.Season + (_last ? 1 : -1)) _lists[_last ? 0 : 1] = null;
            var now = Desk.Now.ToUnixTimeMilliseconds();
            _next = list.First.NotReady ? now + ArenaPage.TurnsMs : _last ? long.MaxValue : list.First.EndsAtMs > now ? list.First.EndsAtMs + _late : now + ArenaPage.TurnsMs;
            if (_near != null && Desk.Stands(_near)) _near.Take(list.First);
        }

        /// <summary>The month has ended while the player was looking: from the top again, and never two months in one list.</summary>
        private void Over()
        {
            (_lists[0], _lists[1], _wantsNext) = (null, null, false);
            if (!Stands) return;
            Desk.ToTop(this);
            Desk.Say(ArenaErrorCodes.RankingOver);
            Desk.Load(this);
        }

        /// <summary>How many places reach down to the end of the window, and one window more.</summary>
        private float Seen() => (Math.Max(0, RowsPushed) + Ahead) / Down + 3;

        public override void Tick(float milliseconds)
        {
            if (Desk.IsLow != _low) Show(); // another glass
            foreach (var e in _columns.Walked(RowsPushed)) Change(e);
            if (Desk.Now.ToUnixTimeMilliseconds() >= _next && !_asks)
            {
                _next = long.MaxValue; // once for each answer: when none comes the desk has said so
                _wantsNext = false;
                Desk.Load(this);
            }
            else if (!_asks && !_failed && List is { More: true } list && Seen() > list.Places.Count)
            {
                _wantsNext = true;
                Desk.Load(this);
            }
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (Desk.IsLow != _low)
            {
                _low = Desk.IsLow;
                _columns = new RankingColumns(Rows, Down, High);
            }
            yield return Season("now", TextIds.RankingNow, !_last, Side, 487);
            yield return Season("last", TextIds.RankingLast, _last, Side + 499, 487);
            var first = List?.First;
            if (first != null) yield return Make.Text("When", "top", Side, 588, Width, 48, When(first), "label", "center");
            var mine = Mine(first).ToArray();
            var top = mine.Length > 0 ? mine[0].Rect.Y - 14 : End;
            yield return Make.Part("Board", "panel", "tall", 25, 644, 1030, top - 652);
            yield return Make.Room("Above", "top", 646); // the list ends inside the board
            yield return Make.Room("Below", "bottom", top - 16);
            foreach (var e in List == null ? _failed ? Failed() : Coming() : List.Places.Count == 0 ? Nobody(first!) : Everybody(List)) yield return e;
            foreach (var e in mine) yield return e;
            yield return Make.Part("Rewards", "icon-button", "bottom", 270, 1908, 134, 124, e => (e.Icon, e.Text, e.Tint) = ("gift", words.Text(TextIds.Rewards), "magic"));
            yield return Make.Part("Fight", "main-button", "bottom", 529, 1908, 513, 120, e => (e.Icon, e.Text) = (null, words.Text(TextIds.Fight)));
        }

        private Element Season(string id, string text, bool chosen, float x, float width) => Make.Part(Tab + id, "tab", "top", x, 492, width, 88, e =>
        {
            e.Text = Desk.Words.Text(text);
            e.HitNumbers = new[] { x, 480, width, 124 };
            if (chosen) e.State = State.Selected;
        });

        private string When(ArenaRanking first)
        {
            var words = Desk.Words;
            var month = words.Text(Menu.TextIds.PlayerMonth + first.Month);
            if (_last && first.Masters == 0) return words.Text(Menu.TextIds.PlayerMonth + first.Month) + " " + first.Year;
            if (_last) return words.Text(TextIds.RankingWas, ("month", month), ("year", first.Year), ("masters", Written.Number(first.Masters)));
            if (first.Masters == 0) return words.Text(TextIds.RankingEndsEmpty, ("month", month), ("time", Desk.Left(first.EndsAtMs)));
            return words.Text(TextIds.RankingEnds, ("month", month), ("time", Desk.Left(first.EndsAtMs)), ("masters", Written.Number(first.Masters)));
        }

        private IEnumerable<Element> Everybody(RankingList list)
        {
            var places = list.Places;
            for (var i = 0; i < Math.Min(3, places.Count); i++)
                foreach (var e in RankingRow.Winner(Desk, Podium + i, places[i], Stand(i))) yield return e;
            yield return Make.Room("First/End", "list", PodiumTop + PodiumHigh - 10, 10);
            if (places.Count > 3) yield return Make.Text("Rows/Rating", "list", Side + 742, Rows - 40, 178, 36, Desk.Words.Text(TextIds.RankingRating), "smallQuiet", "right");
            foreach (var e in _columns.Parts(Desk, places.Skip(3).ToArray(), list.First.MovesSinceMs > 0, RowsPushed)) yield return e;
            if (!list.More) yield break;
            // The next page is on its way, or it did not come.
            yield return Make.Part("More", "list-row", "list", Side, _columns.Bottom, Width, High, e =>
            {
                if (_failed) (e.Icon, e.Text, e.Text2) = ("clock", Desk.Words.Text(TextIds.RankingMore), Desk.Words.Text(TextIds.RankingMoreAbout));
                else (e.Text, e.State) = ("", State.Loading);
            });
        }

        private IEnumerable<Element> Coming()
        {
            for (var i = 0; i < 3; i++)
            {
                var b = Stand(i);
                yield return Make.Part("Coming/Top " + i, "unit-card", "list", b.X, b.Y, b.Width, b.Height, e => (e.Form, e.State, e.Tint) = ("medium", State.Loading, "waiting"));
            }
            for (var i = 0; i < 4; i++) yield return Make.Part("Coming/" + i, "list-row", "list", Side, Rows + Down * i, Width, High, e => (e.Icon, e.Text, e.State) = (RankingRow.HiddenSign, "...", State.Loading));
        }

        private IEnumerable<Element> Failed()
        {
            var words = Desk.Words;
            var about = _why != null && words.HasText(Menu.TextIds.Refused + _why) ? words.Text(Menu.TextIds.Refused + _why) : words.Text(TextIds.RankingFailedAbout);
            return Nothing("clock", words.Text(TextIds.RankingFailed), about, "Retry", words.Text(Menu.TextIds.Retry));
        }

        private IEnumerable<Element> Nobody(ArenaRanking first)
        {
            var words = Desk.Words;
            if (first.NotReady) return Nothing("clock", words.Text(TextIds.SeasonOver), words.Text(TextIds.RankingTurns), Tab + "to-now", words.Text(TextIds.RankingNow));
            if (_last) return Nothing(RankingRow.NoPlaceSign, words.Text(TextIds.RankingNobody), words.Text(TextIds.RankingNobodyAbout), Tab + "to-now", words.Text(TextIds.RankingNow));
            return Free(words.Text(TextIds.RankingEmpty), words.Text(TextIds.RankingEmptyAbout, ("wins", first.WinsNeeded)));
        }

        /// <summary>The three plates stand there and wait for somebody.</summary>
        private IEnumerable<Element> Free(string text, string about)
        {
            for (var i = 0; i < 3; i++)
                foreach (var e in RankingRow.Free(Desk, Podium + i, i + 1, Stand(i))) yield return e;
            yield return Make.Text("Free", "list", Side, Rows + 10, Width, 70, text, "title", "center");
            yield return Make.Text("Free/About", "list", Side + 40, Rows + 90, Width - 80, 60, about, "body", "center");
            yield return Make.Room("Free/End", "list", Rows + 150, 10);
        }

        /// <summary>The first one stands in the middle and higher.</summary>
        private Box Stand(int i) => new Box(i == 0 ? 380 : i == 1 ? Side : 713, PodiumTop + (i == 0 ? 0 : 34), 320, PodiumHigh - (i == 0 ? 0 : 34));

        private static IEnumerable<Element> Nothing(string icon, string text, string about, string button, string word)
        {
            yield return Make.Part("None", "empty-state", "list", 110, PodiumTop + 16, 860, 400, e => (e.Icon, e.Text, e.Text2) = (icon, text, about));
            yield return Make.Part(button, "main-button", "list", 290, PodiumTop + 436, 500, 132, e => e.Text = word);
        }

        // ---- The own place

        /// <summary>From its upper edge down to Back. One tap anywhere on it shows five on each side.</summary>
        private IEnumerable<Element> Mine(ArenaRanking? first)
        {
            const float mine = 124, other = 76, line = 64;
            var words = Desk.Words;
            if (first == null)
            {
                if (!_failed) yield return Make.Part("Me", "list-row", "bottom", Side, End - mine, Width, mine, e => (e.Icon, e.Text, e.State) = (RankingRow.NoPlaceSign, "...", State.Loading));
                yield break;
            }
            if (first.Me == null)
            {
                if (first.NotReady) yield break;
                yield return Make.Part("Me", "list-row", "bottom", Side, End - mine, Width, mine, e => (e.Form, e.Icon, e.Text, e.Text2) = ("still", RankingRow.NoPlaceSign, words.Text(_last ? TextIds.RankingNotThen : TextIds.RankingNotYou), _last ? null : WhyNot(first)));
                yield break;
            }
            var near = RankingRow.Around(first, _low ? 2 : 3);
            var y = End - (mine + (near.Length - 1) * other + line + 12);
            yield return Make.Part("Near", "panel", "bottom", 25, y - 12, 1030, End - y + 12);
            var at = y + 2;
            var (text, up) = RankingRow.GapOf(Desk, first); // to the one above, or below the player when it is about nobody else
            for (var i = 0; i < near.Length; i++)
            {
                if (near[i].IsMe && up)
                {
                    foreach (var e in RankingRow.Gap(Desk, "Gap", "bottom", text, up, new Box(Side, at, Width, line - 4))) yield return e;
                    at += line;
                }
                var high = near[i].IsMe ? mine : other;
                foreach (var e in RankingRow.Line(Desk, near[i].IsMe ? "Me" : "Near/" + i, "bottom", near[i], first.MovesSinceMs > 0, new Box(Side, at, Width, high - 4))) yield return e;
                if (near[i].IsMe) yield return Make.Part("Me/Go", "art", "bottom", Side + Width - 58, at + mine / 2 - 26, 48, 48, e => (e.Art, e.Tint) = ("icon_next", "faded"));
                at += high;
                if (!near[i].IsMe || up) continue;
                foreach (var e in RankingRow.Gap(Desk, "Gap", "bottom", text, up, new Box(Side, at, Width, line - 4))) yield return e;
                at += line;
            }
            // Nothing to see: the finger finds all of it.
            yield return Make.Part("Near/Open", "art", "bottom", Side, y, Width, End - y - 4, e => (e.Art, e.HitNumbers) = ("clear", new[] { Side, y, Width, End - y - 4 }));
        }

        private string WhyNot(ArenaRanking first)
        {
            var words = Desk.Words;
            if (!(ArenaPlaces.Info is { } info)) return words.Text(TextIds.RankingEmptyAbout, ("wins", first.WinsNeeded));
            if (info.League != ArenaLeague.Master) return words.Text(TextIds.RankingNoMaster, ("league", ArenaPlaces.League(Desk, info.League, info.Rank)), ("way", info.League == ArenaLeague.Fighter ? words.Text(TextIds.Badges, ("count", info.Badges), ("most", info.BadgesNeeded)) : words.Text(TextIds.Wins, ("count", info.Wins), ("most", info.WinsNeeded))));
            return words.Text(TextIds.RankingWins, ("wins", Math.Max(1, first.WinsNeeded - info.SeasonWins)));
        }

        // ---- Taps

        public override void Tapped(string id)
        {
            if (id.StartsWith(Tab, StringComparison.Ordinal)) Turn(id.EndsWith("last", StringComparison.Ordinal));
            else if (id == "Rewards") Desk.Open(new ArenaRewardsPopUp());
            else if (id == "Fight") Desk.Back(); // the opponents stand on the page before this one
            else if (id == "Retry" || id == "More")
            {
                if (_asks) return;
                Desk.Load(this);
                Show();
            }
            else if (List == null) return;
            else if (id == "Near/Open") Desk.Open(_near = new ArenaNearPopUp(List.First, () => Desk.Load(this)));
            else if (id.StartsWith(Podium, StringComparison.Ordinal)) Look(int.Parse(id.Substring(Podium.Length)));
            else if (_columns.IndexOf(id) is { } index) Look(index + 3);
        }

        private void Look(int index)
        {
            if (List is { } list && index < list.Places.Count) RankingRow.Look(Desk, list.Places[index], () =>
            {
                _wantsNext = false;
                Desk.Load(this);
            });
        }

        private void Turn(bool last)
        {
            Desk.ToTop(this);
            if (last == _last) return;
            (_last, _wantsNext, _failed, _why) = (last, false, false, null);
            Desk.Load(this);
            Show();
        }
    }
}
