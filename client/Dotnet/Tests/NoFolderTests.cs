using System;
using System.IO;
using Game.App;
using Game.ArenaScreens;
using Game.BattleOverlay;
using Game.Comfort;
using Game.Contracts;
using Game.Impact;
using Game.Purchases;
using Game.Results;
using Game.Resume;
using Game.Story;
using Game.SummonScreens;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// A phone that says no private folder: everybody who keeps a file gets PrivateFolder.Nowhere. Each remembers as long as the app runs, as on a full
    /// phone, says so to the log and throws nothing. The start itself: PhoneFolderTests.AFolderThatIsNotThere.
    /// </summary>
    public sealed class NoFolderTests
    {
        private volatile int _said;

        [SetUp]
        public void Begin() => _said = 0;

        [TearDown]
        public void NothingWasMade()
        {
            Assert.Greater(_said, 0, "a line in the log");
            Assert.IsFalse(Directory.Exists(PrivateFolder.Nowhere));
        }

        [Test]
        public void TheSettings()
        {
            var settings = new ComfortSettings(Of("comfort.json"), Say) { ReducedShake = true };
            settings.Save();
            Assert.IsTrue(settings.ReducedShake);
        }

        [Test]
        public void TheSpeedOfAFight() => Assert.AreEqual(2, new SavedSpeed(Of("battle-speed.txt"), Say) { Speed = 2 }.Speed);

        [Test]
        public void TheCutIns()
        {
            var seen = new SeenCutIns(Of("cut-ins.json"), Say) { Mode = CutInMode.Short };
            seen.Save();
            Assert.AreEqual(CutInMode.Short, seen.Mode);
        }

        [Test]
        public void TheScenes()
        {
            var player = Guid.NewGuid();
            var story = new StoryMemory(Of("story"), () => player, Say).Mine();
            story.SetSeen("a");
            Assert.IsTrue(story.Seen("a"));
        }

        [Test]
        public void ThePurchasesThatWait()
        {
            var notes = new WaitNotes(Of("purchases"), Say);
            var player = Guid.NewGuid();
            notes.Add(new WaitNote(player, "crystals_5", Guid.NewGuid(), 1));
            Assert.IsNotNull(notes.Find(player, "crystals_5"));
        }

        [Test]
        public void ThePulls()
        {
            var pulls = new PullMemory(Of("pulls"), Say);
            var (player, request) = (Guid.NewGuid(), new PullRequest { RequestId = Guid.NewGuid() });
            pulls.Keep(new KeptPull(player, 1, request));
            Assert.AreEqual(1, pulls.Of(player).Count);
            pulls.Forget(request.RequestId);
            Assert.AreEqual(0, pulls.Of(player).Count);
        }

        [Test]
        public void TheEndOfAFight()
        {
            var keeper = new ResultKeeper(Of("result"), Say);
            var result = new FightResult(Guid.NewGuid(), "s1_1", new long[0], new FinishBattleRequest { RequestId = Guid.NewGuid() }, new UnitSums[0]);
            keeper.Keep(result);
            Assert.AreSame(result, keeper.Of(result.Player));
            keeper.Forget(result);
        }

        [Test]
        public void TheTapsOfAFight()
        {
            var fights = new SavedFights(Of("taps"), Say);
            var name = new FightName(Guid.NewGuid(), Guid.NewGuid(), "1.0", "config", 1);
            Assert.IsFalse(fights.TryRead(name, out _, out _));
            using (var writer = fights.Writer(name, null, 1))
                Assert.That(() => writer.Fails, Is.True.After(5000, 10), "it tries again and again, on a thread of its own, and the fight goes on");
            fights.Forget(name.Player, name.Token);
        }

        [Test]
        public void TheArena()
        {
            var notes = new ArenaNotes(Of("arena-taps"), Say);
            var ask = notes.Ask(out var isOld);
            Assert.IsFalse(isOld);
            Assert.AreSame(ask, notes.Ask(out isOld));
            Assert.IsTrue(isOld);
            notes.Answered();
        }

        private static string Of(string name) => Path.Combine(PrivateFolder.Nowhere, name);

        private void Say(string text) => _said = 1; // from the thread of the taps too
    }
}
