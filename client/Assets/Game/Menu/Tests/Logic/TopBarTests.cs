using System;
using System.Linq;
using Game.Contracts;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    public sealed class TopBarTests
    {
        [Test]
        public void FollowsTheServer()
        {
            using var menu = new PaperMenu();
            Assert.AreEqual(12, menu.Player.Energy.Points);
            menu.Start();
            Assert.AreEqual("184,250", menu.Part("Top/Gold").Text);
            Assert.AreEqual("1,460", menu.Part("Top/Crystals").Text, "paid and free together");
            Assert.AreEqual("Rank 42", menu.Part("Top/Rank").Text);
            Assert.AreEqual("3,090", menu.Part("Top/Rank").Text2, "what is missing for the next rank");
            Assert.AreEqual(5030f / 8120, menu.Part("Top/Rank").Value, .001f);
            Assert.AreEqual("12/119", menu.Part("Top/Energy").Text2);

            // Up, and down again: the number runs, and every step on the way lies between the two.
            menu.Desk.Player.Take(menu.Player.Got(FakeGoods(("gold", 20_000))));
            Runs(menu, "Top/Gold", 184_250, 204_250);
            menu.Player.Pay(FakeGoods(("gold", 100_000), ("crystals", 460)));
            menu.Desk.Player.Take(menu.Player.Now(new[] { "gold" }));
            Runs(menu, "Top/Gold", 204_250, 104_250);
            Assert.AreEqual("1,000", menu.Part("Top/Crystals").Text);

            // A win brings rank and full energy.
            menu.Desk.Player.Take(new RankEarned { After = new RankProgress { Rank = 43, Xp = 10, Need = 8300 }, Energy = new EnergyInfo { Points = 120, Cap = 120 } });
            menu.Pass(20);
            Assert.AreEqual("Rank 43", menu.Part("Top/Rank").Text);
            Assert.AreEqual("120/120", menu.Part("Top/Energy").Text2);
            Assert.AreEqual("Energy", menu.Part("Top/Energy").Text, "full: nothing to wait for");
            Assert.AreEqual(1, menu.Part("Top/Energy").Value);
        }

        /// <summary>The app was away for long: the bar and the page that stands there ask again.</summary>
        [Test]
        public void ComingBackAsksAgain()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Player.Wallet["gold"] = 7;
            menu.Player.Rank = new RankProgress { Rank = 44, Xp = 1, Need = 8300 };
            menu.Desk.Refresh();
            menu.Pass(3000);
            Assert.AreEqual("7", menu.Part("Top/Gold").Text);
            Assert.AreEqual("Rank 44", menu.Part("Top/Rank").Text);
        }

        [Test]
        public void EnergyComesWithTheClockOfTheServer()
        {
            using var menu = new PaperMenu();
            menu.Start();
            ToFullSecond(menu);
            var before = Seconds(menu.Part("Top/Energy").Text!);
            menu.Pass(30_000);
            Assert.AreEqual(before - 30, Seconds(menu.Part("Top/Energy").Text!), 1);
            menu.Pass((before - 29) * 1000);
            Assert.AreEqual("13/119", menu.Part("Top/Energy").Text2);
            Assert.AreEqual(180, Seconds(menu.Part("Top/Energy").Text!), 2);
            menu.Pass(180_000);
            Assert.AreEqual("14/119", menu.Part("Top/Energy").Text2);
        }

        /// <summary>By numbers alone, also where the phone slept for hours.</summary>
        [TestCase(0, 10, 100, "03:00")]
        [TestCase(1, 10, 100, "03:00")]
        [TestCase(180_000, 11, 100, "03:00")]
        [TestCase(180_001, 11, 100, "03:00")]
        [TestCase(359_001, 11, 100, "00:01")]
        [TestCase(360_000, 12, 100, "03:00")]
        [TestCase(180_000 * 89, 99, 100, "03:00")]
        [TestCase(180_000 * 90, 100, 100, null)]
        [TestCase(180_000L * 90_000, 100, 100, null)]
        public void PointsByNow(long later, int points, int cap, string? next)
        {
            var player = new PlayerStore(null!);
            var start = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);
            player.Take(new DailyInfo { Energy = new EnergyInfo { Points = 10, Cap = 100, MsForOnePoint = 180_000, NextPointAtMs = start.ToUnixTimeMilliseconds() + 180_000 } });
            var now = player.EnergyAt(start.AddMilliseconds(later));
            Assert.AreEqual((points, cap), (now.Points, now.Cap));
            Assert.AreEqual(next, now.Next is { } n ? Written.Clock(n) : null);
        }

        [Test]
        public void ARefillMayBeMoreThanFits()
        {
            var player = new PlayerStore(null!);
            player.Take(new DailyInfo { Energy = new EnergyInfo { Points = 131, Cap = 119, MsForOnePoint = 180_000 } });
            Assert.AreEqual((131, 119, (TimeSpan?)null), player.EnergyAt(DateTimeOffset.UtcNow));
        }

        /// <summary>An answer that was asked for before a change and comes after it must not put the old number back.</summary>
        [Test]
        public void AnOldAnswerDoesNotWin()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Hold = true;
            _ = menu.Desk.Player.LoadAsync();
            menu.Desk.Player.Take(menu.Player.Got(FakeGoods(("gold", 1))));
            menu.Hold = false;
            Assert.AreEqual(184_251, menu.Desk.Player.Count("gold"));
            Assert.AreEqual(2, menu.Server.Calls.Count(c => c == "GetWallet") - 1, "it asked once more");
        }

        private static void Runs(PaperMenu menu, string id, long from, long to)
        {
            var seen = new System.Collections.Generic.List<long>();
            for (var i = 0; i < 70; i++)
            {
                menu.Pass(PaperMenu.Picture);
                seen.Add(long.Parse(menu.Part(id).Text!.Replace(",", "")));
            }
            Assert.AreEqual(to, seen.Last());
            Assert.That(seen.Distinct().Count(), Is.GreaterThan(10), "it jumped");
            CollectionAssert.AreEqual(from < to ? seen.OrderBy(n => n) : seen.OrderByDescending(n => n), seen);
            Assert.That(seen, Has.All.InRange(Math.Min(from, to), Math.Max(from, to)));
        }

        private static void ToFullSecond(PaperMenu menu) => menu.Pass(1000 - menu.Time % 1000);

        private static int Seconds(string text)
        {
            var parts = text.Split(' ').Last().Split(':');
            return int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
        }

        private static ItemCount[] FakeGoods(params (string, long)[] goods) => Net.Tests.FakePlayer.Goods(goods);
    }
}
