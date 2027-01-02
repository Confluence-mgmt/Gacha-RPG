using System;
using System.Linq;
using NUnit.Framework;

namespace Game.Robot.Tests
{
    /// <summary>What the robot understands, and what its finger does picture by picture.</summary>
    public sealed class RobotLogicTests
    {
        private const float Step = 1 / 30f;

        private static Order Read(string line) => Order.Read(line, 1080, 1920);

        [Test]
        public void ATapIsDownLongEnoughAndStaysWhereItIs()
        {
            var finger = Read("tap 540 960").Finger(Step);
            Assert.AreEqual(new[] { FingerStep.Down, FingerStep.Rests, FingerStep.Rests, FingerStep.Up }, finger.Select(f => f.Step));
            Assert.IsTrue(finger.All(f => f.X == 540 && f.Y == 960));
            // However slow the steps are, one picture sees it down.
            Assert.AreEqual(new[] { FingerStep.Down, FingerStep.Rests, FingerStep.Up }, Read("tap 1 1").Finger(.5f).Select(f => f.Step));
        }

        [Test]
        public void AHoldLastsAsLongAsItSays() => Assert.AreEqual(24 + 1, Read("hold 10 20 800").Finger(Step).Count);

        [Test]
        public void ASwipeGoesAllTheWayAndThenLetsGo()
        {
            var finger = Read("swipe 130 1600 130 1400 200").Finger(Step);
            Assert.AreEqual((FingerStep.Down, 130f, 1600f), finger[0]);
            Assert.AreEqual((FingerStep.Up, 130f, 1400f), finger[finger.Count - 1]);
            Assert.AreEqual(6 + 1, finger.Count);
            for (var i = 1; i < finger.Count; i++) Assert.LessOrEqual(finger[i].Y, finger[i - 1].Y);
            Assert.AreEqual(1400, finger[finger.Count - 2].Y, "it is there before it lets go, or the game never sees the end of the way");
        }

        /// <summary>Press, wait, pull: a mouse does that, and a thumb that is not sure.</summary>
        [Test]
        public void ADragRestsBeforeItGoes()
        {
            var finger = Read("drag 130 1600 130 1400 600 900").Finger(Step);
            Assert.AreEqual(18 + 27 + 1, finger.Count);
            Assert.AreEqual(FingerStep.Down, finger[0].Step);
            Assert.IsTrue(finger.Skip(1).Take(18).All(f => f.Step == FingerStep.Rests && f.Y == 1600));
            Assert.IsTrue(finger.Skip(19).Take(26).All(f => f.Step == FingerStep.Moves));
            Assert.AreEqual((FingerStep.Up, 130f, 1400f), finger[finger.Count - 1]);
        }

        /// <summary>Two thumbs: the second comes a moment later, and from then on both are down until both go.</summary>
        [TestCase(0, 0)]
        [TestCase(66, 2)]
        [TestCase(500, 15)]
        public void TwoFingersAreDownTogether(int later, int pictures)
        {
            var order = Read($"two 130 1600 400 1500 {later}");
            var fingers = order.Fingers(Step, 7);
            Assert.AreEqual(2, fingers.Count);
            Assert.AreEqual((0, pictures), (fingers[0].From, fingers[1].From));
            Assert.AreEqual(new[] { 8, 9 }, fingers.Select(f => f.Number), "with one number for both, the game would see one finger that jumps");
            Assert.IsTrue(fingers[0].Way.All(f => f.X == 130 && f.Y == 1600));
            Assert.IsTrue(fingers[1].Way.All(f => f.X == 400 && f.Y == 1500));
            foreach (var (_, _, way) in fingers)
            {
                Assert.AreEqual(FingerStep.Down, way[0].Step);
                Assert.AreEqual(FingerStep.Up, way[way.Count - 1].Step);
                Assert.IsTrue(way.Skip(1).Take(way.Count - 2).All(f => f.Step == FingerStep.Rests));
            }
            Assert.AreEqual(3 + 1, fingers[1].Way.Count, "as long as a tap");
            Assert.AreEqual(order.Lasts(Step), pictures + fingers[1].Way.Count);
            Assert.AreEqual(order.Lasts(Step), fingers[0].Way.Count, "they go together");
        }

