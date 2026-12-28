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

        private const int Row = 5, MostThings = 10, MostPeople = 3;

        private readonly RoomSession _session;
        private readonly Guid _fight;
        private readonly string _stage;
        private readonly bool _host;
        private readonly Action? _again;
        private readonly HashSet<Guid> _asked = new HashSet<Guid>();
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

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var title = _outcome switch { RoomOutcome.Won => TextIds.Won, RoomOutcome.Lost => TextIds.LostGame, RoomOutcome.Cancelled => TextIds.Cancelled, _ => _again == null ? TextIds.Over : TextIds.FightOver };
            yield return Make.Part("Box", "pop-up", "middle", 40, 440, 1000, 1460, e => e.Text = words.Text(title));
            yield return Make.Text("Fought", "middle", 90, 576, 900, 60, Quests.Stages.Name(Desk, _stage), "section", "center");
            var y = 650f;
            if (_reward is { } reward && _outcome == RoomOutcome.Won)
            {
                var things = Things(reward);
                for (var i = 0; i < things.Length; i++)
                {
                    var (id, count) = things[i];
                    yield return Make.Part("Drop/" + i, "item-card", "middle", 84 + 186 * (i % Row), y + 180 * (i / Row), 168, 168, e =>
                        (e.Icon, e.Tint, e.Text) = (Game.Menu.Things.Icon(id), Game.Menu.Things.Tint(id), words.Text(TextIds.Count, ("count", Written.Number(count, 100_000)))));
                }
                y += 180 * ((things.Length + Row - 1) / Row) + 6;
                if (reward.Rank is { } rank)
                {
                    yield return Make.Text("Rank", "middle", 90, y, 900, 56, words.Text(TextIds.Rank, ("rank", rank.After.Rank), ("xp", Written.Number(rank.Gained))), "label", "center");
                    y += 60;
                }
            }
            yield return Make.Text("Notes", "middle", 90, y, 900, 1336 - y > 260 ? 250 : 1336 - y, string.Join("\n", Notes()), "body", "center", true);
            var people = People();
            for (var i = 0; i < people.Length; i++)
            {
                var (met, top) = (people[i], 1376f + 112 * i);
                yield return Make.Part("Met/" + i, "list-row", "middle", 80, top, 920, 102, e => (e.Form, e.Icon, e.Text) = (met.Name == "" ? "button" : "", "friend", met.Name == "" ? PlayerNames.Short(words, "", met.Tag) : null));
                if (met.Name != "") // two lines of a row need more height than there is
                {
                    yield return Make.Text("Met/" + i + "/Name", "middle", 186, top + 13, 386, 42, PlayerNames.Plain(met.Name), "label");
                    yield return Make.Text("Met/" + i + "/Digits", "middle", 186, top + 55, 386, 36, "#" + PlayerNames.Digits(met.Tag), "small");
                }
                if (met.IsFriend || _asked.Contains(met.Id)) yield return Make.Text("Met/" + i + "/Is", "middle", 600, top + 22, 326, 58, words.Text(met.IsFriend ? TextIds.IsFriend : TextIds.Asked), "label", "right");
                else yield return Make.Part("Ask/" + i, "second-button", "middle", 580, top + 7, 352, 88, e => e.Text = words.Text(TextIds.Ask));
            }
            var both = _again != null;
            yield return Make.Part("Close", "second-button", "middle", both ? 110 : 330, 1740, both ? 410 : 420, 130, e => e.Text = words.Text(TextIds.Done));
            if (both) yield return Make.Part("Again", "main-button", "middle", 560, 1740, 410, 130, e => e.Text = words.Text(TextIds.Again));
        }

        private MetInfo[] People() => _reward?.First.People.Take(MostPeople).ToArray() ?? Array.Empty<MetInfo>();

        /// <summary>Drops, the bonus of Luck, and what a raid gives of its own, the same things together. A copy that was sold at once is among the drops.</summary>
        private static (string Id, long Count)[] Things(RoomReward reward)
        {
            var drops = reward.Loot.Own.Concat(reward.Loot.Luck).Where(t => t.Kind != DropKind.Nothing).Select(t => (t.Id, Count: (long)t.Count)).ToList();
            var known = new HashSet<string>(drops.Select(d => d.Id));
            var more = reward.Received.Lines.Where(l => !known.Contains(l.Id)).Concat(reward.Raid?.Received.Lines ?? Array.Empty<ReceivedLine>()).Select(l => (l.Id, l.Count));
            return drops.Concat(more).GroupBy(t => t.Id).Select(g => (g.Key, g.Sum(t => t.Count))).Take(MostThings).ToArray();
        }

        private IEnumerable<string> Notes()
        {
            var words = Desk.Words;
            if (_outcome == RoomOutcome.Lost) yield return words.Text(TextIds.LostGameAbout);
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
            else if (id.StartsWith("Met/", StringComparison.Ordinal))
            {
                var met = People()[int.Parse(id.Substring(4))];
                new NameReport(Desk, NamePlace.Friends, met.Id, met.Name, met.Tag, () => _ = LookAgainAsync()).Open(Desk.Words.Text(MenuPages.TextIds.MetInBattle));
            }
            else if (id.StartsWith("Ask/", StringComparison.Ordinal))
            {
                var met = People()[int.Parse(id.Substring(4))].Id;
                _ = Desk.ChangeAsync(new AskFriendRequest { RequestId = Guid.NewGuid(), MetId = met }, (server, r) => server.Service<IFriendService>().AskFriend(r), reply =>
                {
                    _asked.Add(met);
                    Show();
                });
            }
        }
    }
}
