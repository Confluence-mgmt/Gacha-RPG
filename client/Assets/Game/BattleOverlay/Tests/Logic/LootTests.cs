using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-219: what I win is counted at the top, and how far I am stands on the way.</summary>
    public sealed class LootTests
    {
        private static readonly string[] Names = { "Chests", "Crystals", "Gold" };

        /// <summary>
        /// Nothing before the last blow, whatever anybody says. Then the counters run up, never beyond what was given, never back, and stand at exactly that. Nothing else lies on them, and what flies
        /// goes from the fallen giant up to them.
        /// </summary>
        [Test]
        public void TheCountersShowWhatWasGivenAndNoMore([Values(0, 1, 2)] int glass)
        {
            var given = new LootGiven(4, 150, 12_800);
            var desk = new Desk(Fights.Start(1), glass);
            desk.Rest(1);
            desk.Overlay.Give(given);
            desk.Picture();
            Assert.IsFalse(desk.Overlay.IsLootShown || On(desk).Any(), "a promise that a defeat takes back");
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Standing);
            Assert.AreEqual(BattleOutcome.Victory, desk.Fight.State.Outcome);
            desk.Rest(.3f);
            Assert.IsEmpty(On(desk), "the server has not answered yet");
            desk.Overlay.Give(given);
            desk.Overlay.Give(new LootGiven(99, 99, 99));

            var before = new long[3];
            var ran = new int[3];
            var (flew, highest, seconds) = (new HashSet<string>(), float.PositiveInfinity, 0f);
            for (; seconds < 2.4f; seconds += Fights.Picture)
            {
                desk.Picture();
                var now = Names.Select(n => Number(desk, n)).ToArray();
                for (var i = 0; i < 3; i++) ran[i] += now[i] > before[i] ? 1 : 0;
                for (var i = 0; i < 3; i++) Assert.That(now[i], Is.InRange(before[i], new[] { given.Chests, given.Crystals, given.Gold }[i]), Names[i]);
                before = now;
                foreach (var flying in desk.Overlay.Sheet.Groups.Where(g => g.On && g.Id.StartsWith("Loot fly/", StringComparison.Ordinal)))
                {
                    flew.Add(flying.Id);
                    highest = Math.Min(highest, flying.Y);
                    Assert.That(flying.X, Is.InRange(0, desk.Glass.Width));
                }
                LabelTests.AssertNoneLiesOnAnother(LabelTests.Seen(desk), "loot after " + seconds);
            }
            CollectionAssert.AreEqual(new long[] { 4, 150, 12_800 }, before, "all of it, before the word of the victory has gone");
            Assert.IsTrue(ran[0] == 3 && ran[1] > 10 && ran[2] > 10, "the numbers run up with what arrives, and do not stand there at once: " + string.Join(" ", ran));
            Assert.IsFalse(desk.Group("Auto").On || desk.Group("Speed").On, "buttons that do nothing any more");
            Assert.AreEqual(3 + 9 + 5, flew.Count);
            Assert.Less(highest, desk.BoxOf("Menu").Bottom + 20, "up to the counters");
        }

        /// <summary>However much it is, all of it stands between the two buttons.</summary>
        [Test]
        public void MuchHasRoomToo([Values(0, 1, 2)] int glass)
        {
            var desk = Won(glass);
            desk.Overlay.Give(new LootGiven(15, 12_500, 9_876_543));
            desk.Rest(2.3f);
            Assert.AreEqual(9_876_543, Number(desk, "Gold"));
            LabelTests.AssertNoneLiesOnAnother(LabelTests.Seen(desk), "much");
        }

        /// <summary>One kind alone stands in the middle, and what there is none of has no counter.</summary>
        [Test]
        public void WhatIsNotThereHasNoCounter()
        {
            var desk = Won();
            desk.Overlay.Give(new LootGiven(0, 0, 0));
            desk.Rest(.2f);
            Assert.IsFalse(desk.Overlay.IsLootShown);
            desk.Overlay.Give(new LootGiven(0, 0, 500));
            desk.Rest(.2f);
            CollectionAssert.AreEqual(new[] { "Loot/Gold" }, On(desk));
            Assert.AreEqual(desk.Glass.Width / 2, desk.Group("Loot/Gold")["/Plate"].Box.MiddleX, 8);
        }

        /// <summary>Whoever loses has won nothing, also when an answer should come.</summary>
        [Test]
        public void ADefeatShowsNothing()
        {
            var desk = new Desk(OverlayPictures.Order(Fights.Config, true).Start(Fights.Config));
            desk.Fight.SkipMoment();
            desk.Until(() => desk.Fight.IsOver);
            Assert.AreEqual(BattleOutcome.Defeat, desk.Fight.State.Outcome);
            desk.Overlay.Give(new LootGiven(1, 1, 1));
            desk.Rest(.5f);
            Assert.IsEmpty(On(desk));
        }

        /// <summary>
        /// Between two battles: a line from START to LAST BATTLE with a stop for each, and the mark goes on from the one that is won to the next one, never back. What lies behind it is gold, and
        /// the words say which battle comes.
        /// </summary>
        [Test]
        public void TheWayLeadsOn([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            var waves = desk.Fight.State.WaveCount;
            Assert.AreEqual(3, waves);
            var way = desk.Group("Way");
            var stops = Enumerable.Range(1, waves).Select(i => way["/Stop " + i].Box.MiddleX).ToArray();
            Assert.IsTrue(stops[0] > stops[1] && stops[1] > stops[2], "the party walks to the left");
            Assert.AreEqual(stops[0], way["/Line"].Box.Right, 4);
            Assert.AreEqual(stops[2], way["/Line"].Box.X, 4);
            for (var wave = 1; wave < waves; wave++)
            {
                desk.Until(() => way.On && way.Alpha > .5f);
                Assert.AreEqual(wave, desk.Fight.Moment.Wave);
                Assert.AreEqual(stops[wave - 1], way["/Mark"].Box.MiddleX, 3, "from where it was won");
                Assert.AreEqual($"{wave + 1}/{waves}", string.Concat(way["/Count"].Text.Where(c => char.IsDigit(c) || c == '/')), way["/Count"].Text);
                Assert.IsTrue(way["/Start"].On && way["/Last"].On && way["/Stage"].On);
                var last = way["/Mark"].Box.MiddleX;
                while (way.On)
                {
                    var at = way["/Mark"].Box.MiddleX;
                    Assert.LessOrEqual(at, last + .01f, "never back");
                    Assert.AreEqual(at, way["/Gone"].Box.X, 1, "gold up to the mark");
                    Assert.AreEqual(stops[0], way["/Gone"].Box.Right, 1);
                    for (var i = 0; i < waves; i++) if (Math.Abs(stops[i] - at) > 3) Assert.AreEqual(stops[i] > at ? "orb_on" : "orb", way["/Stop " + (i + 1)].Picture);
                    last = at;
                    desk.Picture();
                }
                Assert.AreEqual(stops[wave], last, 3, "to where the next one waits");
            }
        }

        private static Desk Won(int glass = 0)
        {
            var desk = new Desk(Fights.Start(1), glass);
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Standing);
            return desk;
        }

        private static string[] On(Desk desk) => desk.Overlay.Sheet.Groups.Where(g => g.On && g.Id.StartsWith("Loot/", StringComparison.Ordinal)).Select(g => g.Id).ToArray();
        private static long Number(Desk desk, string name) => long.Parse(desk.Group("Loot/" + name)["/Number"].Text, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
    }
}
