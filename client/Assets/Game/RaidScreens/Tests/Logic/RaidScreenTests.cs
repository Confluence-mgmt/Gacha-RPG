using System;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.RoomScreens;
using Game.RoomScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.RaidScreens.Tests
{
    /// <summary>The raid of the week: its page, its levels, its rewards, and the way into a room.</summary>
    public sealed class RaidScreenTests
    {
        private PaperMenu _menu = null!;
        private RaidCalls _raid = null!;
        private FakeRooms _rooms = null!;

        [SetUp]
        public void Open() => Open(PaperMenu.Glasses[0].Glass);

        private void Open(Glass glass)
        {
            _menu = new PaperMenu(glass, RoomPlaces.All().Concat(QuestPlaces.All()).Append(RaidPlaces.Raid()).ToArray());
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _raid = new RaidCalls(_menu.Player, PaperMenu.Config);
            _rooms = new FakeRooms(_menu.Player, PaperMenu.Config);
            _menu.Player.Wallet["raid_core"] = 14;
            _menu.Start();
        }

        [TearDown]
        public void Close()
        {
            _menu.Dispose();
            _rooms.Dispose();
        }

        private void Go()
        {
            _menu.Desk.Go(RaidPlaces.Id);
            _menu.Pass(1000);
        }

        private void Tap(string id)
        {
            _menu.Tap(id);
            _menu.Pass(1000);
        }

        /// <summary>
        /// Every part stands where the recording has it (docs/REFERENCE_TOUR.md, "Raid"): what hangs at the top 140 lower for our higher
        /// glass, what stands at the foot as far from the bottom.
        /// </summary>
        [Test]
        public void Page()
        {
            Go();
            var table = new[]
            {
                ("By/wins", 47f, 657f, 478f), ("By/damage", 557, 657, 476), ("Who/top", 47, 759, 321), ("Who/friends", 380, 759, 322), ("Who/me", 713, 759, 320),
                ("Row/0", 47, 867, 986), ("Row/1", 47, 1001, 986),
            };
            var glass = PaperMenu.Glasses[0].Glass;
            foreach (var (id, x, y, width) in table)
            {
                var at = _menu.Place(id);
                Assert.AreEqual(x + (glass.Width - 1080) / 2, at.X, 1, id);
                Assert.AreEqual(y - 140 + glass.Above, at.Y, 1, id);
                Assert.AreEqual(width, at.Width, 1, id);
            }
            var foot = _menu.Place("Tabs/Home").Y;
            foreach (var id in new[] { "Mine", "Start", "Join", "Rewards", "Cores" }) Assert.LessOrEqual(_menu.Place(id).Bottom, foot, id);
            Assert.LessOrEqual(_menu.Place("Mine").Bottom, _menu.Place("Start").Y);
            Assert.LessOrEqual(_menu.Place("Start").Bottom, _menu.Place("Rewards").Y);
            Assert.AreEqual(_menu.Place("Start").Y, _menu.Place("Join").Y);
            Assert.AreEqual(State.Selected, _menu.Part("By/wins").State);
            Assert.AreEqual(State.Selected, _menu.Part("Who/top").State);
            StringAssert.Contains("3/5", _menu.Part("Title").Text2);
            StringAssert.Contains("14", _menu.Part("Cores").Text);
            Assert.IsFalse(_menu.Has("Back"));
        }

        [Test]
        public void TheRowsSayWhoAndHowMuch()
        {
            Go();
            StringAssert.Contains("200001", _menu.Part("Row/0").Text);
            Assert.AreEqual("34", _menu.Part("Row/0").Text3);
            Assert.AreEqual("star", _menu.Part("Row/2").Icon);
            Assert.AreEqual("units", _menu.Part("Row/3").Icon);
            StringAssert.DoesNotContain("0", _menu.Part("Row/3").Text, "one who is not shown has no number");
            Assert.AreEqual("friend", _menu.Part("Row/4").Icon);
            StringAssert.Contains("1,204", _menu.Part("Mine").Text2);
            Assert.AreEqual("support", _menu.Part("Mine").Tint);
        }

        /// <summary>What was asked once is not asked again until the page comes up anew.</summary>
        [Test]
        public void TheTabsTurnTheRanking()
        {
            Go();
            Tap("By/damage");
            Assert.AreEqual("10,400,000", _menu.Part("Row/0").Text3);
            Tap("Who/friends");
            Assert.AreEqual("support", _menu.Part("Row/1").Tint);
            Tap("Who/me");
            StringAssert.Contains("12", _menu.Part("Row/1").Text2);
            Assert.AreEqual("7", _menu.Part("Row/1").Text3);
            Tap("By/wins");
            Tap("Who/top");
            CollectionAssert.AreEqual(new[] { (WeeklyRaidRankingBy.Wins, false), (WeeklyRaidRankingBy.Damage, false), (WeeklyRaidRankingBy.Damage, true), (WeeklyRaidRankingBy.Wins, true) }, _raid.Asked);
        }

        [Test]
        public void ALongListWalks()
        {
            Go();
            Tap("By/damage");
            _menu.Scroll(134 * 60);
            _menu.Pass(100);
            Assert.IsTrue(_menu.Pieces.Any(p => p.Text != null && p.Text.Contains("200062")));
        }

        [Test]
        public void NobodyYet()
        {
            _raid.Wins = new WeeklyRaidRanking { Boss = _raid.Info.Boss, EndsAtMs = _raid.Info.EndsAtMs };
            Go();
            Assert.IsTrue(_menu.Has("None"));
            Assert.AreEqual(PaperMenu.Words.Text("raid.no_place"), _menu.Part("Mine").Text2);
        }

        /// <summary>Who cannot play it yet may look. The two buttons are dull and say what is missing.</summary>
        [Test]
        public void WhoCannotPlayMayLook()
        {
            _raid.Info.Refused = ProgressErrorCodes.FeatureLocked;
            Go();
            Assert.IsTrue(_menu.Has("Row/0"));
            foreach (var id in new[] { "Start", "Join" })
            {
                Assert.AreEqual("off", _menu.Part(id).Tint);
                Tap(id);
                Assert.IsInstanceOf<RaidPage>(_menu.Desk.Page);
                Assert.IsTrue(_menu.Has("Close"), id);
                Tap("Close");
            }
            CollectionAssert.IsEmpty(_menu.Faults);
        }

        [Test]
        public void NoBossThisWeek()
        {
            _raid.Info = new WeeklyRaidInfo { Refused = WeeklyRaidErrorCodes.NoRaidNow };
            _raid.Wins = new WeeklyRaidRanking { Refused = WeeklyRaidErrorCodes.NoRaidNow };
            Go();
            Assert.AreEqual(PaperMenu.Words.Text("refused.weekly_raid_none_now"), _menu.Part("None").Text2);
            Assert.IsFalse(_menu.Has("Boss"));
            Tap("Rewards");
            Tap("Start");
            Assert.IsTrue(_menu.Has("Close"));
            CollectionAssert.IsEmpty(_menu.Faults);
        }

        /// <summary>From the page to the level to the room, with the stage of that level and nothing else.</summary>
        [Test]
        public void StartLeadsThroughTheLevels()
        {
            Go();
            Tap("Start");
            Assert.IsInstanceOf<LevelsPage>(_menu.Desk.Page);
            foreach (var rule in _raid.Info.Rules)
            {
                Assert.IsTrue(PaperMenu.Words.HasText("raid.rule." + rule), "no words for " + rule);
                Assert.AreNotEqual(rule, _menu.Part("Rule/" + rule).Text);
            }
            StringAssert.Contains(Stages.Cost(_menu.Desk, Stages.Row(_menu.Desk, "raid_" + _raid.Info.Levels[4].Raid)!).ToString(), _menu.Part("Level/4").Text3);
            Tap("Level/4");
            Assert.IsInstanceOf<OpenPage>(_menu.Desk.Page);
            Assert.AreEqual("raid_" + _raid.Info.Levels[4].Raid, _menu.Desk.Page!.With);
        }

        /// <summary>Every rule that any boss of the config has, also of the weeks to come.</summary>
        [Test]
        public void EveryRuleHasWords()
        {
            var rules = PaperMenu.Config.WeeklyRaid!.Bosses.SelectMany(b => b.Rules).ToArray();
            CollectionAssert.IsNotEmpty(rules);
            CollectionAssert.IsEmpty(rules.Where(r => !PaperMenu.Words.HasText("raid.rule." + r)));
        }

        /// <summary>The server has a newer game than this phone.</summary>
        [Test]
        public void ALevelThatTheAppDoesNotKnow()
        {
            _raid.Info.Levels[4].Raid = "dawn_herald_9";
            Go();
            Tap("Start");
            Assert.AreEqual("off", _menu.Part("Level/4").Tint);
            Tap("Level/4");
            Assert.IsInstanceOf<LevelsPage>(_menu.Desk.Page);
            Assert.IsTrue(_menu.Has("Close"));
        }

        [Test]
        public void JoinLeadsToTheRooms()
        {
            Go();
            Tap("Join");
            Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page);
        }

        [Test]
        public void TheRewardsAreThoseOfTheServer()
        {
            Go();
            Tap("Rewards");
            StringAssert.Contains("20/100", _menu.Part("Crystals").Text);
            StringAssert.Contains("4,000", _menu.Part("Always/4").Text2);
            Assert.AreEqual(PaperMenu.Words.Text("raid.frame_open"), _menu.Part("Frame/4").Text2);
            Assert.IsFalse(_menu.Has("Frame/0"));
            Tap("Close");
            Assert.IsFalse(_menu.Has("Always/4"));
        }

        /// <summary>The week ends while he looks. Once, not with every picture.</summary>
        [Test]
        public void ANewWeekComesByItself()
        {
            _raid.Info.EndsAtMs = _menu.Server.TimeMs + 5000;
            Go();
            var before = _raid.Asked.Count;
            _menu.Pass(8000);
            Assert.AreEqual(before + 1, _raid.Asked.Count);
        }

        [Test]
        public void TheWordsFit()
        {
            foreach (var (name, glass) in PaperMenu.Glasses) Walk(glass, page => CollectionAssert.IsEmpty(_menu.Pieces.Where(p => p.Kind == PieceKind.Word && !Letters.Fit(p, _menu.Look)).Select(p => $"{p.Id} \"{p.Text}\""), name + " " + page));
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses) Walk(glass, page => _menu.WritePieces("Raid-" + page, name));
        }

        private void Walk(Glass glass, Action<string> look)
        {
            Close();
            Open(glass);
            Go();
            look("page");
            Tap("By/damage");
            look("damage");
            Tap("Who/me");
            look("me");
            Tap("Rewards");
            look("rewards");
            Tap("Close");
            Tap("Start");
            look("levels");
        }
    }
}
