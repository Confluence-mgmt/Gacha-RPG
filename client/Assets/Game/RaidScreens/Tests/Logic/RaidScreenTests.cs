using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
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

        private sealed class Elsewhere : MenuPage
        {
            public override string? Title => "Elsewhere";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        /// <param name="tabs">All six, as in the game.</param>
        private void Open(Glass glass, bool tabs = false)
        {
            _menu = new PaperMenu(glass, RoomPlaces.All().Concat(QuestPlaces.All()).Append(RaidPlaces.Raid()).Concat((tabs ? new[] { "Units", "Equip", "Shop", "Summon", "Menu" } : Array.Empty<string>()).Select(tab => new MenuPlace(tab, () => new Elsewhere()))).ToArray());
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
            Assert.AreEqual(Things.Icon("raid_core"), _menu.Part("Cores").Icon, "the same core as among the rewards");
            Assert.IsFalse(_menu.Has("Back"));
        }

        [Test]
        public void TheRowsSayWhoAndHowMuch()
        {
            Go();
            StringAssert.Contains("200001", _menu.Part("Row/0").Text);
            Assert.AreEqual("34", _menu.Part("Row/0").Text3);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual("raid_crown_" + (i + 1), _menu.Part("First/" + i + "/Crown").Art, "gold, silver, bronze");
                StringAssert.Contains((i + 1).ToString(), _menu.Part("Row/" + i).Text2, "and never by the color alone");
                var (row, crown) = (_menu.Place("Row/" + i), _menu.Place("First/" + i + "/Crown"));
                Assert.That(crown.X >= row.X && crown.Right <= row.Right && crown.Y >= row.Y && crown.Bottom <= row.Bottom, "in its own row");
            }
            Assert.AreEqual(3, new[] { 0, 1, 2 }.Select(i => _menu.Part("First/" + i + "/Edge").Tint).Distinct().Count());
            Assert.IsFalse(_menu.Has("First/3/Crown"));
            Assert.AreEqual(new[] { "head_u02", "head_u03", "head_u15", "icon_hooded" }, Enumerable.Range(0, 4).Select(i => _menu.Part("Face/" + i).Art).ToArray(), "each has the face of who leads, and who is not shown has none");
            Assert.AreEqual(1, _menu.Ids.Count(id => _menu.Part(id).Art == "icon_hooded"), "the hood is for that one alone, as in the arena");
            Assert.AreEqual("head_u01", _menu.Part("Mine/Head").Art);
            StringAssert.DoesNotContain("0", _menu.Part("Row/3").Text, "one who is not shown has no number");
            StringAssert.Contains("1,204", _menu.Part("Mine").Text2);
            Assert.AreEqual(RaidPage.Own, _menu.Part("Mine").Tint);
            Assert.AreNotEqual(RaidPage.Own, _menu.Part("Row/3").Tint, "nobody else has this color");
        }

        /// <summary>The boss fills the head of the page from side to side and lies behind the title, and every boss of the config has the picture of his element.</summary>
        [Test]
        public void TheBossIsLargeBehindTheTitle()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                Close();
                Open(glass);
                Go();
                var boss = _menu.Place("Boss/Picture");
                Assert.That(boss.X <= 0 && boss.Right >= glass.Width, name);
                Assert.That(boss.Height, Is.GreaterThan(500), name);
                var title = _menu.Place("Title");
                Assert.That(boss.Y < title.Y + 10 && boss.Bottom > title.Bottom + 200, name);
                var ids = _menu.Pieces.Select(p => p.Id).ToList();
                Assert.Less(ids.IndexOf("Boss/Picture"), ids.FindIndex(i => i.StartsWith("Title", StringComparison.Ordinal)), "behind");
            }
            var pictures = PaperMenu.Config.WeeklyRaid!.Bosses.ToDictionary(b => b.Id, b => RaidPlaces.Picture(_menu.Desk, b.Levels[0]));
            Assert.AreEqual(pictures.Count, pictures.Values.Distinct().Count(), "no two bosses look the same: " + string.Join(" ", pictures));
        }

        /// <summary>Both large buttons are painted, and dull without their picture when they cannot be used.</summary>
        [Test]
        public void BothButtonsArePainted()
        {
            Go();
            var pictures = new[] { "Start", "Join" }.Select(id => _menu.Pieces.First(p => p.Id == id).Picture).ToArray();
            CollectionAssert.AreEqual(new[] { "raid_open", "button-friend" }, pictures);
            Assert.AreEqual(PaperMenu.Words.Text("raid.start"), _menu.Part("Start/Word").Text);
        }

        /// <summary>A level says with words and shape that the energy is missing, and its button leads where the whole row leads.</summary>
        [Test]
        public void TheLevelsSayWhatTheyGiveAndWhatIsMissing()
        {
            Go();
            Tap("Start");
            Assert.AreEqual(PaperMenu.Words.Text("raid.dear", ("energy", 12), ("cost", 20)), _menu.Part("Level/4/Dear").Text);
            Assert.AreEqual("off", _menu.Part("Go/4").Tint);
            Assert.AreEqual(PaperMenu.Words.Text("raid.hardest"), _menu.Part("Level/4").Flag);
            Assert.AreEqual("4,000", _menu.Part("Level/4/Count/0").Text);
            Assert.AreEqual("5", _menu.Part("Level/4/Count/1").Text);
            Tap("Join");
            Assert.IsInstanceOf<JoinPage>(_menu.Desk.Page, "nobody stands before a closed door: to join costs nothing");
            Tap("Back");
            Tap("Go/4");
            Assert.AreEqual("raid_" + _raid.Info.Levels[4].Raid, _menu.Desk.Page!.With);
        }

        /// <summary>What was asked once is not asked again until the page comes up anew.</summary>
        [Test]
        public void TheTabsTurnTheRanking()
        {
            Go();
            Tap("By/damage");
            Assert.AreEqual("10,400,000", _menu.Part("Row/0").Text3);
            Tap("Who/friends");
            Assert.AreEqual(RaidPage.Own, _menu.Part("Row/1").Tint, "also in the list of friends");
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
                Assert.AreEqual(PaperMenu.Words.Text("refused.progress_feature_locked"), _menu.Part("Box").Text2, id);
                Tap("Close");
            }

            // What the menus know about it is more, and stands there instead.
            _menu.Player.Progress.Unlocks = new[] { new UnlockInfo { What = Unlock.WeeklyRaid, Rank = 60 } };
            _menu.Desk.Go(MenuFrame.Home);
            _menu.Pass(1000);
            _menu.Desk.Refresh();
            _menu.Pass(1000);
            Go();
            Tap("Start");
            StringAssert.Contains("60", _menu.Part("Box").Text2);
            Tap("Close");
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
            StringAssert.Contains(Stages.Cost(_menu.Desk, Stages.Row(_menu.Desk, "raid_" + _raid.Info.Levels[4].Raid)!).ToString(), _menu.Part("Level/4/Dear").Text);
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
            StringAssert.Contains(Stages.Thing(_menu.Desk, "crystals", 50), _menu.Part("Full/4").Text2);
            StringAssert.Contains(Stages.Thing(_menu.Desk, "raid_core", 5), _menu.Part("Full/4").Text2);
            Assert.AreEqual(PaperMenu.Words.Text("raid.frame_open"), _menu.Part("Frame/4").Text2);
            Assert.IsFalse(_menu.Has("Frame/0"));
            Tap("Close");
            Assert.IsFalse(_menu.Has("Always/4"));
        }

        /// <summary>The week ends while he looks. Not every phone asks in the first second, and none with every picture. When the server still has the old week it is asked again.</summary>
        [Test]
        public void ANewWeekComesByItself([Values("page", "levels")] string where)
        {
            const int ends = 10_000;
            _raid.Info.EndsAtMs = _menu.Server.TimeMs + ends;
            Go();
            if (where == "levels") Tap("Start");
            var before = _raid.InfoAsked;
            _menu.Pass(ends + 500 - _menu.Time); // the way to the levels takes a second more: counted from here, it once looked after 1.5 s, when 1 phone in 118 may have asked
            Assert.AreEqual(before, _raid.InfoAsked, "in the first second nobody asks");
            _menu.Pass(MenuDesk.DaySpread);
            Assert.AreEqual(before + 1, _raid.InfoAsked);
            _raid.Info.EndsAtMs += 7 * 86_400_000L;
            _menu.Pass(WeekAgainMs);
            Assert.AreEqual(before + 2, _raid.InfoAsked, "it had the old week still");
            _menu.Pass(4 * WeekAgainMs);
            Assert.AreEqual(before + 2, _raid.InfoAsked);
        }

        private const int WeekAgainMs = 122_000;

        /// <summary>The answer needs a while. Until then nobody asks a second time.</summary>
        [Test]
        public void ANewWeekIsAskedForOnce()
        {
            _raid.Info.EndsAtMs = _menu.Server.TimeMs + 5000;
            Go();
            var before = _raid.InfoAsked;
            var held = new TaskCompletionSource<bool>();
            _menu.Server.Slow = () => held.Task;
            _menu.Pass(5000 + MenuDesk.DaySpread);
            Assert.AreEqual(before + 1, _raid.InfoAsked);
            _menu.Server.Slow = null;
            held.SetResult(true);
        }

        /// <summary>He comes back from a fight: a full win is gone, and the boss is another one.</summary>
        [Test]
        public void TheLevelsAreNewAfterAFight()
        {
            Go();
            Tap("Start");
            StringAssert.Contains("3/5", _menu.Part("Title").Text2);
            Tap("Level/0");
            Assert.IsInstanceOf<OpenPage>(_menu.Desk.Page);
            var other = PaperMenu.Config.WeeklyRaid!.Bosses[1];
            (_raid.Info.FullWinsLeft, _raid.Info.Boss) = (1, other.Id);
            for (var i = 0; i < _raid.Info.Levels.Length; i++) _raid.Info.Levels[i].Raid = other.Levels[i];
            Tap("Back");
            Assert.IsInstanceOf<LevelsPage>(_menu.Desk.Page);
            StringAssert.Contains("1/5", _menu.Part("Title").Text2);
            Assert.AreEqual(PaperMenu.Words.Name("raid." + other.Id), _menu.Part("Boss").Text);
            Tap("Level/0");
            Assert.AreEqual("raid_" + other.Levels[0], _menu.Desk.Page!.With);

            _raid.Info = new WeeklyRaidInfo { Refused = WeeklyRaidErrorCodes.NoRaidNow };
            Tap("Back");
            _menu.Pass(1500);
            Assert.IsInstanceOf<RaidPage>(_menu.Desk.Page, "there is none any more");
            CollectionAssert.IsEmpty(_menu.Faults);
        }

        /// <summary>The first answer did not come. A tap asks again, so no button is without an answer.</summary>
        [Test]
        public void ATapAsksAgainWhenNothingHasCome([Values("Start", "Join", "Rewards")] string button)
        {
            _menu.Server.Offline = true;
            Go();
            if (_menu.Has("Close")) Tap("Close");
            Tap(button);
            Assert.IsTrue(_menu.Has("Close"), "the player reads that there is no connection");
            Tap("Close");
            _menu.Server.Offline = false;
            Tap(button);
            Assert.IsTrue(_menu.Has("Row/0"));
            Tap(button);
            Assert.IsTrue(button == "Rewards" ? _menu.Has("Always/4") : !(_menu.Desk.Page is RaidPage), button);
        }

        [Test]
        public void ARankingThatDidNotComeIsAskedForAgain()
        {
            Go();
            _menu.Server.Accidents.Enqueue(FakeServer.Accident.Fault);
            Tap("By/damage");
            _menu.Pass(1000);
            Assert.AreEqual("10,400,000", _menu.Part("Row/0").Text3);
        }

        /// <summary>An answer from before the page began anew says how it was before the fight.</summary>
        [Test]
        public void ALateRankingDoesNotCount()
        {
            Go();
            var held = new List<TaskCompletionSource<bool>>();
            _menu.Server.Slow = () =>
            {
                held.Add(new TaskCompletionSource<bool>());
                return held[held.Count - 1].Task;
            };
            Tap("By/damage"); // with the old numbers
            Assert.AreEqual(1, held.Count);
            _menu.Desk.Load(_menu.Desk.Page!);
            _raid.Damage = new WeeklyRaidRanking { Boss = _raid.Info.Boss, Top = new[] { new WeeklyRaidPlace { Place = 1, Tag = 200_001, Value = 77 } } };
            _menu.Pass(100);
            held[1].SetResult(true); // the info: it begins anew
            _menu.Pass(100);
            held[2].SetResult(true);
            _menu.Pass(100);
            Assert.AreEqual("77", _menu.Part("Row/0").Text3);
            held[0].SetResult(true);
            _menu.Server.Slow = null;
            _menu.Pass(100);
            Assert.AreEqual("77", _menu.Part("Row/0").Text3);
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
            Open(glass, true);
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
