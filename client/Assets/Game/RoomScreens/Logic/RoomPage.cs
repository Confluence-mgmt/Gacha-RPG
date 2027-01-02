using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.Quests;
using Game.UiKit;
using Grpc.Core;
using Written = Game.Menu.Written;

namespace Game.RoomScreens
{
    /// <summary>
    /// The room, from the first seat to the results and again: four columns, one for each player, stickers and quick words below. It
    /// shows what the server says and asks for the rest. Measures: README.md.
    /// </summary>
    public sealed class RoomPage : MenuPage
    {
        /// <summary>So long a piece of news stands in the line below the columns.</summary>
        public const float NewsMs = 4000;

        /// <summary>So long the main button takes no tap after it began to mean something else, whoever did that: a finger that comes down again must not stop what it has just started, or pay for what it never read.</summary>
        public const float RestsMs = 600;

        private const float First = 5, Step = 271, Wide = 257;

        private readonly RoomSession _session;
        private bool _back, _free, _asks, _sends, _sent, _due, _away, _byHand, _look;
        private string? _drawer;
        private RoomInfo? _was;
        private long[]? _mine;
        private string? _news;
        private float _newsLeft;
        private int _shown = -1;
        private Guid _ended, _seen;
        private string? _means;
        private float _rests;

        /// <param name="back">He sat in it before, and comes back.</param>
        public RoomPage(RoomSession session, bool back) => (_session, _back) = (session, back);

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override string? Ground => BrightGround;
        public override bool HasTopBar => false;

        /// <summary>The drawer lies over Back and the main button, as in the recording.</summary>
        public override bool HasBack => _drawer == null && (_session.Line != RoomLine.Closed || CanGoOn);

        public override string? Main
        {
            get
            {
                if (_session.Line == RoomLine.Closed) return Desk.Words.Text(CanGoOn ? TextIds.GoOnHere : TextIds.Back);
                if (_session.Line == RoomLine.Lost) return Desk.Words.Text(TextIds.TryNow);
                if (_drawer != null || !(_session.Room is { } room)) return null;
                switch (room.Stage)
                {
                    case RoomStage.Lobby when room.Gathers: return null;
                    case RoomStage.Lobby: return Desk.Words.Text(_session.You?.Ready == true ? TextIds.NotReady : _session.IsHost && Waited(room).All(s => s.Number == room.You) ? TextIds.Start : TextIds.Ready);
                    case RoomStage.Countdown: return _session.IsHost && !room.Gathers ? Desk.Words.Text(TextIds.Stop) : null;
                    case RoomStage.Fighting: return MayWatch ? Desk.Words.Text(TextIds.ToTheFight) : null;
                    case RoomStage.Results: return Desk.Words.Text(TextIds.Again);
                    default: return null;
                }
            }
        }

        public override bool MainReady => !_asks && _rests <= 0 && Main == _means && (_session.Line != RoomLine.Open || _session.Room?.Stage != RoomStage.Lobby || HasUnits);

        /// <summary>As many as come along as the room is now. That changes when somebody goes.</summary>
        private bool HasUnits => _session.You is { } you && you.Units.Length > 0 && you.Units.Length >= you.Brings;

        /// <summary>The seat is only on another phone, or this one was signed out: it can take the seat back.</summary>
        private bool CanGoOn => _session.Closed == RoomsErrorCodes.OtherPhone || _session.Closed == ErrorCodes.NotLoggedIn;

        /// <summary>He came back from the view of the fight, and it still runs.</summary>
        private bool MayWatch => RoomPlaces.ShowFight != null && _session.Fight is { } fight && fight.Info.Fight == _seen && !_away && !RoomFights.IsBroken(_seen);

        private string Stage => RoomPlaces.StageOf(Desk, _session.Room?.Raid ?? "");
        private int Most => Desk.Config.Combat.Battle.UnitsPerParty;

        private static IEnumerable<RoomSeat> Waited(RoomInfo room) => room.Seats.Where(s => !s.Ready).OrderBy(s => s.Number);

        // ---- What stands there

