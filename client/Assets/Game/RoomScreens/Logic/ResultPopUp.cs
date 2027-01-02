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

namespace Game.RoomScreens
{
    /// <summary>
    /// How the fight ended and what this player got. It lies over the room and stays until he closes it, also when somebody else is
    /// back in the lobby already. All of it is said by the server: over the live line, or when that one is gone by GetLastRoomFight.
    /// </summary>
    public sealed class ResultPopUp : MenuPopUp
    {
        /// <summary>So long it waits for the word over the live line, and between its questions.</summary>
        public const float AsksAfterMs = 4000;

        /// <summary>The button on the row of somebody, and a part of it.</summary>
        private const string Ask = "/Ask";

        private const int Row = 5, MostThings = 10, MostPeople = 3;
        /// <summary>From one row of the people to the next a finger has room. The last one stands right over the buttons.</summary>
        private const float PeopleFrom = 1486, PeopleStep = 124;

        /// <summary>What somebody is praised for, as a sign.</summary>
        private static readonly Dictionary<RoomPraiseKind, (string Icon, string Tint)> Signs = new Dictionary<RoomPraiseKind, (string, string)>
        {
            [RoomPraiseKind.Company] = ("heart", "danger"),
            [RoomPraiseKind.Damage] = ("blade", "physical"),
            [RoomPraiseKind.Healing] = ("heal", "heal"),
            [RoomPraiseKind.Breaking] = ("target_foe", "energy"),
            [RoomPraiseKind.Covering] = ("shield", "defense"),
            [RoomPraiseKind.Chaining] = ("star", "support"),
            [RoomPraiseKind.Enduring] = ("guard", "element_earth"),
        };

        private readonly RoomSession _session;
        private readonly Guid _fight;
        private readonly string _stage;
        private readonly bool _host;
        private readonly int _ticks;
        private readonly Action? _again;
        private readonly HashSet<Guid> _asked = new HashSet<Guid>();
        private readonly Dictionary<int, string> _heroes = new Dictionary<int, string>();
        private RoomOutcome _outcome;
        private RoomReward? _reward;
        private int _back;
        private float _since;
        private bool _asks, _done;

        /// <param name="host">He paid, so the energy of a fight that was not won comes back to him.</param>
        /// <param name="again">Null: there is no room any more to do it in.</param>
        public ResultPopUp(RoomSession session, RoomResult result, string stage, bool host, Action? again)
        {
            (_session, _fight, _stage, _outcome, _host, _again) = (session, result.Fight, stage, result.Outcome, host, again);
            _ticks = session.Result?.Fight == _fight ? session.EndTick : 0;
            // Now: as soon as somebody taps Again the room forgets the fight, and he still reads.
            foreach (var unit in session.Fight?.Info.Units ?? Array.Empty<BattleUnit>())
                if (unit.UnitSlot == 0) _heroes[unit.PlayerSlot] = unit.Unit;
            foreach (var seat in session.Room?.Seats ?? Array.Empty<RoomSeat>())
                if (seat.Units.Length > 0 && !_heroes.ContainsKey(seat.Number)) _heroes[seat.Number] = seat.Units[0].Unit;
            _done = Knows();
            if (_outcome == RoomOutcome.Running) _since = AsksAfterMs; // nothing more comes over the live line, so it asks at once
        }

        /// <summary>Nothing more is to come.</summary>
        private bool Knows() => _outcome switch
        {
            RoomOutcome.Won => _reward != null,
            RoomOutcome.Lost => _reward != null && !_host, // his energy comes back
            RoomOutcome.Cancelled => !_host,
            _ => false,
        };

