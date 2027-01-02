using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Quests;
using Game.UiKit;
using Grpc.Core;
using MagicOnion;

namespace Game.Results
{
    /// <summary>
    /// The first page after a fight: stage, time, goals, gold, XP, rank. It tells the server how the fight ended and shows what he
    /// answers. As long as there is no answer the fight stays kept, and the player may leave: it is asked again at the next start.
    /// </summary>
    public sealed partial class ResultPage : EndPage
    {
        /// <summary>So long the numbers run up.</summary>
        public const float RunMs = 2200;

        /// <summary>A quick answer needs no words about waiting.</summary>
        private const float Quiet = 700;

        /// <summary>After a defeat: the tabs where a team grows and where it gets its items.</summary>
        public const string ToUnits = "Units", ToItems = "Equip";

        private FinishBattleReply? _reply;
        private (string Title, string Text)? _over;
        private bool _known, _idle, _renewed;
        private int _tries, _repeat = -1;
        private float _ran, _waited;

        public ResultPage(FightResult fight) : base(fight) => _run = ByItself.Of(fight.End.Token);

        protected override bool IsSeen => !IsWaiting;

        private bool IsWaiting => _reply == null && _over == null;
        private bool Won => _reply?.Result == BattleResult.Won;
        private bool Runs => Won && _ran < Long;

        /// <summary>Asks for the result, and after it for everything that is new about the player: his goals, his energy.</summary>
        public override async Task LoadAsync()
        {
            if (IsWaiting)
            {
                if (!(Desk.PopUp is MessagePopUp)) Send(); // its Retry sends the same one
                return;
            }
            try { await Task.WhenAll(LoadConfigAsync(), Won && !_known ? Desk.Player.LoadAsync() : Task.CompletedTask); }
            catch (Exception)
            {
                if (_run != null) ByItself.Stop(_run, Quests.TextIds.StopNoLine);
                throw;
            }
            if (!_known) Decide();
            _known = true;
            Show();
        }

        public override IEnumerable<Element> Parts() => _run == null ? Alone() : Between(_run);

        private IEnumerable<Element> Alone()
        {
            var words = Desk.Words;
            var ground = Place(Won);
            ground.Means = Runs ? "runs" : "stands"; // a tap ends the running, and the next one goes on: not the second tap of a quick finger
            if (!IsWaiting) Scene.Lay(ground); // also where it was lost: it was there that they stood
            yield return ground;
            if (Won)
            {
                foreach (var e in Scene.Air()) yield return e;
                if (Hero is { } winner) foreach (var e in Winner(winner)) yield return e;
            }
            var title = _over?.Title ?? _reply?.Result switch { null => TextIds.Title, BattleResult.Won => TextIds.Title, BattleResult.Lost => TimeWasOver ? TextIds.TimeOver : TextIds.Lost, _ => TextIds.NotCounted };
            yield return Make.Part("Head", "name-plate", "top", 284, 400, 512, 84, e => (e.Text, e.Role, e.Tint) = (words.Text(title), "title", "title"));
            foreach (var e in Strip("Stage", Won ? 496 : 536, 60, Stages.Name(Desk, Fight.Stage))) yield return e;
            // Beside the hero who won it, or in the middle of a page that has none.
            yield return Make.Text("Time/Word", "top", Won ? 50 : 250, Won ? 590 : 626, 330, 64, words.Text(TextIds.Time), "section");
            yield return Make.Text("Time", "top", Won ? 50 : 580, Won ? 650 : 626, 250, 64, Clock(Fight.End.Ticks), "section", Won ? "left" : "right");
            foreach (var e in Won ? Gains(_reply!) : IsWaiting ? Waits() : Says()) yield return e;
        }

