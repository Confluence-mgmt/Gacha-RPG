using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Quests;
using Game.UiKit;
using Grpc.Core;
using Written = Game.Menu.Written;

namespace Game.RoomScreens
{
    /// <summary>
    /// "Anyone": looks for strangers for the stage that comes along as With, and leads into their room. It looks like the room that it becomes. The first
    /// time it begins by itself; whoever comes back to it out of a room, or was told no, taps to look again.
    /// </summary>
    public sealed class StrangerPage : MenuPage
    {
        private const float First = 5, Step = 271, Wide = 257;

        private StrangerSearch? _search;
        private RoomSession? _room;
        private long[]? _units;
        private bool _began, _enters, _late, _left;
        private string? _noEntry;
        private float _again;
        private int _tried;

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override string? Ground => BrightGround;
        public override bool HasTopBar => false;

        private string Stage => With as string ?? "";
        private int Most => Desk.Config.Combat.Battle.UnitsPerParty;
        private Config.MatchNumbers? Numbers => Desk.Config.Matching;
        private bool IsLost => _search?.State == SearchState.Lost || _search?.State == SearchState.Found && _tried > 0;
        private bool IsOffered => _search is { State: SearchState.Waiting, Offered: true };
        /// <summary>Only an update helps, and a tap would hear the same again.</summary>
        private bool IsTooOld => (_search?.Ended ?? _noEntry) is { } no && (no == ErrorCodes.UpdateNeeded || no == MatchingErrorCodes.WrongVersion || no == MatchingErrorCodes.WrongConfig);

        private int Energy => Stages.Row(Desk, Stage) is { } stage ? Stages.Cost(Desk, stage) : 0;

        /// <summary>One way out, and it says what it does. The gesture of the phone does the same.</summary>
        public override bool HasBack => !Looks || IsLost || IsOffered;

        private bool Looks => _search != null && _search.State != SearchState.Ended;

        public override string? Main
        {
            get
            {
                var words = Desk.Words;
                if (IsLost) return words.Text(TextIds.TryNow);
                if (IsOffered) return words.Text(TextIds.StartBorrowed, ("energy", Energy));
                if (Looks || IsTooOld) return null;
                return words.Text(_search?.Ended == MatchingErrorCodes.OtherPhone ? TextIds.GoOnHere : TextIds.LookAgain);
            }
        }

        public override bool MainReady => _search == null || _search.PauseMs <= 0;

        // ---- What stands there

        /// <summary>A taller phone than drawn: so much of what it has more goes to the boss, and what is said stands as much lower.</summary>
        private float More => Math.Max(0, (Desk.GlassHigh - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow)) * .7f);

        private Element Boss()
        {
            var boss = RoomPlaces.Boss();
            var larger = 1 + More / boss.Rect.Height;
            boss.Numbers = new[] { boss.Rect.MiddleX - boss.Rect.Width * larger / 2, boss.Rect.Y, boss.Rect.Width * larger, boss.Rect.Height * larger };
            return boss;
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Stage", "panel", "top", 20, 166, 1040, 182, e => (e.Text, e.Text2) = (Stages.Name(Desk, Stage), words.Text(TextIds.SearchCost, ("energy", Energy))));
            yield return Boss();
            for (var i = 0; i < Most; i++)
                foreach (var e in Column(i)) yield return e;
            var (title, about) = Says();
            var isWait = _search?.State == SearchState.Waiting || _search?.State == SearchState.Connecting;
            // As high as its words need.
            var lines = Math.Max(2, about.Split('\n').Sum(line => (line.Length + 51) / 52));
            yield return Make.Part("Says", "panel", "top", 60, 1176 + More, 960, isWait ? IsOffered ? 392 : 440 : 134 + 50 * lines, e => (e.Text, e.Text2) = (title, isWait ? null : about));
            if (!isWait) yield break;
            // How long already, and how far it is until he can start in any case.
            var waited = _search?.WaitedMs ?? 0;
            yield return Make.Text("Waited", "top", 100, 1272 + More, 880, 130, Written.Clock(TimeSpan.FromSeconds((int)(waited / 1000))), "battle", "center");
            if (!IsOffered) yield return Until();
            yield return Make.Text("About", "top", 100, (IsOffered ? 1430 : 1480) + More, 880, 122, about, "body", "center", true);
            if (!IsOffered) yield return Make.Part("Stop", "second-button", "over", 300, 1892, 480, 132, e => e.Text = words.Text(TextIds.StopSearch));
            else yield return Make.Part("Wait", "second-button", "over", 800, 1892, 262, 132, e => e.Text = words.Text(TextIds.KeepLooking));
        }