        [Test]
        public void EveryOtherOrderHasOneFingerOrNone()
        {
            foreach (var line in new[] { "tap 1 1", "hold 1 1 500", "swipe 1 1 2 2 100", "drag 1 1 2 2 100 100" })
            {
                var (number, from, way) = Read(line).Fingers(Step, 7).Single();
                Assert.AreEqual((8, 0), (number, from), "never the number of a finger before it");
                CollectionAssert.AreEqual(Read(line).Finger(Step), way);
            }
            Assert.IsEmpty(Read("wait 1000").Fingers(Step, 7));
            Assert.IsEmpty(Read("clap").Fingers(Step, 7));
        }

        [Test]
        public void AWaitLastsInTheTimeOfTheGame()
        {
            Assert.AreEqual(30, Read("wait 1000").Lasts(Step));
            Assert.AreEqual(60, Read("wait 1000").Lasts(1 / 60f));
            Assert.AreEqual(0, Read("wait 0").Lasts(Step));
            Assert.IsEmpty(Read("wait 1000").Finger(Step));
            Assert.AreEqual("/a folder/1.png", Read("look /a folder/1.png").File);
            Assert.AreEqual(OrderKind.End, Read("end").Kind);
        }

        [TestCase("")]
        [TestCase("0")]
        [TestCase("press Go")]
        [TestCase("tap 1")]
        [TestCase("tap one two")]
        [TestCase("tap 1080 5")]
        [TestCase("tap -1 5")]
        [TestCase("tap NaN 5")]
        [TestCase("swipe 1 1 1 1920 100")]
        [TestCase("hold 1 1 -5")]
        [TestCase("drag 1 1 1 1 -5 5")]
        [TestCase("drag 1 1 1 1 5")]
        [TestCase("two 1 1 2 2")]
        [TestCase("two 1 1 2 1920 50")]
        [TestCase("two 1 1 2 2 -5")]
        [TestCase("wait 9999999")]
        public void WhatIsNoOrderIsRefused(string line) => Assert.Throws<FormatException>(() => Read(line));
    }

    public sealed class DeadEndTests
    {
        private static string? After(float seconds, Action<DeadEnd, int> pass)
        {
            var alarm = new DeadEnd();
            for (var i = 0; i < seconds * 2; i++) pass(alarm, i);
            return alarm.Page;
        }

        [Test]
        public void NothingToTapForTenSecondsIsOne()
        {
            Assert.IsNull(After(10, (a, i) => a.Pass(.5f, "Home", 0, 0)), "the first look only begins to count");
            Assert.AreEqual("Home", After(10.5f, (a, i) => a.Pass(.5f, "Home", 0, 0)));
        }

        [Test]
        public void AWayAnotherPageOrAFightThatGoesOnIsNone()
        {
            Assert.IsNull(After(60, (a, i) => a.Pass(.5f, "Home", i % 19 == 18 ? 1 : 0, 0)));
            Assert.IsNull(After(60, (a, i) => a.Pass(.5f, "Page " + i / 15, 0, 0)));
            Assert.IsNull(After(60, (a, i) => a.Pass(.5f, "Battle", 0, i / 15)));
        }

        [Test]
        public void ItEndsWhenThereIsAWayAgain()
        {
            var alarm = new DeadEnd();
            for (var i = 0; i < 30; i++) alarm.Pass(.5f, "Story", 0, 0);
            Assert.AreEqual("Story", alarm.Page);
            alarm.Pass(.5f, "Story", 1, 0);
            Assert.IsNull(alarm.Page);
        }
    }
}