        private bool TimeWasOver => Quests.Stages.TimeWasOver(Desk, _ticks);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var title = _outcome switch { RoomOutcome.Won => TextIds.Won, RoomOutcome.Lost => TimeWasOver ? TextIds.TimeOver : TextIds.LostGame, RoomOutcome.Cancelled => TextIds.Cancelled, _ => _again == null ? TextIds.Over : TextIds.FightOver };
            yield return Make.Part("Box", "pop-up", "middle", 40, 290, 1000, 1760, e => (e.Text, e.Role) = (words.Text(title), _outcome == RoomOutcome.Won ? "name_light" : "title")); // a win in gold, as large as its plate
            yield return Make.Text("Fought", "middle", 90, 442, 900, 60, Quests.Stages.Name(Desk, _stage), "section", "center");
            var notes = Notes().ToArray();
            var people = People();
            var peopleAt = PeopleFrom + PeopleStep * (MostPeople - people.Length);
            // What is left of the sheet stands between its parts. The buttons stay where they are: what comes later must not push them under a finger.
            // Those who did it stand there, unless so much was won that there is no room for them.
            var heroes = (_reward?.Praises ?? Array.Empty<RoomPraise>()).All(p => _heroes.ContainsKey(p.Seat)) && Height(notes, true) <= peopleAt - 66 - 514;
            var gap = Math.Max(0, Math.Min(110, (peopleAt - 66 - 514 - Height(notes, heroes)) / 4));
            if (people.Length > 0) yield return Make.Text("Met", "middle", 90, peopleAt - 66, 900, 56, words.Text(TextIds.FoughtWith), "section", "center");
            var y = 514f + gap / 4;
            var praises = _reward?.Praises ?? Array.Empty<RoomPraise>();
            for (var i = 0; i < praises.Length; i++)
            {
                var (praise, x) = (praises[i], 540 - 116 * praises.Length + 232 * i);
                var (icon, tint) = Signs.TryGetValue(praise.Kind, out var sign) ? sign : ("star", "star");
                yield return Make.Part("Praise/" + i + "/Who", "name-plate", "middle", x + 6, y, 220, 49, e => (e.Text, e.Role, e.Tint) = (Who(praise), "label", RoomPlaces.Colors[praise.Seat % RoomPlaces.Colors.Length]));
                var amount = praise.Amount > 0 ? Written.Number(praise.Amount, 10_000_000) : null;
                var at = y + 58;
                if (heroes)
                {
                    var hero = _heroes[praise.Seat];
                    yield return Make.Part("Praise/" + i, "unit-card", "middle", x + 10, at, 212, 280, e => (e.Means, e.Form, e.Art, e.Icon, e.Text) = (hero, "team", Game.Menu.Things.Figure(hero), Game.Menu.Things.ElementOf(Desk.Config, hero), amount));
                    if (amount != null) yield return Make.Text("Praise/" + i + "/Unit", "middle", x + 20, at + 220, 192, 44, words.Text(TextIds.PraiseUnit + praise.Kind), "small", "center");
                    yield return Make.Part("Praise/" + i + "/Sign", "art", "middle", x + 146, at + 12, 66, 66, e => e.Art = "icon_" + icon);
                    at += 284;
                }
                else
                {
                    yield return Make.Part("Praise/" + i, "item-card", "middle", x + 41, at, 150, 150, e => (e.Means, e.Icon, e.Tint, e.Text) = (praise.Kind.ToString(), icon, tint, amount));
                    at += 154;
                }
                yield return Make.Text("Praise/" + i + "/Is", "middle", x + 4, at, 224, 76, words.Text(TextIds.Praise + praise.Kind), "label", "center", true);
            }
            if (praises.Length > 0) y += PraiseHigh(heroes) + gap;
            if (_reward is { } reward && _outcome == RoomOutcome.Won)
            {
                var things = Things(reward);
                for (var i = 0; i < things.Length; i++)
                {
                    var (id, count) = things[i];
                    yield return Make.Part("Drop/" + i, "item-card", "middle", 540 - 93 * Math.Min(Row, things.Length - i / Row * Row) + 9 + 186 * (i % Row), y + 180 * (i / Row), 168, 168, e =>
                    {
                        Game.Menu.Things.Show(Desk.Config, e, id);
                        (e.Means, e.Tint, e.Text) = (id, Game.Menu.Things.Card(id), words.Text(TextIds.Count, ("count", Written.Number(count, 100_000))));
                    });
                }
                y += 180 * ((things.Length + Row - 1) / Row) + 6 + gap * .75f;
                if (reward.Rank is { } rank)
                {
                    yield return Make.Text("Rank", "middle", 90, y, 900, 56, words.Text(TextIds.Rank, ("rank", rank.After.Rank), ("xp", Written.Number(rank.Gained))), "label", "center");
                    y += 60;
                }
            }
            yield return Make.Text("Notes", "middle", 90, y, 900, Math.Min(250, peopleAt - 70 - y), string.Join("\n", notes), "body", "center", true);
            for (var i = 0; i < people.Length; i++)
            {
                var (met, top) = (people[i], peopleAt + PeopleStep * i);
                yield return Make.Part("Met/" + i, "list-row", "middle", 80, top, 920, 102, e => (e.Means, e.Form, e.Icon, e.Text) = (met.Id.ToString(), met.Name == "" ? "button" : "", "friend", met.Name == "" ? PlayerNames.Short(words, "", met.Tag) : null));
                if (met.Name != "") // two lines of a row need more height than there is
                {
                    yield return Make.Text("Met/" + i + "/Name", "middle", 186, top + 13, 386, 42, PlayerNames.Plain(met.Name), "label");
                    yield return Make.Text("Met/" + i + "/Digits", "middle", 186, top + 55, 386, 36, "#" + PlayerNames.Digits(met.Tag), "small");
                }
                if (met.IsFriend || _asked.Contains(met.Id)) yield return Make.Text("Met/" + i + "/Is", "middle", 600, top + 22, 326, 58, words.Text(met.IsFriend ? TextIds.IsFriend : TextIds.Asked), "label", "right");
                else yield return Make.Part("Met/" + i + Ask, "second-button", "middle", 580, top + 7, 352, 88, e => (e.Means, e.Text) = (met.Id.ToString(), words.Text(TextIds.Ask)));
            }
            var both = _again != null;
            yield return Make.Part("Close", "second-button", "middle", both ? 110 : 330, 1876, both ? 410 : 420, 130, e => e.Text = words.Text(TextIds.Done));
            if (both) yield return Make.Part("Again", "main-button", "middle", 560, 1876, 410, 130, e => e.Text = words.Text(TextIds.Again));
        }