        public override IEnumerable<Element> Parts()
        {
            if (_session.Line == RoomLine.Closed)
            {
                yield return Ends();
                yield break;
            }
            if (!(_session.Room is { } room)) yield break;
            var words = Desk.Words;
            var energy = Stages.Row(Desk, Stage) is { } stage ? Stages.Cost(Desk, stage) : 0;
            yield return Make.Part("Stage", "panel", "top", 20, 166, 607, 182, e =>
                (e.Text, e.Text2) = (Stages.Name(Desk, Stage), words.Text(_session.IsHost ? TextIds.YouPay : TextIds.HostPays, ("energy", energy))));
            // Whoever comes into a room of the search comes through the search: its code opens nothing.
            var invites = room.Kind != RoomKind.Public;
            if (invites && room.Stage == RoomStage.Lobby) yield return Make.Part("Invite", "second-button", "top", 667, 162, 395, 94, e => (e.Icon, e.Text) = ("friend", words.Text(TextIds.Invite)));
            if (invites) yield return Make.Part("Code", "name-plate", "top", 667, 269, 395, 63, e => (e.Text, e.Role) = (room.Code, "section"));
            if (room.Kind == RoomKind.Public && room.Stage != RoomStage.Results || IsFight(room)) yield return RoomPlaces.Boss();
            for (var number = 0; number < Most; number++)
                foreach (var e in Column(room, number)) yield return e;
            // While the seconds count it stands below them on their strip: the answer to a report may come only then. And below "Here we go": on a tall phone both would lie in one place.
            var (at, top) = room.Stage == RoomStage.Countdown || room.Stage == RoomStage.Starting ? ("middle", 1246) : ("top", 1172);
            var news = Make.Text("News", at, 40, top, 1000, 52, _news ?? Waits(room), "section", "center");
            if (room.Stage != RoomStage.Countdown) yield return news;
            if (IsWithoutHealer(room)) yield return Make.Part("NobodyHeals", "name-plate", "bottom", 490, 1520, 570, 72, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.NobodyHeals), "section", "danger"));
            foreach (var e in Below(room)) yield return e;
            if (room.Stage == RoomStage.Countdown) yield return news;
        }

        /// <summary>It is only said, and stops nobody. In a room of the search nobody knows whom the server will lend, as long as a place is free.</summary>
        private bool IsWithoutHealer(RoomInfo room) => (room.Stage == RoomStage.Lobby || room.Stage == RoomStage.Countdown)
            && (room.Kind != RoomKind.Public || room.Seats.Length == Most) && RoomOffer.NobodyHeals(Desk.Config, Along(room).Values);

        /// <summary>By their seats, the kinds of all units that come along as the room is now.</summary>
        private Dictionary<int, string[]> Along(RoomInfo room) => room.Seats.ToDictionary(s => s.Number, s => s.Units.Take(Math.Max(1, Brings(room, s))).Select(u => u.Unit).ToArray());

        private IEnumerable<Element> Column(RoomInfo room, int number)
        {
            var words = Desk.Words;
            var x = First + Step * number;
            if (!(room.Seats.FirstOrDefault(s => s.Number == number) is { } seat))
            {
                if (room.Borrowed.FirstOrDefault(b => b.Seat == number) is { } lent)
                    foreach (var e in Lent(lent, x)) yield return e;
                else if (room.Kind == RoomKind.Public)
                {
                    if (room.Stage != RoomStage.Results)
                    {
                        foreach (var e in RoomPlaces.FreeSeat("Lent/" + number, number, x, words.Text(TextIds.Borrowed))) yield return e;
                        yield return Make.Part("Player/" + number, "name-plate", "top", x, 729, Wide, 49, e => (e.Text, e.Role, e.Tint) = (RoomPlaces.Seat(Desk, number), "label", RoomPlaces.Colors[number % RoomPlaces.Colors.Length]));
                    }
                }
                else if (room.Stage == RoomStage.Lobby)
                    yield return Make.Part("Free/" + number, "icon-button", "top", x, 386, Wide, 339, e => (e.Means, e.Icon, e.Text, e.Tint) = ("free", "plus", words.Text(TextIds.Invite), "tab"));
                yield break;
            }
            var you = number == room.You;
            var units = seat.Units.Take(Math.Max(1, Brings(room, seat))).ToArray();
            var crossed = _session.IsHost && !you && !room.Gathers && (room.Stage == RoomStage.Lobby || room.Stage == RoomStage.Countdown);
            yield return Make.Part("Unit/" + number, units.Length > 0 ? "unit-card" : "icon-button", "top", x, 386, Wide, 339, e =>
            {
                if (units.Length > 0) (e.Form, e.Art, e.Icon, e.Text) = ("team", Things.Figure(units[0].Unit), Things.ElementOf(Desk.Config, units[0].Unit), words.Text(TextIds.Level, ("level", units[0].Level)));
                else (e.Icon, e.Text, e.Tint) = ("units", words.Text(TextIds.Chooses), "tab");
                e.Means = seat.Tag + (units.Length > 0 ? " " + units[0].Unit : "");
                if (number == room.Host) (e.Flag, e.FlagTint) = (words.Text(TextIds.Host), "support");
                if (crossed) e.HitNumbers = new float[] { x, 490, Wide, 235 }; // below the room of the cross
            });
            var sign = !seat.Here ? room.Gathers ? TextIds.Coming : TextIds.Away : seat.Ready && room.Stage != RoomStage.Results ? TextIds.IsReady : null;
            if (sign != null)
                yield return Make.Part("Sign/" + number, "name-plate", "top", x, 558, Wide, 60, e => (e.Text, e.Role, e.Tint) = (words.Text(sign), "section", seat.Here ? "element_earth" : "off"));
            yield return Make.Part("Player/" + number, "name-plate", "top", x, 729, Wide, 49, e =>
                (e.Text, e.Role, e.Tint) = (you ? words.Text(TextIds.SeatYou, ("seat", number + 1)) : words.Text(TextIds.SeatOther, ("seat", number + 1), ("tag", PlayerNames.Digits(seat.Tag))), "label", RoomPlaces.Colors[number % RoomPlaces.Colors.Length]));
            if (seat.Name != "")
            {
                var name = PlayerNames.Plain(seat.Name);
                var role = PlayerNames.Role(Desk.Look, name, Wide, "number", "label", "small");
                yield return Make.Text("Name/" + number, "top", x, 775, Wide, 78, PlayerNames.Broken(Desk.Look, name, Wide, role), role, "center", true);
            }
            // What somebody says stands below his name: never over a figure.
            if (_session.Phrases.LastOrDefault(p => p.Seat == number && p.Age < Said.ShownMs) is { } said)
                yield return said.Phrase < RoomPlaces.Stickers
                    ? Make.Part("Says/" + number, "sticker", "top", x + Wide / 2 - 52, 852, 104, 104, e => (e.Means, (e.Icon, e.Tint)) = (seat.Tag.ToString(), RoomPlaces.Sticker(said.Phrase)))
                    : Make.Part("Says/" + number, "name-plate", "top", x, 852, Wide, 76, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.Phrase + said.Phrase), "section", "raised"));
            // Nor do these lie under the strip.
            for (var i = 1; i < units.Length && room.Stage != RoomStage.Countdown && room.Stage != RoomStage.Starting; i++)
            {
                var (unit, at) = (units[i], i - 1);
                yield return Make.Part("More/" + number + "/" + i, "unit-card", "top", x + 22 + 112 * (at % 2), 959 + 112 * (at / 2), 100, 100, e =>
                {
                    (e.Means, e.Art, e.Icon) = (seat.Tag + " " + unit.Unit, Things.Face(unit.Unit), Things.ElementOf(Desk.Config, unit.Unit));
                    // They stand close to each other. What a finger has goes on to the outside, and none takes anything of another one.
                    e.HitNumbers = new[] { x + 4 + 124 * (at % 2), 941 + 124 * (at / 2), 124, 124 };
                });
            }
            if (crossed)
                yield return Make.Part("Remove/" + number, "icon-button", "top", x + Wide - 70, 392, 64, 64, e =>
                {
                    (e.Form, e.Icon, e.Tint) = ("round", "close", "danger");
                    e.Means = seat.Tag.ToString(); // another one on this seat is not sent away
                    // It ends where the glass does, and the card takes no tap here.
                    e.HitNumbers = new[] { x + Wide - 119, 362, 124, 124 };
                });
        }

        /// <summary>In a room of the search borrowed heroes take the free places first, and the players bring more only when there are too few of those.</summary>
        private int Brings(RoomInfo room, RoomSeat seat) =>
            room.Kind != RoomKind.Public ? seat.Brings
            : _session.Fight is { } fight ? fight.Info.Units.Count(u => u.PlayerSlot == seat.Number)
            : 1;

        /// <summary>A hero that somebody lends who is not here. It says so, and whose it is.</summary>
        private IEnumerable<Element> Lent(RoomBorrowed lent, float x)
        {
            var words = Desk.Words;
            if (_session.Fight?.Info.Units.FirstOrDefault(u => u.PlayerSlot == lent.Seat) is { } unit)
                yield return Make.Part("Lent/" + lent.Seat, "unit-card", "top", x, 386, Wide, 339, e =>
                    (e.Means, e.Form, e.Art, e.Icon, e.Text, e.Text2) = (lent.Tag + " " + unit.Unit, "team", Things.Figure(unit.Unit), Things.ElementOf(Desk.Config, unit.Unit), words.Text(TextIds.Borrowed), lent.Name == "" ? "#" + PlayerNames.Digits(lent.Tag) : PlayerNames.Plain(lent.Name)));
            yield return Make.Part("Player/" + lent.Seat, "name-plate", "top", x, 729, Wide, 49, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.SeatOther, ("seat", lent.Seat + 1), ("tag", PlayerNames.Digits(lent.Tag))), "label", "off"));
        }

        private IEnumerable<Element> Below(RoomInfo room)
        {
            var words = Desk.Words;
            foreach (var (id, x, icon, text) in new[] { ("Say/log", 14, "chat", TextIds.Log), ("Say/stickers", 170, "heart", TextIds.Stickers), ("Say/words", 326, "mail", TextIds.Words) })
                yield return Make.Part(id, "icon-button", "bottom", x, 1484, 144, 144, e =>
                {
                    (e.Form, e.Icon, e.Text) = ("round", icon, words.Text(text));
                    if (_drawer == id) e.State = State.Selected;
                });
            if (_session.Line == RoomLine.Lost)
                yield return Make.Part("Line", "panel", "bottom", 60, 1640, 960, 232, e => (e.Text, e.Text2) = (words.Text(TextIds.Lost), words.Text(IsFight(room) ? TextIds.LostFight : TextIds.LostAbout)));
            else if (_drawer != null)
                foreach (var e in Drawer()) yield return e;
            else if (room.Stage == RoomStage.Fighting)
                yield return Make.Part("Fight", "panel", "bottom", 60, 1688, 960, 184, e => (e.Text, e.Text2) = (words.Text(TextIds.Fight), words.Text(MayWatch ? TextIds.FightLeft : TextIds.FightAbout)));
            else if (room.Stage == RoomStage.Lobby && !room.Gathers)
                yield return Make.Part("Units", "second-button", "over", 800, 1892, 262, 132, e => (e.Icon, e.Text) = ("units", words.Text(TextIds.Units)));
            if (room.Stage == RoomStage.Fighting && _session.Line != RoomLine.Lost && _drawer == null) yield return Make.Text("Fight/Clock", "bottom", 700, 1700, 296, 80, Clock(), "title", "right");
            if (room.Stage == RoomStage.Countdown)
            {
                yield return Make.Part("Count/Strip", "art", "middle", 0, 1010, 1080, 320, e => (e.Art, e.Tint) = ("band", "shade"));
                yield return Make.Text("Count/Words", "middle", 90, 1018, 900, 70, words.Text(TextIds.StartsIn), "section", "center");
                yield return Make.Text("Count", "middle", 340, 1072, 400, 200, Seconds().ToString(), "battle", "center");
            }
            else if (room.Stage == RoomStage.Starting) yield return Make.Text("Count/Words", "middle", 90, 1090, 900, 100, words.Text(TextIds.Starting), "title", "center");
        }

        private IEnumerable<Element> Drawer()
        {
            var words = Desk.Words;
            yield return Make.Part("Drawer", "panel", "bottom", 20, 1644, 1039, 556, e => e.Tint = "well");
            if (_drawer == "Say/stickers")
                for (var i = 0; i < RoomPlaces.Stickers; i++)
                {
                    var phrase = i;
                    yield return Make.Part("Phrase/" + i, "sticker", "bottom", 56 + 200 * (i % 5), 1674 + 178 * (i / 5), 164, 161, e => (e.Means, (e.Icon, e.Tint)) = (phrase.ToString(), RoomPlaces.Sticker(phrase)));
                }
            else if (_drawer == "Say/words")
                for (var i = RoomPlaces.Stickers; i < RoomPlaces.Phrases; i++)
                {
                    var (phrase, at) = (i, i - RoomPlaces.Stickers);
                    yield return Make.Part("Phrase/" + i, "second-button", "bottom", 56 + 490 * (at % 2), 1688 + 164 * (at / 2), 474, 132, e => (e.Means, e.Text) = (phrase.ToString(), words.Text(TextIds.Phrase + phrase)));
                }
            else
            {
                var last = _session.Phrases.Reverse().Take(9).Reverse().ToArray();
                if (last.Length == 0) yield return Make.Text("Log/None", "bottom", 60, 1880, 960, 70, words.Text(TextIds.LogNone), "quiet", "center");
                for (var i = 0; i < last.Length; i++)
                {
                    var (said, y) = (last[i], 1668f + 56 * i);
                    var text = words.Text(TextIds.Phrase + said.Phrase);
                    yield return Make.Part("Log/" + i + "/Who", "name-plate", "bottom", 48, y, 90, 48, e => (e.Text, e.Role, e.Tint) = (RoomPlaces.Seat(Desk, said.Seat), "small", RoomPlaces.Colors[said.Seat % RoomPlaces.Colors.Length]));
                    yield return Make.Text("Log/" + i, "bottom", 160, y, 860, 48, said.Phrase < RoomPlaces.Stickers ? words.Text(TextIds.LogSticker, ("words", text)) : text);
                }
            }
        }

        /// <summary>The room is over for this player: what happened, and the way on is the main button.</summary>
        private Element Ends()
        {
            var words = Desk.Words;
            var code = _session.Closed!;
            var about = words.HasText(TextIds.ClosedAbout + code) ? words.Text(TextIds.ClosedAbout + code) : RoomPlaces.Why(Desk, code) ?? words.Text(Menu.TextIds.TroubleBody);
            return Make.Part("Closed", "pop-up", "middle", 60, 800, 960, 560, e => (e.Text, e.Text2) = (words.Text(words.HasText(TextIds.Closed + code) ? TextIds.Closed + code : TextIds.Over), about));
        }

        private string? Waits(RoomInfo room)
        {
            if (room.Gathers && room.Stage == RoomStage.Lobby) return Desk.Words.Text(TextIds.Gathers);
            if (room.Stage != RoomStage.Lobby || room.Seats.Length < 2) return null;
            var waits = Waited(room).ToArray();
            return waits.Length == 0 ? null
                : waits.Length == 1 && waits[0].Number == room.You ? Desk.Words.Text(TextIds.WaitsHost)
                : Desk.Words.Text(TextIds.WaitsFor, ("seats", string.Join(", ", waits.Where(s => s.Number != room.You).Select(s => RoomPlaces.Seat(Desk, s.Number)))));
        }

        /// <summary>Everybody shall see it, and the host may stop it: no window about a player opens over it.</summary>
        private bool CountsDown => _session.Room?.Stage == RoomStage.Countdown;

        private static bool IsFight(RoomInfo room) => room.Stage == RoomStage.Fighting || room.Stage == RoomStage.Starting;
        private int Seconds() => Math.Max(1, (int)Math.Ceiling(_session.StartsInMs / 1000));
        private string Clock() => Written.Clock(TimeSpan.FromSeconds((_session.Fight?.Tick ?? 0) / Game.Sim.SimInfo.TicksPerSecond));

        // ---- What happens by itself

        public override void Tick(float milliseconds)
        {
            if (_free)
            {
                if (Stands) Desk.Back();
                return;
            }
            var fresh = _session.Tick(milliseconds);
            if (_session.TakeFault() is { } wrong) RoomPlaces.Trouble(Desk, wrong, Stands);
            if (_news != null && (_newsLeft -= milliseconds) <= 0) (_news, fresh) = (null, true);
            if (_session.Line == RoomLine.Closed) fresh |= IsOver();
            else if (_session.Room is { } room && room != _was)
            {
                Compare(_was, room);
                _was = room;
                _look = fresh = true;
            }
            if (_session.Room is { } now)
            {
                if (_session.Line == RoomLine.Open && now.Stage == RoomStage.Lobby && !now.Gathers && !_asks && Desk.Player.Loaded && (_due || !_sent && _session.You?.Units.Length == 0 || LacksOther(now))) Bring();
                var number = now.Stage == RoomStage.Countdown ? Seconds() : now.Stage == RoomStage.Fighting ? (_session.Fight?.Tick ?? 0) / Game.Sim.SimInfo.TicksPerSecond : -1;
                if (number != _shown) (_shown, fresh) = (number, true);
            }
            if (_session.Fight is { } fight && fight.Info.Fight != _seen && _session.Room?.Stage == RoomStage.Fighting)
            {
                _seen = fight.Info.Fight;
                Watch();
            }
            if (_session.Result is { } result && result.Fight != _ended && !(Desk.PopUp is ResultPopUp))
            {
                _ended = result.Fight;
                Desk.Open(new ResultPopUp(_session, result, Stage, _session.IsHost, Again));
            }
            else if (_session.Room is { Stage: RoomStage.Results } or { Stage: RoomStage.Lobby } && _seen != _ended && !(Desk.PopUp is ResultPopUp))
            {
                _ended = _seen; // it ended while the line was cut, and that is not told twice
                Desk.Open(new ResultPopUp(_session, new RoomResult { Fight = _ended, Outcome = RoomOutcome.Running }, Stage, _session.IsHost, Again));
            }
            var rested = _rests > 0;
            _rests -= milliseconds;
            fresh |= !Means() || rested && _rests <= 0; // it looks dull while it rests
            if (fresh) Show();
        }

        private void Watch()
        {
            _away = RoomPlaces.ShowFight?.Invoke(Desk, _session) == true;
            if (_away) Desk.Open(new LoadingPopUp());
        }

        /// <summary>Whether the main button still means what it did when the player could last read it.</summary>
        private bool Means()
        {
            var means = Main;
            if (means == _means) return true;
            (_means, _rests) = (means, RestsMs);
            return false;
        }

        /// <summary>What is new since the room said the last time how it is.</summary>
        private void Compare(RoomInfo? was, RoomInfo room)
        {
            var words = Desk.Words;
            if (_back) Tell(words.Text(TextIds.StillHere));
            _back = false;
            if (was == null) return;
            if (was.Stage != room.Stage)
            {
                if (room.Stage == RoomStage.Countdown) _drawer = null; // everybody shall see it, and the host may stop it
                // What they ask or say was true for the stage before.
                CloseOld(room.Stage == RoomStage.Countdown);
            }
            foreach (var seat in room.Seats)
                if (was.Seats.All(s => s.Number != seat.Number || s.Tag != seat.Tag)) Tell(words.Text(TextIds.Came, ("seat", seat.Number + 1)));
            foreach (var seat in was.Seats)
                if (room.Seats.All(s => s.Number != seat.Number || s.Tag != seat.Tag)) Tell(words.Text(TextIds.Went, ("seat", seat.Number + 1)));
            if (was.Host != room.Host)
            {
                if (room.Host != room.You) Tell(words.Text(TextIds.NewHost, ("seat", room.Host + 1)));
                else
                    Desk.Open(new MessagePopUp(words.Text(TextIds.NewHostYou), words.Text(TextIds.NewHostYouAbout, ("energy", Stages.Row(Desk, Stage) is { } stage ? Stages.Cost(Desk, stage) : 0)), words.Text(Menu.TextIds.Close)));
            }
            if (room.Problem is { } problem && room.Stage == RoomStage.Lobby && was.Stage != RoomStage.Lobby) Failed(problem, room);
        }

        /// <summary>The countdown ended, and no fight came of it. Nobody has paid.</summary>
        private void Failed(string problem, RoomInfo room)
        {
            var words = Desk.Words;
            if (problem == DailyErrorCodes.NotEnoughEnergy)
            {
                if (_session.IsHost && QuestPlaces.IsShort(Desk, Stage)) return;
                Desk.Open(new MessagePopUp(words.Text(TextIds.Problem), words.Text(_session.IsHost ? Menu.TextIds.Refused + problem : TextIds.ProblemEnergy), words.Text(Menu.TextIds.Close)));
                return;
            }
            if ((room.Off?.Text ?? RoomPlaces.Why(Desk, problem)) is { } why) Desk.Open(new MessagePopUp(words.Text(TextIds.Problem), why, words.Text(Menu.TextIds.Close)));
            else RoomPlaces.Fault(Desk, problem, Stands);
        }

        private bool _overSeen;

        /// <summary>Once, when the room ended for this player. How a fight that ran meanwhile went, the server knows without a room.</summary>
        private bool IsOver()
        {
            if (_overSeen) return false;
            _overSeen = true;
            _drawer = null;
            CloseOld(false);
            if (!Desk.Words.HasText(TextIds.ClosedAbout + _session.Closed) && RoomPlaces.Why(Desk, _session.Closed!) == null) RoomPlaces.Fault(Desk, _session.Closed!, Stands);
            if (!CanGoOn && _session.Fight is { } fight && fight.Info.Fight != _ended && _session.Closed != RoomsErrorCodes.Left)
            {
                _ended = fight.Info.Fight;
                Desk.Open(new ResultPopUp(_session, new RoomResult { Fight = _ended, Outcome = RoomOutcome.Running }, Stage, _session.IsHost, null));
            }
            return true;
        }

        /// <param name="people">Also the windows about another player. They are right in any stage, but nothing may lie over the countdown.</param>
        private void CloseOld(bool people)
        {
            if (Desk.PopUp is UnitsPopUp || Desk.PopUp is InvitePopUp || Desk.PopUp is SurePopUp { OfAReport: var report } && (people || !report) || people && (Desk.PopUp is ChoicesPopUp || Desk.PopUp is MessagePopUp { OfAReport: true })) Desk.Close(Desk.PopUp);
        }

        /// <summary>The answer to a report that comes only during the countdown.</summary>
        private bool InTheLine(string brief)
        {
            if (!CountsDown) return false;
            Tell(brief);
            Show();
            return true;
        }

        private void Tell(string news) => (_news, _newsLeft) = (news, NewsMs);

        // ---- What the player does

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Main)
            {
                if (Means() && _rests <= 0) Go();
            }
            else if (id == "Code" || id == "Invite" || id.StartsWith("Free/", StringComparison.Ordinal))
            {
                if (_session.Room is { } room) Desk.Open(new InvitePopUp(room.Code, room.Kind));
            }
            else if (id == "Units" || id == "Unit/" + _session.Room?.You) Choose();
            else if (id.StartsWith("Unit/", StringComparison.Ordinal))
            {
                // Somebody else. Without a name there is nothing to say about him that does not stand here.
                if (!CountsDown && _session.Room?.Seats.FirstOrDefault(s => id == "Unit/" + s.Number) is { Name: { Length: > 0 } } seat)
                    new NameReport(Desk, NamePlace.Room, Guid.Empty, seat.Name, seat.Tag, null, InTheLine).Open(Desk.Words.Text(MenuPages.TextIds.ReportSeat, ("seat", seat.Number + 1)));
            }
            else if (id.StartsWith("Lent/", StringComparison.Ordinal))
            {
                if (!CountsDown && _session.Room?.Borrowed.FirstOrDefault(b => id == "Lent/" + b.Seat) is { Name: { Length: > 0 } } lent)
                    new NameReport(Desk, NamePlace.Room, Guid.Empty, lent.Name, lent.Tag, null, InTheLine).Open(Desk.Words.Text(TextIds.SeatBorrowed, ("seat", lent.Seat + 1)));
            }
            else if (id.StartsWith("Say/", StringComparison.Ordinal))
            {
                _drawer = _drawer == id ? null : id;
                Show();
            }
            else if (id.StartsWith("Phrase/", StringComparison.Ordinal)) SayIt(int.Parse(id.Substring(7)));
            else if (id.StartsWith("Remove/", StringComparison.Ordinal))
            {
                var seat = int.Parse(id.Substring(7));
                var who = _session.Room?.Seats.FirstOrDefault(s => s.Number == seat)?.Tag;
                Desk.Open(new SurePopUp(Desk.Words.Text(TextIds.Remove, ("seat", seat + 1)), Desk.Words.Text(TextIds.RemoveAsk), Desk.Words.Text(TextIds.RemoveYes), () =>
                {
                    // Somebody else may sit there by now.
                    if (_session.Room?.Seats.FirstOrDefault(s => s.Number == seat)?.Tag == who) Ask(session => session.RemoveAsync(seat));
                }));
            }
        }

        private void Go()
        {
            if (_session.Line == RoomLine.Closed && !CanGoOn) _free = true; // the next Tick goes back
            else if (_session.Line != RoomLine.Open)
            {
                _overSeen = false;
                _session.TryNow();
                Show();
            }
            if (_session.Line != RoomLine.Open || !(_session.Room is { } room)) return;
            if (room.Stage == RoomStage.Results) Again();
            else if (room.Stage == RoomStage.Fighting && MayWatch) Watch();
            else if (room.Stage == RoomStage.Countdown && _session.IsHost) Ask(session => session.ReadyAsync(false));
            else if (room.Stage != RoomStage.Lobby || !(_session.You is { } you)) return;
            else if (!HasUnits) Choose();
            else if (you.Ready || !_session.IsHost || !QuestPlaces.IsShort(Desk, Stage)) Ask(session => session.ReadyAsync(!you.Ready));
        }

        private void Again()
        {
            if (_session.Room?.Stage == RoomStage.Results) Ask(session => session.AgainAsync());
        }

        /// <summary>
        /// Units come along by themselves, the ones that the room lacks first. So a guest has nothing to do but to say that he is ready.
        /// </summary>
        private async void Bring()
        {
            (_sent, _due, _look) = (true, false, false);
            var units = _mine = _byHand ? _mine! : Offer();
            if (units.Length > 0 && await AskAsync(session => session.ChooseAsync(units)) == null) _due = true; // it did not arrive
        }

        private long[] Offer() => _session.Room is { } room && _session.You is { } you
            ? RoomOffer.Make(Desk.Config, RoomPlaces.Team(Desk, int.MaxValue).Select(Desk.Player.Unit).Select(u => u!).ToArray(), Along(room), you.Number, Math.Max(1, Brings(room, you)), Most)
            : RoomPlaces.Team(Desk, Most);

        /// <summary>
        /// Somebody came, went or chose, and now the room lacks another one of his. Only instead of heroes that this page has offered itself: those
        /// that he chose here, in the search or before the app was closed stay. Not when he has said that he is ready, and not while somebody still chooses: that one may bring what is missing.
        /// </summary>
        private bool LacksOther(RoomInfo room)
        {
            if (!_look) return false;
            _look = false;
            if (!_sent || _byHand || !(_session.You is { Ready: false } you) || room.Seats.Any(s => s.Units.Length == 0)) return false;
            var now = Along(room)[you.Number];
            return !Offer().Take(now.Length).Select(id => Desk.Player.Unit(id)!.Unit).OrderBy(u => u, StringComparer.Ordinal).SequenceEqual(now.OrderBy(u => u, StringComparer.Ordinal));
        }

        /// <summary>Those that he has just chosen: they go with the next Tick that can send them.</summary>
        private void Bring(long[] units) => (_mine, _due, _byHand) = (units, true, true);

        private void Choose()
        {
            if (!(_session.Room is { Stage: RoomStage.Lobby, Gathers: false }) || _session.Line != RoomLine.Open) return;
            Desk.Open(new UnitsPopUp(_mine ?? RoomPlaces.Team(Desk, Most), Math.Max(1, _session.You?.Brings ?? 1), Most, Bring));
        }

        private void Ask(Func<RoomSession, Task<RoomAnswer?>> ask) => _ = AskAsync(ask);

        /// <summary>One at a time. Null: nobody knows whether it arrived, or it was not sent at all.</summary>
        private async Task<RoomAnswer?> AskAsync(Func<RoomSession, Task<RoomAnswer?>> ask)
        {
            if (_asks) return null;
            _asks = true;
            Show();
            RoomAnswer? answer;
            try { answer = await ask(_session); }
            catch (Exception e)
            {
                RoomPlaces.Trouble(Desk, e, Stands);
                return new RoomAnswer { Refused = ErrorCodes.Internal }; // the same once more would not help
            }
            finally
            {
                _asks = false;
                Show();
            }
            if (answer?.Refused is { } no && !_free) RoomPlaces.Refuse(Desk, no, answer.Off, Stands);
            return answer;
        }

        /// <summary>Beside everything else. Too fast, or not for this player: a line says so, and no sheet comes over the room.</summary>
        private async void SayIt(int phrase)
        {
            if (_sends || _session.Line != RoomLine.Open) return;
            _sends = true;
            RoomAnswer? answer = null;
            try { answer = await _session.SayAsync(phrase); }
            catch (Exception e) { RoomPlaces.Trouble(Desk, e, Stands); }
            finally { _sends = false; }
            if (!(answer?.Refused is { } no) || _free) return;
            if (RoomPlaces.Why(Desk, no) is { } why) Tell(why);
            else RoomPlaces.Fault(Desk, no, Stands);
            Show();
        }

        // ---- The way out

        /// <summary>Nobody goes by accident: the others wait for him, and in a fight it costs the reward.</summary>
        public override bool MayLeave()
        {
            if (_free) return true;
            if (_drawer != null)
            {
                _drawer = null;
                Show();
                return false;
            }
            var room = _session.Room;
            if (_session.Line == RoomLine.Closed || room == null || room.Stage == RoomStage.Results || room.Stage == RoomStage.Lobby && room.Seats.Length < 2)
            {
                GoAway();
                return true;
            }
            var words = Desk.Words;
            var about = IsFight(room) ? TextIds.LeaveFight : room.Kind == RoomKind.Public ? TextIds.LeaveGroup : room.Stage == RoomStage.Countdown ? TextIds.LeaveCountdown : TextIds.LeaveLobby;
            Desk.Open(new SurePopUp(words.Text(TextIds.Leave), words.Text(about), words.Text(TextIds.LeaveYes), GoAway));
            return false;
        }

        private void GoAway()
        {
            _free = true; // the next Tick goes back, if nobody else does
            _ = _session.LeaveAsync();
        }

        /// <summary>Another scene comes: the seat is held for a while, and whoever comes back in time is in it again.</summary>
        public override void Left()
        {
            if (!_free && !_away) _session.HangUp(); // the view of the fight goes on with this line
            _away = false;
        }
    }
}