        /// <summary>How far it is until the next offer. It is not there while there is one.</summary>
        private Element Until()
        {
            var every = Math.Max(1f, Numbers?.OfferAfterMs ?? 1);
            return Make.Part("Until", "progress-bar", "top", 100, 1392 + More, 880, 84, e => (e.Text, e.Value, e.Tint) = ("", _search?.Fills == true ? 1 : (_search?.WaitedMs ?? 0) % every / every, "progress"));
        }

        private IEnumerable<Element> Column(int seat)
        {
            var words = Desk.Words;
            var x = First + Step * seat;
            var mine = seat == 0 ? Units().Select(Desk.Player.Unit).FirstOrDefault(u => u != null) : null;
            if (mine != null)
                yield return Make.Part("Unit/0", "unit-card", "top", x, 386, Wide, 339, e =>
                    (e.Means, e.Form, e.Art, e.Icon, e.Text) = (mine.Id.ToString(), "team", Things.Figure(mine.Unit), Things.ElementOf(Desk.Config, mine.Unit), words.Text(TextIds.Level, ("level", mine.Level))));
            else
            {
                var found = _search?.State == SearchState.Found && seat < (_search.Found?.Players ?? Most);
                var borrowed = (_search?.Fills == true || IsOffered) && !found;
                foreach (var e in RoomPlaces.FreeSeat("Seat/" + seat, seat, x, words.Text(borrowed ? TextIds.Borrowed : found ? TextIds.SeatFound : TextIds.SeatFree))) yield return e;
            }
            yield return Make.Part("Player/" + seat, "name-plate", "top", x, 729, Wide, 49, e =>
                (e.Text, e.Role, e.Tint) = (seat == 0 ? words.Text(TextIds.SeatYou, ("seat", 1)) : RoomPlaces.Seat(Desk, seat), "label", RoomPlaces.Colors[seat % RoomPlaces.Colors.Length]));
        }

        private (string Title, string About) Says()
        {
            var words = Desk.Words;
            if (_search == null) return _late ? (words.Text(TextIds.TooLate), words.Text(TextIds.TooLateAbout))
                : _noEntry != null ? (words.Text(TextIds.SearchOver), RoomPlaces.Why(Desk, _noEntry) ?? words.Text(Menu.TextIds.TroubleBody))
                : (words.Text(TextIds.OnceMore), words.Text(TextIds.OnceMoreAbout));
            switch (_search.State)
            {
                case SearchState.Lost: return (words.Text(TextIds.Lost), words.Text(TextIds.SearchLost));
                case SearchState.Found when _tried > 0: return (words.Text(TextIds.Lost), words.Text(TextIds.FoundLost));
                case SearchState.Found: return (words.Text(TextIds.SearchFound), words.Text(TextIds.SearchFoundAbout));
                case SearchState.Ended:
                    var why = _search.Off?.Text ?? RoomPlaces.Why(Desk, _search.Ended!) ?? words.Text(Menu.TextIds.TroubleBody);
                    if (_search.PauseMs > 0) why += "\n" + words.Text(TextIds.SearchPause, ("time", Written.Clock(TimeSpan.FromMilliseconds(_search.PauseMs))));
                    return (words.Text(TextIds.SearchOver), why);
                default:
                    // It is offered again and again, each time so much later.
                    var every = Math.Max(1, Numbers?.OfferAfterMs ?? 1);
                    var after = ("time", (object)Written.Clock(TimeSpan.FromMilliseconds(((int)(_search.WaitedMs / every) + 1L) * every)));
                    return _search.Fills ? (words.Text(TextIds.Starting), words.Text(TextIds.BorrowedComes))
                        : _search.Offered ? (words.Text(TextIds.NobodyYet), words.Text(TextIds.NobodyYetAbout))
                        : (words.Text(TextIds.Searching), words.Text(TextIds.SearchingAbout, after));
            }
        }

        private long[] Units() => _units ?? (Desk.Player.Loaded ? RoomPlaces.Team(Desk, Most) : Array.Empty<long>());

        // ---- What happens by itself

        public override Task LoadAsync()
        {
            if (_began) return Task.CompletedTask; // he comes back to it
            Begin();
            return Task.CompletedTask;
        }

        private void Begin()
        {
            if (Looks || !Stands || !Desk.Player.Loaded) return;
            _began = true;
            if (QuestPlaces.IsShut(Desk, Stage)) return;
            if (!(RoomPlaces.RaidOf(Desk, Stage) is { } raid))
            {
                (_search, _noEntry) = (null, RoomsErrorCodes.RaidClosed);
                Show();
                return;
            }
            if (QuestPlaces.IsShort(Desk, Stage)) return; // anybody can become the host
            (_late, _noEntry, _tried, _again, _left) = (false, null, 0, 0, false);
            _search = new StrangerSearch(Desk.Server, raid.Id, Units(), (IReadOnlyList<string>?)Numbers?.Regions ?? Array.Empty<string>());
            Show();
        }

