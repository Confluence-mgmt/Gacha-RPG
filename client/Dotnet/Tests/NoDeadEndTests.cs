using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.FirstSession;
using Game.Menu;
using Game.Net.Tests;
using NUnit.Framework;
using Accident = Game.Net.Tests.FakeServer.Accident;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-255: in the first session something that can be tapped always leads on. A new player walks from the first page to Home, and at every single tap of his way each trouble
    /// there is happens once.
    /// </summary>
    public sealed class NoDeadEndTests
    {
        /// <summary>So long an answer takes, in milliseconds.</summary>
        private const float Line = 90;

        private static readonly Dictionary<string, Func<NewPlayerWalk, Action?>> Troubles = new Dictionary<string, Func<NewPlayerWalk, Action?>>
        {
            ["no answer, and he closes it"] = w => Offline(w, "Close", "Yes"),
            ["no answer, and he tries again"] = w => Offline(w, "Yes", "Close"),
            ["the answer is lost after it was done"] = w => Accidents(w, Accident.LostAnswer, 4),
            ["the line breaks off after one answer"] = w => BreaksOff(w, 1, "Close", "Yes"),
            ["the line breaks off after two answers"] = w => BreaksOff(w, 2, "Close", "Yes"),
            ["the line breaks off after nine answers"] = w => BreaksOff(w, 9, "Close", "Yes"),
            ["the line breaks off after one answer, and he tries again"] = w => BreaksOff(w, 1, "Yes", "Close"),
            ["no line, and he goes on tapping"] = w => Offline(w, "Close", "Yes", "Go"),
            ["the line breaks off in another scene"] = w => () =>
            {
                w.All.Menu.Server.Offline = true;
                Elsewhere(w, w.All.Menu.ComeBack);
                Offline(w, "Close", "Yes", "Go")();
            },
            ["the line breaks off while he is away"] = w => () =>
            {
                w.All.Menu.Server.Offline = true;
                w.All.Menu.Desk.Refresh();
                Offline(w, "Close", "Yes", "Go")();
            },
            ["the questions of the next page are refused"] = w => Accidents(w, Accident.Fault, 12, 1),
            ["refused"] = w => Accidents(w, Accident.BadRequest, 1),
            ["refused again and again"] = w => Accidents(w, Accident.BadRequest, 12),
            ["a fault of the server"] = w => Accidents(w, Accident.Fault, 1),
            ["the session is over"] = w =>
            {
                // At once: several questions that wait together for one new login would go on beside this thread (SemaphoreSlim), and the clock of a test runs away from them. That they do wait is for
                // the tests of Net.
                w.All.Menu.Late = 0;
                var then = Accidents(w, Accident.SessionOver, 1)!;
                return () =>
                {
                    then();
                    w.All.Menu.Late = Line;
                };
            },
            ["nobody knows whether it was done"] = w => Once(w, FakeServer.Refused(ErrorCodes.RequestIdReused)),
            ["a slow answer"] = w =>
            {
                w.All.Menu.Hold = true;
                return () =>
                {
                    w.All.Menu.Pass(12_000);
                    w.All.Menu.Hold = false;
                };
            },
            ["an answer nobody can read"] = w => Once(w, new FormatException("for the test")),
            ["put away and brought back"] = w => w.All.Menu.Desk.Refresh,
            ["put away and brought back before the tap"] = w =>
            {
                w.All.Menu.Desk.Refresh();
                return null;
            },
            ["another scene and back"] = w => () => Elsewhere(w, w.All.Menu.ComeBack),
            ["killed"] = w => () => Elsewhere(w, w.All.Kill),
            ["killed while the answer is on its way"] = w =>
            {
                w.All.Menu.Hold = true;
                return () =>
                {
                    w.All.Menu.Desk.End();
                    w.All.Menu.Hold = false;
                    Elsewhere(w, w.All.Kill);
                };
            },
            ["a phone that forgot everything"] = w => () =>
            {
                SessionPlaces.Memory = new SessionMemory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "forgot-" + Guid.NewGuid().ToString("N")), () => SignIn.Player, _ => { });
                w.All.Menu.Desk.Way.Forget();
                Elsewhere(w, w.All.Menu.ComeBack);
            },
            ["the back gesture"] = w => () =>
            {
                for (var i = 0; i < 3; i++)
                {
                    w.All.Menu.Desk.BackPressed();
                    w.All.Menu.Pass(700);
                }
            },
            ["a pop-up at the wrong moment"] = w =>
            {
                w.All.Menu.Desk.Open(new MessagePopUp("News", "of something else", "Close"));
                return null;
            },
            ["something on another phone"] = w =>
            {
                w.All.ElsewhereSomething();
                return null;
            },
            ["a fight that he leaves"] = w =>
            {
                w.InTheFight = () => Elsewhere(w, w.All.Menu.ComeBack);
                return null;
            },
            ["a fight in which the app is killed"] = w =>
            {
                w.InTheFight = () => Elsewhere(w, w.All.Kill);
                return null;
            },
            ["a fight that is lost"] = w =>
            {
                w.All.Results.Says = BattleResult.Lost;
                return () => w.Before = () =>
                {
                    if (w.All.Results.Finished.Count > 0) w.All.Results.Says = null; // once
                };
            },
        };

        public static IEnumerable<TestCaseData> Each() => Troubles.Keys.Select(name => new TestCaseData(name).SetArgDisplayNames(name));

        /// <summary>The next answer is this fault, after its time on the line.</summary>
        private static Action Once(NewPlayerWalk walk, Exception fault)
        {
            var (server, slow, left) = (walk.All.Menu.Server, walk.All.Menu.Server.Slow!, 1);
            server.Slow = async () =>
            {
                var mine = left-- > 0;
                await slow();
                if (mine) throw fault;
            };
            return () =>
            {
                walk.All.Menu.Pass(1000);
                server.Slow = slow;
                walk.All.Menu.Faults.Clear();
            };
        }

        private static void Elsewhere(NewPlayerWalk walk, Action go)
        {
            walk.Settle();
            go();
        }

        /// <summary>He closes what says that there is no line, or asks again. more: and then he taps this, as long as it is there.</summary>
        private static Action Offline(NewPlayerWalk walk, string first, string second, string? more = null)
        {
            var menu = walk.All.Menu;
            menu.Server.Offline = true;
            return () =>
            {
                for (var i = 0; i < 8; i++)
                {
                    menu.Pass(1500);
                    if (menu.Desk.PopUp is MessagePopUp && !menu.Tap(first)) menu.Tap(second);
                    else if (more != null && walk.CanReach(more)) menu.Tap(more);
                }
                menu.Server.Offline = false;
            };
        }

        private static Action BreaksOff(NewPlayerWalk walk, int after, string first, string second)
        {
            var server = walk.All.Menu.Server;
            for (var i = 0; i < 400; i++) server.Accidents.Enqueue(i < after ? Accident.None : Accident.LostOnTheWay);
            return () =>
            {
                walk.All.Menu.Pass(3000);
                Offline(walk, first, second, "Go")();
                server.Accidents.Clear();
            };
        }

        private static Action? Accidents(NewPlayerWalk walk, Accident what, int count, int after = 0)
        {
            for (var i = 0; i < after; i++) walk.All.Menu.Server.Accidents.Enqueue(Accident.None);
            for (var i = 0; i < count; i++) walk.All.Menu.Server.Accidents.Enqueue(what);
            return () =>
            {
                walk.All.Menu.Pass(1000);
                walk.All.Menu.Server.Accidents.Clear();
                walk.All.Menu.Pass(200); // what was on its way
                walk.All.Menu.Faults.Clear();
            };
        }

        [Test]
        public void TheWholeWayOnEachGlass()
        {
            foreach (var (name, glass) in NewPlayerWalk.Glasses)
            {
                using var walk = new NewPlayerWalk(glass);
                walk.All.Menu.Start();
                Assert.IsNull(walk.Stuck(), name);
            }
        }

        [TestCaseSource(nameof(Each))]
        public void WhereverItHappens(string trouble)
        {
            var found = new List<string>();
            for (int at = 0, taps = 1; at < taps; at++)
            {
                var walk = new NewPlayerWalk(NewPlayerWalk.Glasses[0].Glass);
                var what = "";
                try
                {
                    walk.All.Menu.Start();
                    walk.All.Menu.Late = Line;
                    var stuck = walk.Stuck((n, id) =>
                    {
                        if (n != at) return null;
                        what = id + " at " + walk.All.Step;
                        return Troubles[trouble](walk);
                    });
                    walk.All.Menu.Faults.RemoveAll(f => f is Grpc.Core.RpcException); // a no of the server without words of its own goes into the log too
                    if (stuck != null) found.Add(what + ": " + stuck);
                    else taps = Math.Max(taps, Math.Min(walk.Taps, 40));
                    if (at == 0) taps = Math.Max(taps, 30);
                    walk.Dispose();
                }
                catch (Exception e)
                {
                    found.Add(what + ": " + e.GetType().Name + " " + e.Message);
                    try { walk.Dispose(); } catch (Exception) { /* said above */ }
                }
            }
            CollectionAssert.IsEmpty(found, string.Join("\n\n", found));
        }

        private static void Free(NewPlayerWalk walk, string what)
        {
            using (walk) Assert.IsNull(walk.Stuck(), what);
        }

        private static NewPlayerWalk At(SessionStep step) => new NewPlayerWalk(NewPlayerWalk.Glasses[0].Glass, step);

        /// <summary>The server says a step without what belongs to it, as one of another version may. It has it when he asks again.</summary>
        [Test]
        public void AStepWithoutItsContent([Values(SessionStep.Starter, SessionStep.FirstStages, SessionStep.LaterStages)] SessionStep step)
        {
            var walk = At(step);
            var (player, settled, asked) = (walk.All.Menu.Player, walk.All.Menu.Server.Slow!, 0);
            walk.All.Menu.Server.Slow = () =>
            {
                var answer = settled();
                if (asked++ >= 30) return answer;
                walk.All.Info.Starters = Array.Empty<string>();
                player.Progress.Next.Stage = null;
                return answer;
            };
            walk.All.Menu.Start();
            walk.All.Menu.Pass(3000);
            Free(walk, step.ToString());
        }

        /// <summary>A stage that this app does not know: it says so, and the button still does something.</summary>
        [Test]
        public void AStageOfANewerServer()
        {
            using var walk = At(SessionStep.LaterStages);
            walk.All.Menu.Start();
            walk.All.Menu.Desk.Player.Progress.Next.Stage = "s9_9";
            walk.All.Menu.Desk.Redraw();
            walk.All.Menu.Pass(1000);
            Assert.IsNull(walk.Stuck());
        }

        /// <summary>The file of the first fight never comes, and nobody says so.</summary>
        [Test]
        public void TheFirstFightNeverLoads()
        {
            var walk = At(SessionStep.OpeningFight);
            Opening.Read = () => new TaskCompletionSource<string>().Task;
            walk.All.Menu.Start();
            Assert.IsNull(walk.Stuck());
            Assert.IsInstanceOf<TimeoutException>(walk.All.Menu.Faults.Single(), "and the log knows it");
            walk.All.Menu.Faults.Clear();
            walk.Dispose();
        }

        /// <summary>The fight was opened, and its scene never comes: after eight seconds he chooses.</summary>
        [Test]
        public void TheSceneOfTheFirstFightNeverComes()
        {
            using var walk = At(SessionStep.OpeningFight);
            var (menu, open, asked) = (walk.All.Menu, Opening.Open, 0);
            Opening.Open = _ => ++asked > 0;
            menu.Start();
            menu.Pass(7000);
            Assert.AreEqual(1, asked);
            Assert.IsFalse(menu.Has("Skip"), "it may still come");
            menu.Pass(4000);
            Assert.IsTrue(walk.CanReach("Skip") && walk.CanReach("Go"), walk.Where());
            Opening.Open = open;
            Assert.IsNull(walk.Stuck());
        }

        /// <summary>The fight is over, and the step itself fails, not a question before it: an answer nobody can read, or a no.</summary>
        [Test]
        public void TheStepOfTheFirstFightFails([Values] bool refused)
        {
            using var walk = At(SessionStep.OpeningFight);
            var (menu, left) = (walk.All.Menu, 1);
            menu.Start();
            SessionPlaces.Memory.Mine().OpeningIsOver();
            menu.Late = Line;
            var slow = menu.Server.Slow!;
            menu.Server.Slow = async () =>
            {
                var mine = menu.Server.Calls.Last() == "PassStep" && left-- > 0;
                if (mine) walk.All.Info.Step = SessionStep.OpeningFight; // it was not done
                await slow();
                if (mine) throw refused ? FakeServer.Refused(ErrorCodes.BadRequest) : new FormatException("for the test");
            };
            menu.Pass(1000);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp, walk.Where());
            walk.All.Tap("Close");
            Assert.IsTrue(walk.CanReach("Skip") && walk.CanReach("Go"), walk.Where());
            Assert.IsNull(walk.Stuck());
            menu.Faults.Clear();
        }

        /// <summary>Energy comes with the time, the button wakes up by itself, and meanwhile the page says how long.</summary>
        [Test]
        public void NoEnergyIsOverOneDay()
        {
            var walk = At(SessionStep.LaterStages);
            var energy = walk.All.Menu.Player.Energy;
            (energy.Points, energy.StoryFreeUntilMs, energy.Offer) = (0, 0, "");
            walk.All.Menu.Start();
            StringAssert.StartsWith("Not enough energy", walk.All.Menu.Part("Line").Text);
            for (var i = 0; i < 40 && walk.All.Menu.Part("Go").Tint == "off"; i++)
            {
                walk.All.Menu.Server.TimeMs += 60_000;
                walk.All.Menu.Pass(200);
            }
            Assert.AreNotEqual("off", walk.All.Menu.Part("Go").Tint);
        }

        /// <summary>Gifts of the playtest in the middle of it: many heroes, much of everything, a high rank.</summary>
        [Test]
        public void AllHeroesAndEverything([Values] SessionStep step)
        {
            var walk = At(step);
            var player = walk.All.Menu.Player;
            player.Rank = new RankProgress { Rank = 60, Need = 100 };
            player.Energy.Points = 619;
            foreach (var material in Game.Menu.Tests.PaperMenu.Config.Tables.MaterialTable.All) player.Wallet[material.Id] = 500;
            foreach (var unit in Game.Menu.Tests.PaperMenu.Config.Tables.UnitTable.All) player.Got(new ItemCount { Item = unit.Id, Count = 1 });
            walk.All.Menu.Start();
            Free(walk, step.ToString());
        }

        /// <summary>The saved team has nobody in it any more, or was never saved.</summary>
        [Test]
        public void ATeamOfNobody()
        {
            var walk = At(SessionStep.LaterStages);
            walk.All.Menu.Player.Teams.Clear();
            walk.All.Menu.Player.Teams.Add(new TeamInfo { Number = 1, Units = new long[] { 9991, 0, 9992, 0 } });
            walk.All.Menu.Start();
            Free(walk, "the team");
        }

        /// <summary>A team that could not be saved: the button is as bright as ever, for it still does what it says.</summary>
        [Test]
        public void TheTeamIsNotSaved()
        {
            using var walk = At(SessionStep.FirstStages);
            var slow = walk.All.Menu.Server.Slow!;
            walk.All.Menu.Server.Slow = async () =>
            {
                await slow();
                if (walk.All.Menu.Server.Calls.Last() != "SaveTeam") return;
                walk.All.Menu.Player.Teams.Clear();
                throw FakeServer.Refused(ErrorCodes.BadRequest);
            };
            walk.All.Menu.Start();
            walk.All.Menu.Tap("Close");
            walk.All.Menu.Pass(1000);
            Assert.AreNotEqual("off", walk.All.Menu.Part("Go").Tint, "it looks dead");
            walk.All.Menu.Server.Slow = slow;
            Assert.IsNull(walk.Stuck());
            walk.All.Menu.Faults.Clear();
        }
    }
}