        public override void Tick(float milliseconds)
        {
            if (Runs)
            {
                Cues.Say(Cue.Count);
                RunTo(_ran + milliseconds);
            }
            if (Won && _run == null && Scene.Passes(milliseconds) && !Runs)
            {
                for (var i = 0; i < WonGround.Count; i++) Change(Scene.Spark(i));
                if (Hero is { } hero)
                {
                    Change(Shine());
                    Change(Breathing(hero));
                }
            }
            if (!IsWaiting)
            {
                if (_run != null) Follow(_run, milliseconds);
                return;
            }
            _waited += milliseconds;
            var idle = _waited >= Quiet && !Desk.Busy;
            if (idle == _idle) return;
            _idle = idle;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Send") Send();
            else if (id == "Later") Later();
            else if (id == "Grow")
            {
                var (help, yard) = (Help, Yard);
                if (help == null && yard == null) return;
                Seen();
                ToTheList();
                if (help is { } books) LostFights.Train(Desk, Fight.Stage, books.Weakest, books.Team);
                else Desk.Go(new PreparePage(yard!));
            }
            else if ((id == ToUnits || id == ToItems) && MenuPlaces.Find(id) is { } place)
            {
                if (Desk.WhyNot(place) == null) // else the desk says why, and the result stays
                {
                    Seen();
                    ToTheList();
                }
                Desk.Go(id);
            }
            else if (_run != null) TappedBetween(_run, id);
            else if (id != Anywhere) base.Tapped(id);
            else if (Runs)
            {
                RunTo(Long);
            }
            else if (Won)
            {
                Desk.Way.Pop(); // nothing leads back here: Back on the next page goes to where the fight was chosen
                Desk.Go(new DropsPage(Fight, _reply!));
            }
        }

        private void RunTo(float ran)
        {
            // The bar is full and begins again with the next rank.
            if (_ran < Long / 2 && ran >= Long / 2 && _reply!.Rank is { } rank && RankUpPopUp.IsNew(rank)) Cues.Say(Cue.LevelUp);
            var stood = !Runs;
            _ran = ran;
            Show();
            // Once, when everything stands. In a run of many fights nobody looks, and a window would stop it.
            if (!stood && !Runs && _run == null && RankUpPopUp.IsNew(_reply!.Rank)) Desk.Open(new RankUpPopUp(_reply.Rank!));
        }

        /// <summary>The gesture does what a tap on the page does.</summary>
        public override bool GoesBack()
        {
            if (IsWaiting) Later();
            else if (_run != null) TappedBetween(_run, Stop);
            else if (Won) Tapped(Anywhere);
            else return base.GoesBack();
            return true;
        }

        private void Later()
        {
            if (!Desk.Busy) Leave();
        }

        private void Send() => _ = Desk.ChangeAsync(Fight.End, Ask, Take, Refused, Unknown, (Desk.Words.Text(TextIds.Later), Later));

        private UnaryResult<FinishBattleReply> Ask(GameConnection server, FinishBattleRequest request)
        {
            _tries++;
            // Asked already, right after the last blow: this is the answer, or it is on its way.
            if (QuickAnswer.To(request.RequestId) is { } early) return Early(early, server, request);
            return _run == null ? server.Service<IBattleService>().FinishBattle(request) : AskBetween(_run, server, request);
        }

        private static async UnaryResult<FinishBattleReply> Early(Task<FinishBattleReply> answer, GameConnection server, FinishBattleRequest request)
        {
            try { return await answer; }
            catch (Exception) { return await server.Service<IBattleService>().FinishBattle(request); } // the same one once more, as after every lost answer
        }

        /// <summary>
        /// The phone does not send this request any more, as after its clock went back, so nobody knows whether it arrived. That is no
        /// answer. The same id once more is safe, because the server knows it. Should he himself refuse the id, as when another version
        /// of the app wrote it differently, then a new one: he goes by the token, and gives nothing twice.
        /// </summary>
        private void Unknown()
        {
            if (!IsWaiting) return;
            if (_tries == _repeat) // nothing lay between: it was he
            {
                if (_renewed) return; // the page has Send and Later
                _renewed = true;
                AfterTheFight.Keeper.Keep(Fight = Fight.WithNewId());
            }
            _repeat = _tries + 1;
            Send();
        }