        private static float PraiseHigh(bool heroes) => heroes ? 424 : 292;

        /// <summary>About what stands between the title and the people.</summary>
        private float Height(string[] notes, bool heroes)
        {
            var won = _reward != null && _outcome == RoomOutcome.Won;
            return (_reward?.Praises.Length > 0 ? PraiseHigh(heroes) : 0) + (won ? 180 * ((Things(_reward!).Length + Row - 1) / Row) + 6 + (_reward!.Rank != null ? 60 : 0) : 0) + notes.Sum(note => note.Length > 48 ? 110 : 55);
        }

        /// <summary>The seat, and whose it was: by now somebody else can sit there.</summary>
        private string Who(RoomPraise praise) => _session.Room?.You == praise.Seat ? Desk.Words.Text(TextIds.SeatYou, ("seat", praise.Seat + 1)) : Desk.Words.Text(TextIds.SeatOther, ("seat", praise.Seat + 1), ("tag", PlayerNames.Digits(praise.Tag)));

        private MetInfo[] People() => _reward?.First.People.Take(MostPeople).ToArray() ?? Array.Empty<MetInfo>();

        /// <summary>Drops, the bonus of Luck, and what a raid gives of its own, the same things together. A copy that was sold at once is among the drops.</summary>
        private static (string Id, long Count)[] Things(RoomReward reward)
        {
            var drops = reward.Loot.Own.Concat(reward.Loot.Luck).Where(t => t.Kind != DropKind.Nothing).Select(t => (t.Id, Count: (long)t.Count)).ToList();
            var known = new HashSet<string>(drops.Select(d => d.Id));
            var more = reward.Received.Lines.Where(l => !known.Contains(l.Id)).Concat(reward.Raid?.Received.Lines ?? Array.Empty<ReceivedLine>()).Select(l => (l.Id, l.Count))
                .Concat(reward.First.Gives.Select(g => (Id: g.Item, Count: (long)g.Count)));
            return drops.Concat(more).GroupBy(t => t.Id).Select(g => (g.Key, g.Sum(t => t.Count))).Take(MostThings).ToArray();
        }

        private IEnumerable<string> Notes()
        {
            var words = Desk.Words;
            if (_outcome == RoomOutcome.Lost) yield return TimeWasOver ? words.Text(TextIds.TimeOverAbout, ("minutes", Desk.Config.Combat.Battle.TimeLimitMs / 60_000)) : words.Text(TextIds.LostGameAbout);
            else if (_outcome == RoomOutcome.Cancelled) yield return words.Text(TextIds.CancelledAbout);
            else if (_reward == null) yield return words.Text(TextIds.Counting);
            if (_back > 0) yield return words.Text(TextIds.EnergyBack, ("energy", _back));
            if (!(_reward is { } reward)) yield break;
            // Whoever fought together has met, also after a defeat.
            if (reward.First.Gives.Length > 0) yield return words.Text(TextIds.First, ("things", string.Join(", ", reward.First.Gives.Select(g => Quests.Stages.Thing(Desk, g.Item, g.Count)))));
            if (reward.Rank is { } rank && rank.After.Rank > rank.Before.Rank) yield return words.Text(TextIds.RankUp, ("rank", rank.After.Rank));
            if (reward.Loot.Halved || reward.Raid?.Halved == true) yield return words.Text(TextIds.Halved);
            if (reward.Sold != null) yield return words.Text(TextIds.Sold, ("count", reward.Sold.Items.Sum(i => i.Count)), ("gold", Written.Number(reward.Sold.Gold)));
            if (reward.Received.Lines.Any(l => l.MailId != 0)) yield return words.Text(TextIds.InMail);
        }

