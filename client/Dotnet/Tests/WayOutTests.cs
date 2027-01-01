using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.FirstSession;
using Game.Home;
using Game.Menu;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-255: the small button in the corner of the first session. It works wherever the player is stuck, it takes nothing from him and gives nothing twice, and it is in nobody's way.</summary>
    public sealed class WayOutTests
    {
        private const string Button = "WayOut";

        private NewPlayerWalk _walk = null!;
        private readonly List<string> _went = new List<string>();
        private (Action, Action) _before;

        [SetUp]
        public void Here()
        {
            _went.Clear();
            _before = (WayOut.Anew, WayOut.ToStart);
            // Both are another scene: what stands in this one is gone when the next picture comes, and not in the middle of the tap.
            WayOut.Anew = () => _went.Add("anew");
            WayOut.ToStart = () => _went.Add("start");
        }

        [TearDown]
        public void Gone()
        {
            (WayOut.Anew, WayOut.ToStart) = _before;
            _walk?.Dispose();
        }

        private void At(SessionStep step, int glass = 0)
        {
            _walk = new NewPlayerWalk(NewPlayerWalk.Glasses[glass].Glass, step);
            _walk.All.Menu.Start();
        }

        /// <summary>The scene that comes.</summary>
        private void Arrive(string where)
        {
            CollectionAssert.AreEqual(new[] { where }, _went);
            _went.Clear();
            _walk.All.Menu.Pass(300);
            _walk.All.Menu.ComeBack();
        }

        private void Take(string row, string where)
        {
            _walk.All.Tap(Button, 400);
            _walk.All.Tap(Button + "/" + row, 0);
            Arrive(where);
        }

        [Test]
        public void ItStandsInTheSameCornerAtEachStep([Values(0, 1, 2, 3)] int glass)
        {
            Box? at = null;
            for (var step = SessionStep.OpeningFight; step < SessionStep.Home; step++)
            {
                At(step, glass);
                Assert.IsTrue(_walk.All.Menu.Has(Button), step.ToString());
                Assert.IsTrue(_walk.CanReachCorner(Button), step.ToString());
                var box = _walk.All.Menu.Place(Button);
                at ??= box;
                Assert.AreEqual(at, box, step.ToString());
                _walk.Dispose();
            }
            At(SessionStep.Finished, glass);
            _walk.All.Menu.Pass(20_000);
            Assert.IsInstanceOf<HomePage>(_walk.All.Menu.Desk.Page);
            Assert.IsFalse(_walk.All.Menu.Has(Button), "the first session is over");
        }

        [Test]
        public void ItSkipsOnlyWhatGivesNothing()
        {
            foreach (SessionStep step in Enum.GetValues(typeof(SessionStep)))
            {
                At(step);
                if (_walk.All.Menu.Tap(Button))
                {
                    _walk.All.Menu.Pass(400);
                    Assert.AreEqual(_walk.All.Step is SessionStep.OpeningFight or SessionStep.StoryScene, _walk.All.Menu.Has(Button + "/Skip"), step.ToString());
                }
                _walk.Dispose();
            }
            At(SessionStep.OpeningFight);
            Take("Skip", "anew");
            _walk.All.Menu.Pass(3000);
            Assert.AreEqual(SessionStep.Starter, _walk.All.Step, "behind the fight and behind the scene");
            Assert.IsTrue(_walk.All.Menu.Has("Hero/u08"));
            Assert.IsNull(_walk.Stuck());
        }

        /// <summary>At each tap of the whole way, with the answer still on its way, and then to the end: everything is there once.</summary>
        [Test]
        public void NothingIsLostOrThereTwice([Values("Again", "Start")] string row)
        {
            string Things(NewPlayerWalk walk)
            {
                var player = walk.All.Menu.Player;
                return player.Units.Count + " heroes, " + player.Items.Count + " items, " + string.Join(" ", player.Wallet.Where(g => g.Key != "xp_small").OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Value));
            }

            At(SessionStep.OpeningFight);
            Assert.IsNull(_walk.Stuck());
            var (right, taps) = (Things(_walk), _walk.Taps);
            _walk.Dispose();
            for (var at = 0; at < taps; at++)
            {
                At(SessionStep.OpeningFight);
                _walk.All.Menu.Late = 90;
                var stuck = _walk.Stuck((n, id) =>
                {
                    if (n != at) return null;
                    _walk.All.Menu.Hold = true;
                    return () =>
                    {
                        _walk.All.Menu.Pass(WayOut.Patience + 1000);
                        if (!_walk.All.Menu.Has(Button))
                        {
                            _walk.All.Menu.Hold = false; // a page with ways of its own, and nothing that waits
                            return;
                        }
                        _walk.All.Tap(Button, 400);
                        _walk.All.Tap(Button + "/" + row, 0);
                        _walk.All.Menu.Hold = false; // while the scene loads: nobody but the way out itself has ended the menus of this one
                        Arrive(row == "Again" ? "anew" : "start");
                    };
                });
                Assert.IsNull(stuck, "tap " + at);
                Assert.AreEqual(right, Things(_walk), "tap " + at);
                _walk.Dispose();
            }
        }

        /// <summary>A pop-up that nobody can close, as the sheet before a fight that never comes.</summary>
        private sealed class Sheet : MenuPopUp
        {
            public override bool HasClose => false;
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        [Test]
        public void ItWorksOverEverything()
        {
            At(SessionStep.FirstStages);
            _walk.All.Menu.Desk.Open(new Sheet());
            _walk.All.Menu.Pass(500);
            Take("Again", "anew");
            Assert.IsNull(_walk.All.Menu.Desk.PopUp);
            _walk.All.Menu.Hold = true;
            _walk.All.Menu.Tap("Go");
            _walk.All.Menu.Pass(4000);
            Assert.IsTrue(_walk.All.Menu.Has("Word"), "it waits for an answer");
            _walk.All.Tap(Button, 400);
            _walk.All.Menu.Desk.BackPressed();
            _walk.All.Menu.Pass(300);
            Assert.IsFalse(_walk.All.Menu.Has(Button + "/Box"), "the gesture of the phone closes it");
            _walk.All.Menu.Hold = false;
        }

        /// <summary>
        /// The answers about the player come while the scene loads. The old Home would lead to the session then, on a way that has no Home any more, and after the last battle nothing would lead back.
        /// </summary>
        [Test]
        public void TheAnswersComeWhileTheSceneLoads([Values("Again", "Start")] string row)
        {
            At(SessionStep.LaterStages);
            _walk.All.Menu.Hold = true;
            _walk.All.Kill();
            Assert.IsInstanceOf<HomePage>(_walk.All.Menu.Desk.Page);
            _walk.All.Menu.Pass(WayOut.Patience + 500);
            _walk.All.Tap(Button, 400);
            _walk.All.Tap(Button + "/" + row, 0);
            _walk.All.Menu.Hold = false;
            _walk.All.Menu.Pass(1000);
            Arrive(row == "Again" ? "anew" : "start");
            Assert.AreEqual(2, _walk.All.Menu.Desk.Way.Depth, "Home lies behind the session");
            Assert.IsNull(_walk.Stuck());
        }

        /// <summary>A way without Home, whoever made it: the end of the session leads there all the same.</summary>
        [Test]
        public void TheEndLeadsHomeAlsoWithoutOneBehindIt()
        {
            At(SessionStep.LaterStages);
            var desk = _walk.All.Menu.Desk;
            desk.Way.Forget();
            desk.Way.Push(SessionPlaces.Session, new SessionPage());
            _walk.All.Menu.ComeBack();
            _walk.All.ElsewhereTo(SessionStep.Finished);
            _walk.All.Menu.Desk.Refresh();
            _walk.All.Menu.Pass(3000);
            _walk.All.Tap("Go", 1500); // first he reads what Auto does (T-266)
            Assert.IsInstanceOf<HomePage>(_walk.All.Menu.Desk.Page);
        }

        [Test]
        public void TwoTapsAreOne()
        {
            At(SessionStep.FirstStages);
            _walk.All.Tap(Button, 400);
            _walk.All.Tap(Button + "/Again", 0);
            _walk.All.Menu.Tap(Button + "/Again");
            _walk.All.Menu.Tap(Button + "/Start");
            Arrive("anew");
        }

        /// <summary>On a page with ways of its own it comes when nothing has answered for five seconds, and goes when something does. And it leaves that page behind.</summary>
        [Test]
        public void OnOtherPagesItComesOnlyWhenNothingAnswers()
        {
            At(SessionStep.FirstStages);
            var menu = _walk.All.Menu;
            menu.Desk.Go("Items");
            menu.Pass(WayOut.Patience * 2);
            Assert.IsFalse(menu.Has(Button), "nothing waits");
            var sheet = new Sheet();
            menu.Desk.Open(sheet);
            menu.Pass(WayOut.Patience - 500);
            Assert.IsFalse(menu.Has(Button), "not yet");
            menu.Pass(1000);
            Assert.IsTrue(menu.Has(Button));
            menu.Desk.Close(sheet);
            menu.Pass(300);
            Assert.IsFalse(menu.Has(Button), "it is over");
            menu.Desk.Open(new Sheet());
            menu.Pass(WayOut.Patience + 500);
            Take("Again", "anew");
            Assert.IsInstanceOf<SessionPage>(menu.Desk.Page, "from the beginning, and not where he was stuck");
            Assert.AreEqual(2, menu.Desk.Way.Depth);
        }

        /// <summary>No page of the whole way has anything there that a finger could want.</summary>
        [Test]
        public void ItIsInNobodysWay()
        {
            for (var glass = 0; glass < NewPlayerWalk.Glasses.Length; glass++)
            {
                At(SessionStep.OpeningFight, glass);
                Assert.IsNull(_walk.Stuck((n, id) =>
                {
                    var menu = _walk.All.Menu;
                    if (!menu.Has(Button)) return null;
                    var mine = menu.Place(Button);
                    foreach (var piece in menu.Pieces.Where(p => p.Hit is { } hit && !p.Id.StartsWith(Button, StringComparison.Ordinal) && p.Id != "Anywhere" && hit.X < mine.Right && mine.X < hit.Right && hit.Y < mine.Bottom && mine.Y < hit.Bottom))
                        Assert.Fail(_walk.Where() + ": " + piece.Id);
                    return null;
                }), NewPlayerWalk.Glasses[glass].Name);
                _walk.Dispose();
            }
        }
    }
}