        public override void Tick(float milliseconds)
        {
            if (_search == null)
            {
                if (!_began && Desk.Player.Loaded) Begin();
                return;
            }
            var fresh = _search.Tick(milliseconds);
            if (_search.TakeFault() is { } fault) RoomPlaces.Trouble(Desk, fault, Stands);
            if (_room != null) Arrive(milliseconds);
            else if (_search.State == SearchState.Found && !_enters && (_again -= milliseconds) <= 0) EnterAsync();
            if (fresh) Show();
            else if (_search?.State == SearchState.Waiting && !IsOffered) Change(Until()); // it goes on without a jump
        }

        /// <summary>The room holds his seat for some seconds. When the line breaks now, it is tried again until the server says how it is.</summary>
        private async void EnterAsync()
        {
            _enters = true;
            var (session, search) = (new RoomSession(Desk.Server), _search);
            try
            {
                var sits = await session.OpenAsync();
                if (_left || search != _search)
                {
                    _ = session.LeaveAsync(sits);
                    return;
                }
                if (sits) _room = session;
                else GiveUp(null);
            }
            catch (Exception e) when (RoomSession.IsLine(e))
            {
                if (_left || search != _search) return;
                if (e is RpcException rpc && ServerFaults.Of(rpc) == ServerFault.Refused && ServerFaults.CodeOf(rpc) is { } code && code != ErrorCodes.TryAgain && code != ErrorCodes.TooManyRequests) GiveUp(code);
                else _again = RoomSession.Pauses[Math.Min(_tried++, RoomSession.Pauses.Length - 1)];
            }
            catch (Exception e)
            {
                if (_left || search != _search) return;
                RoomPlaces.Trouble(Desk, e, Stands);
                GiveUp(null);
            }
            finally { _enters = false; }
            Show();
        }

        private void Arrive(float milliseconds)
        {
            var room = _room!;
            room.Tick(milliseconds);
            if (room.Closed is { } code)
            {
                GiveUp(code == RoomsErrorCodes.NoRoom ? null : code);
                Show();
            }
            else if (room.Room != null)
            {
                if (Desk.PopUp is UnitsPopUp open) Desk.Close(open);
                _search?.Arrived();
                (_room, _search) = (null, null); // first: this page is covered now, and it is not he who goes
                if (!Desk.Go(new RoomPage(room, false))) _ = room.LeaveAsync(); // he is on his way somewhere else
            }
        }

        /// <param name="code">Null: the seat or the room is gone.</param>
        private void GiveUp(string? code)
        {
            _search?.Arrived(); // there is no seat to give back
            (_search, _room, _late, _noEntry) = (null, null, code == null, code);
        }

        // ---- What the player does

        public override void Tapped(string id)
        {
            if (id == "Stop") Desk.Back();
            else if (id == "Wait") _ = Told(_search?.AnswerAsync(false));
            else if (id == "Unit/0") Choose();
            else if (id != MenuFrame.Main) return;
            else if (IsOffered)
            {
                // It costs energy if he is the host, and that he is when he starts alone.
                if (!QuestPlaces.IsShort(Desk, Stage)) _ = Told(_search!.AnswerAsync(true));
            }
            else if (IsLost)
            {
                _search!.TryNow();
                _again = 0;
            }
            else if (MainReady)
            {
                if (_search is { State: SearchState.Ended }) _search = null;
                Begin();
            }
        }

        private async Task Told(Task? answer)
        {
            if (answer != null) await answer;
            Show();
        }

        private void Choose()
        {
            if (_search?.State == SearchState.Found || _search?.Fills == true) return;
            Desk.Open(new UnitsPopUp(Units(), 1, Most, units =>
            {
                // All of them can be needed, when too few people and too few heroes to borrow are there.
                _units = RoomPlaces.Full(Desk, units, Most);
                _ = Told(_search?.ChooseAsync(_units));
                Show();
            }));
        }

        // ---- The way out

        /// <summary>He goes on somewhere else, by whatever way: nobody waits in a line that he does not see.</summary>
        public override void Covered() => End();

        public override void Left() => End();

        private void End()
        {
            _left = true;
            if (_room != null) _ = _room.LeaveAsync();
            else if (_search != null && !_enters) _ = _search.StopAsync();
            else _search?.Arrived(); // what is on its way into the room leaves by itself
            (_room, _search) = (null, null);
        }
    }
}