        public override void Tick(float milliseconds)
        {
            if (_reward == null && _session.Reward is { } reward && reward.Fight == _fight) Take(reward, true);
            if (_done || _asks) return;
            _since += milliseconds;
            if (_since >= AsksAfterMs) _ = AskAsync();
        }

        /// <summary>Nothing came over the live line: it was away, or the server had to make up for something. Again and again, until all is told.</summary>
        private async Task AskAsync()
        {
            (_asks, _since) = (true, 0);
            try
            {
                var last = (await Desk.Server.Service<IRoomService>().GetLastRoomFight()).Last;
                if (last == null || last.Fight != _fight)
                {
                    _done = true; // a newer one, or none: this one will not be told any more
                    return;
                }
                if (last.Outcome != RoomOutcome.Running) _outcome = last.Outcome;
                if (_reward == null && last.Reward != null) Take(last.Reward, false);
                var more = last.EnergyBack > _back;
                _back = last.EnergyBack;
                _done = last.Outcome != RoomOutcome.Running && !last.RewardComes && !last.EnergyComes;
                if (more) Desk.Refresh(); // the energy in the top bar
                Show();
            }
            catch (RpcException) { } // the next one, in a moment
            finally { _asks = false; }
        }

        /// <summary>Somebody has another name by now, or none.</summary>
        private async Task LookAgainAsync()
        {
            try
            {
                var last = (await Desk.Server.Service<IRoomService>().GetLastRoomFight()).Last;
                if (last == null || last.Fight != _fight || last.Reward == null || _reward == null) return;
                _reward.First.People = last.Reward.First.People;
                Show();
            }
            catch (RpcException) { } // the names of before stay, and the player was told
        }

        /// <param name="live">It comes at this moment. An older one says how much there was then, so the server is asked how much there is now.</param>
        private void Take(RoomReward reward, bool live)
        {
            _reward = reward;
            if (live) Give(reward);
            else Desk.Refresh();
            _done |= Knows();
            Show();
        }

        /// <summary>In the order in which the server gave it: the last balance is the newest.</summary>
        private void Give(RoomReward reward)
        {
            var player = Desk.Player;
            player.Take(reward.Received);
            if (reward.Raid != null) player.Take(reward.Raid.Received);
            if (reward.First.Balances != null) player.Take(reward.First.Balances);
            foreach (var unit in reward.Units) player.Take(unit);
            if (reward.Rank != null) player.Take(reward.Rank);
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Again")
            {
                Desk.Close(this);
                _again?.Invoke();
            }
            else if (id.StartsWith("Drop/", StringComparison.Ordinal))
            {
                var (thing, count) = Things(_reward!)[int.Parse(id.Substring(5))];
                Desk.Open(new MessagePopUp(Game.Menu.Things.Name(Desk.Words, thing), Desk.Words.Text(TextIds.Count, ("count", Written.Number(count))), Desk.Words.Text(Menu.TextIds.Close)));
            }
            else if (id.StartsWith("Praise/", StringComparison.Ordinal))
            {
                var praise = _reward!.Praises[int.Parse(id.Substring(7))];
                Desk.Open(new MessagePopUp(Who(praise) + ": " + Desk.Words.Text(TextIds.Praise + praise.Kind), Desk.Words.Text(TextIds.PraiseAbout + praise.Kind, ("amount", Written.Number(praise.Amount))), Desk.Words.Text(Menu.TextIds.Close)));
            }
            else if (id.EndsWith(Ask, StringComparison.Ordinal))
            {
                var met = People()[int.Parse(id.Split('/')[1])].Id;
                _ = Desk.ChangeAsync(new AskFriendRequest { RequestId = Guid.NewGuid(), MetId = met }, (server, r) => server.Service<IFriendService>().AskFriend(r), reply =>
                {
                    _asked.Add(met);
                    Show();
                });
            }
            else if (id.StartsWith("Met/", StringComparison.Ordinal))
            {
                var met = People()[int.Parse(id.Substring(4))];
                new NameReport(Desk, NamePlace.Friends, met.Id, met.Name, met.Tag, () => _ = LookAgainAsync()).Open(Desk.Words.Text(MenuPages.TextIds.MetInBattle));
            }
        }
    }
}