        private void Take(FinishBattleReply reply)
        {
            if (!IsWaiting) return; // it was asked twice, and has the same answer twice
            _reply = reply;
            if (_run?.Add(Fight.End.Token, reply) == true) ByItself.Keep(_run);
            if (Won) LostFights.Won(Fight.Stage);
            else if (reply.Result == BattleResult.Lost) LostFights.Lost(Fight.Stage, Fight.Team);
            var player = Desk.Player;
            if (Won)
            {
                player.Take(reply.Received);
                foreach (var unit in reply.Units) player.Take(unit);
                if (reply.Rank != null) player.Take(reply.Rank);
            }
            if (reply.Energy != null)
            {
                var daily = player.Daily;
                daily.Energy = reply.Energy;
                player.Take(daily);
            }
            Done();
        }

        private bool Refused(RpcException fault)
        {
            switch (ServerFaults.CodeOf(fault))
            {
                case BattleErrorCodes.Over:
                case ErrorCodes.NotFound: // so long ago that the server has forgotten it
                    Finish(TextIds.Over, TextIds.OverBody, Quests.TextIds.StopOver);
                    return true;
                case BattleErrorCodes.TooLate:
                    Finish(TextIds.NotCounted, TextIds.TooLateBody, Quests.TextIds.StopLate);
                    return true;
                case BattleErrorCodes.BadLog:
                    Finish(TextIds.NotCounted, TextIds.BadBody, Quests.TextIds.StopNotCounted);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>No try will ever bring more.</summary>
        private void Finish(string title, string text, string why)
        {
            if (!IsWaiting) return;
            _over = (title, text);
            if (_run?.Lose(Fight.End.Token, why) == true) ByItself.Keep(_run);
            AfterTheFight.Keeper.Forget(Fight);
            Done();
        }

        private void Done()
        {
            QuestFight.Ended(Fight.End.Token);
            Show();
            Desk.Load(this);
        }

        private IEnumerable<Element> Waits()
        {
            if (!_idle) yield break;
            // By the clock of the server. One that says more than there ever was is wrong, and then no time stands there.
            var left = Fight.UntilMs - Desk.Now.ToUnixTimeMilliseconds();
            var text = Fight.UntilMs == 0 || left > Fight.WithinMs ? Desk.Words.Text(TextIds.Waiting) : left <= 0 ? Desk.Words.Text(TextIds.WaitingLate) : Desk.Words.Text(TextIds.WaitingTime, ("time", Desk.Left(Fight.UntilMs)));
            yield return Make.Text("Words", "top", 130, 760, 820, 220, text, "number", "center", true);
            yield return Make.Part("Later", "second-button", "bottom", 44, 2103, 286, 104, e => e.Text = Desk.Words.Text(TextIds.Later));
            yield return Make.Part("Send", "main-button", "bottom", 400, 2103, 286, 104, e => e.Text = Desk.Words.Text(TextIds.Send));
        }

        private IEnumerable<Element> Says()
        {
            var text = _over != null ? Desk.Words.Text(_over.Value.Text)
                : _reply!.Result == BattleResult.Lost ? TimeWasOver ? Desk.Words.Text(TextIds.TimeOverBody, ("minutes", Desk.Config.Combat.Battle.TimeLimitMs / 60_000)) : Desk.Words.Text(TextIds.LostBody)
                : Desk.Words.Text(_reply.CostBack > 0 ? TextIds.NotCountedBack : TextIds.NotCountedBody, ("energy", _reply.CostBack));
            yield return Make.Text("Words", "top", 130, 760, 820, 260, text, "number", "center", true);
            var help = Help;
            var yard = help == null ? Yard : null;
            if (yard != null)
            {
                yield return Make.Text("Grow/Words", "top", 130, 1020, 820, 150, Desk.Words.Text(LostFights.HadTheLevel(Desk, Fight.Stage) ? TextIds.YardStrongerBody : TextIds.YardBody, ("stage", Stages.Name(Desk, yard))), "number", "center", true);
                yield return Make.Part("Grow", "main-button", "top", 290, 1190, 500, 140, e => e.Text = Desk.Words.Text(Quests.TextIds.WinBooks));
            }
            if (help != null)
            {
                yield return Make.Text("Grow/Words", "top", 130, 1020, 820, 150, Desk.Words.Text(TextIds.GrowBody, ("hero", Things.Name(Desk.Words, help.Value.Weakest.Unit))), "number", "center", true);
                yield return Make.Part("Grow", "main-button", "top", 290, 1190, 500, 140, e => (e.Icon, e.Text) = ("up", Desk.Words.Text(TextIds.Grow)));
            }
            if (help == null && yard == null && _reply?.Result == BattleResult.Lost)
            {
                // The reason names a level and an item, so beside it stands the way to both (T-223). OK stays what most do next.
                foreach (var (id, icon, x) in new[] { (ToUnits, "units", 130f), (ToItems, "equip", 560f) })
                    if (MenuPlaces.Find(id) is { } there) yield return Make.Part(id, "second-button", "top", x, 1060, 390, 124, e =>
                        (e.Icon, e.Text, e.Tint) = (icon, Desk.Words.Text(Menu.TextIds.Tab + icon), Desk.WhyNot(there) == null ? null : "off"));
            }
            // Whom the advice is about, else who did the most: a defeat is no page of words alone.
            if (_reply?.Result == BattleResult.Lost && (help?.Weakest.Unit ?? Hero) is { } hero) yield return Standing(hero, Desk.IsLow ? 430 : 410, Desk.IsLow ? 1370 : 1400, Desk.IsLow ? 420 : 560);
            foreach (var e in Buttons(help == null && yard == null)) yield return e;
        }

        /// <summary>The books in the bag would raise somebody of this team. So he learns what to do, and where.</summary>
        private (UnitInfo Weakest, long[] Team)? Help => _reply?.Result == BattleResult.Lost ? LostFights.Help(Desk, Fight.Stage) : null;

        /// <summary>No books, and the team is below what this stage is made for: so there are books to win first.</summary>
        private string? Yard => _reply?.Result == BattleResult.Lost ? LostFights.Yard(Desk, Fight.Stage) : null;

        private bool TimeWasOver => Stages.TimeWasOver(Desk, Fight.End.Ticks);

        private IEnumerable<Element> Gains(FinishBattleReply reply)
        {
            var words = Desk.Words;
            var share = Math.Min(1, _ran / Long);
            // All of it stands on the foot of the glass, and above it there is room for the hero. Counted from the first picture on, also what is said only when the numbers stand: nothing jumps.
            var lines = Notes(reply, true).Sum(n => 1 + n.Length / LetterOfALine);
            var goods = Drops.OfEvents(reply, Desk.Config).Take(1).ToArray();
            var bar = NextAt - Math.Max(1, lines) * NoteLine - 86 - (lines > 0 ? 2 * NoteEdge + 20 : 0);
            var y = bar - NumberStep * (goods.Length > 0 ? 2 : 1) - 8;
            var hasGoals = Stages.Row(Desk, Fight.Stage)?.Story?.Goals is { Count: > 0 };
            // Where much is said and the glass is low the goals make room: they would cover him from his chest down.
            (_goalHigh, _goalStep) = Desk.IsLow && lines > 2 ? (GoalHigh * .7f, GoalStep * .7f) : (GoalHigh, GoalStep);
            var top = hasGoals ? y - _goalStep * 4 - 8 : y;
            // He ends behind one plate: between single rows slivers of his coat and his fire showed.
            if (Hero != null) yield return Make.Part("Floor", "panel", "top", 10, top - 12, 1060, bar - top + 8);
            if (hasGoals) foreach (var e in Goals(top)) yield return e;
            var gold = QuickAnswer.Of(reply).Gold; // the very number that the fight has counted, with what sold copies brought
            foreach (var e in Sum("Gold", 50, y, words.Text(TextIds.Gold), gold, share)) yield return e;
            if (reply.Rank is { } rank)
            {
                foreach (var e in Sum("Xp", 550, y, words.Text(TextIds.Xp), rank.Gained, share)) yield return e;
                yield return Rank(rank, share, bar);
            }
            // The goods of an event have no row in the recording. They stand with what else came in.
            foreach (var thing in goods)
                foreach (var e in Sum("Event/" + thing.Id, 300, y + NumberStep, Things.Name(words, thing.Id), thing.Count, share)) yield return e;
            // On a plate of their own, and off the word that goes on: small letters straight on the painting were hard to read.
            if (lines > 0) yield return Make.Part("Notes/Plate", "panel", "top", 60, bar + 82, 960, lines * NoteLine + 2 * NoteEdge);
            if (lines > 0) yield return Make.Text("Notes", "top", 90, bar + 82 + NoteEdge, 900, lines * NoteLine, string.Join("\n", Notes(reply)), "small", "center", true);
            yield return Make.Text("Next", "bottom", 700, 2130, 250, 72, words.Text(TextIds.Next), "title", "right");
            yield return Make.Part("Next/Sign", "art", "bottom", 960, 2136, 60, 60, e => (e.Art, e.Tint) = ("icon_next", "ready"));
        }

        /// <summary>Whether a goal is reached only the server says, so until his answer they show the shapes of what will come.</summary>
        private IEnumerable<Element> Goals(float y)
        {
            var goals = Stages.Row(Desk, Fight.Stage)?.Story?.Goals;
            if (goals == null) yield break;
            var his = Stages.Known(Desk, Fight.Stage);
            var all = _known;
            var sign = Math.Min(70, _goalHigh - 10);
            foreach (var goal in goals)
            {
                var info = _known ? his?.Goals.FirstOrDefault(g => g.Id == goal.Id) : null;
                var done = info?.Done == true;
                all &= done;
                yield return Make.Part("Goal/" + goal.Id, "list-row", "top", 50, y, 980, _goalHigh, e => (e.Form, e.Tint) = ("button", done ? "chosen" : null)); // what is reached is gold
                yield return Make.Part("Goal/" + goal.Id + "/Sign", "art", "top", 101 - sign / 2, y + (_goalHigh - sign) / 2, sign, sign, e => (e.Art, e.Tint) = (done ? "icon_done" : "icon_open", done ? "star" : "faded"));
                var gets = info?.Rewards ?? goal.Gets.Select(g => new ItemCount { Item = g.Id ?? "", Count = g.Count });
                yield return Words("/Asks", 156, 610, "body", "left", Stages.Asks(Desk, goal));
                yield return Words("/Gets", 770, 236, "quiet", "right", string.Join(", ", gets.Select(g => Stages.Thing(Desk, g.Item, g.Count))));
                Element Words(string id, float x, float wide, string role, string align, string text) => Make.Part("Goal/" + goal.Id + id, "text", "top", x, y + (_goalHigh - 64) / 2, wide, 64, e =>
                    (e.Text, e.Role, e.Align, e.State) = (text, role, align, _known ? State.Normal : State.Loading));
                y += _goalStep;
            }
            if (!all) yield break;
            yield return Make.Part("All", "list-row", "top", 50, y, 980, _goalHigh, e => (e.Form, e.Tint) = ("button", "chosen"));
            yield return Make.Part("All/Sign", "art", "top", 101 - sign / 2, y + (_goalHigh - sign) / 2, sign, sign, e => (e.Art, e.Tint) = ("icon_star", "star"));
            yield return Make.Text("All/Words", "top", 156, y + (_goalHigh - 64) / 2, 800, 64, Desk.Words.Text(TextIds.AllGoals), "body");
        }

        /// <summary>What counts is larger than the words beside it.</summary>
        private IEnumerable<Element> Sum(string id, float x, float y, string text, long number, float share)
        {
            yield return Make.Part(id + "/Strip", "art", "top", x, y, 480, 84, e => (e.Art, e.Tint) = ("band", "title"));
            yield return Make.Text(id + "/Word", "top", x + 24, y, 230, 84, text);
            yield return Make.Text(id, "top", x + 230, y, 226, 84, Up(number, share), "numberBig", "right");
        }

        /// <summary>Who did the most damage in the fight. Null: the phone does not know any more, as after another one finished it.</summary>
        private string? Hero => Fight.Units.Length == 0 ? null : Fight.Units.OrderByDescending(u => u.Sums.ElementAtOrDefault((int)BattleOverlay.Count.Dealt)).First().Unit;

        private WonGround? _ground;
        private WonGround Scene => _ground ??= new WonGround(Desk.Config, Fight.Stage);

        /// <summary>Of the glass that is ours, where the word Next begins, as low as the glass is: everything stands on it.</summary>
        private float NextAt => 2130 + (Desk.GlassHigh > 0 ? Desk.GlassHigh : 2100) - 2100;

        private float _goalHigh = GoalHigh, _goalStep = GoalStep;

        private const float GoalHigh = 88, GoalStep = 96, NumberStep = 92, NoteLine = 38, NoteEdge = 12;

        /// <summary>
        /// The one who won it: nearly half of the glass high, before a slow light, and he breathes. He comes in with a step and a little too far, as somebody who is pleased. The rows at the foot lie over his
        /// legs, never over his face.
        /// </summary>
        private IEnumerable<Element> Winner(string unit)
        {
            yield return Shine();
            yield return Breathing(unit);
        }

        private const float HeroAt = 660, ComesMs = 420, BreathMs = 3800, Rises = .014f;

        private Element Shine()
        {
            var size = 800 + 30 * (float)Math.Sin(Scene.Here * Math.PI * 2 / 5300);
            return Make.Part("Hero/Light", "art", "top", HeroAt - size / 2, 1000 - size / 2, size, size, e => (e.Art, e.Tint, e.Turn) = ("burst", "skill", Scene.Here * .004f));
        }

        private Element Breathing(string unit)
        {
            var high = .5f * (Desk.GlassHigh > 0 ? Desk.GlassHigh + 240 : 2340);
            var comes = DropsPage.Still?.Invoke() == true ? 1 : Math.Min(1, Scene.Here / ComesMs);
            var back = comes - 1;
            var side = 420 * (1 - (1 + 2.4f * back * back * back + 1.4f * back * back)); // a little too far, and back
            var tall = high * (1 + Rises * (1 - (float)Math.Cos(Scene.Here * Math.PI * 2 / BreathMs)) / 2);
            return Standing(unit, HeroAt + side - high * 1050 / 1694 / 2, 548 + high - tall, tall, high);
        }

        private static Element Standing(string unit, float x, float y, float height, float? of = null)
        {
            var (left, top, width, high) = HeroArt.Stand(unit, x, y, (of ?? height) * 1050 / 1694, height);
            return Make.Part("Hero", "art", "top", left, top, width, high, e => e.Art = Things.Figure(unit));
        }

        /// <summary>From where the rank was to where it is now. With a new rank the bar fills first and then begins again.</summary>
        private Element Rank(RankEarned rank, float share, float y)
        {
            var isNew = rank.After.Rank > rank.Before.Rank;
            var (now, from, to) = !isNew ? (rank.After, Part(rank.Before), Part(rank.After)) : share < .5f ? (rank.Before, Part(rank.Before), 1) : (rank.After, 0f, Part(rank.After));
            var way = !isNew ? share : share < .5f ? share * 2 : share * 2 - 1;
            return Make.Part("Rank", "progress-bar", "top", 216, y, 648, 78, e =>
            {
                e.Text = Desk.Words.Text(TextIds.Rank, ("rank", now.Rank));
                e.Text2 = now.Need > 0 ? Desk.Words.Text(TextIds.RankNext, ("xp", Written.Number(Math.Max(0, now.Need - now.Xp)))) : null;
                e.Value = from + (to - from) * way;
            });
        }

        private static float Part(RankProgress rank) => rank.Need > 0 ? Math.Min(1, (float)((double)rank.Xp / rank.Need)) : 1;

        /// <summary>So many letters at least has a line of the notes.</summary>
        private const int LetterOfALine = 68;

        /// <param name="all">Also what is said only when the numbers have run up.</param>
        private IEnumerable<string> Notes(FinishBattleReply reply, bool all = false)
        {
            var words = Desk.Words;
            if (reply.Rank is { } rank && rank.After.Rank > rank.Before.Rank && (all || !Runs)) yield return words.Text(rank.Energy != null ? TextIds.RankUpEnergy : TextIds.RankUp);
            if (reply.FreeAgain) yield return words.Text(TextIds.FreeAgain);
            if (reply.Loot?.Halved == true) yield return words.Text(TextIds.Halved);
            if (reply.Sold != null) yield return words.Text(TextIds.Sold, ("count", reply.Sold.Items.Sum(i => i.Count)), ("gold", Written.Number(reply.Sold.Gold)));
            if (reply.Received.Lines.Any(l => l.MailId != 0)) yield return words.Text(TextIds.InMail);
        }
    }
}
