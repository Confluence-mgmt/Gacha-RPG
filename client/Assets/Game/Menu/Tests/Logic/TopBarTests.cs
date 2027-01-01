using System;
using System.Linq;
using Game.Contracts;
using Game.UiKit;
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
            menu.Pass(1000); // the bar runs there (T-251)
            Assert.AreEqual(1, menu.Part("Top/Energy").Value);
        }

        /// <summary>Two lines are painted into the bar: one between the two rows, one under both. They keep their place beside the words, however much lies above the safe area.</summary>
        [Test]
        public void NoLineThroughWords()
        {
            foreach (var width in new[] { 1080f, 1440 })
                foreach (var above in new[] { 0f, 24, 48, 100, 140, 160, 200, 260 })
                {
                    using var menu = new PaperMenu(new Glass(width, 2340, above, 60));
                    menu.Start();
                    var bar = menu.Pieces.Single(p => p.Id == "Top").Box;
                    var words = menu.Pieces.Where(p => p.Id.StartsWith("Top/", StringComparison.Ordinal) && p.Kind == PieceKind.Word && p.Text != "").ToArray();
                    Assert.GreaterOrEqual(words.Length, 7);
                    // Of the 365 that bar_top.png is high: 242 to 247 and 330 to 344.
                    foreach (var (from, to) in new[] { (242f, 247f), (330, 344) })
                        foreach (var word in words)
                        {
                            // The letters, not their room: capitals are .72 of the size, in its middle.
                            float half = menu.Look.Role(word).Size * .36f, top = bar.Y + bar.Height * from / 365, end = bar.Y + bar.Height * to / 365;
                            Assert.IsTrue(word.Box.MiddleY + half < top || word.Box.MiddleY - half > end, $"{above} above, {width} wide: a line at {top:F0} to {end:F0} runs through {word.Id}, {word.Box.MiddleY - half:F0} to {word.Box.MiddleY + half:F0}");
                        }
                    var roof = menu.Pieces.Single(p => p.Id == "Top/Above").Box;
                    Assert.IsTrue(roof.Y <= 0 && roof.Bottom >= bar.Y && roof.Bottom <= bar.Y + 330 && roof.X <= 0 && roof.Right >= width, "nothing is bare above it, and nothing looks out under it");
                }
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

        /// <summary>A picture in which nothing is new writes no words and asks for no memory: 60 times a second it would add up.</summary>
        [Test]
        public void NothingNewCostsNothing()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Pass(3000);
            ToFullSecond(menu);
            menu.Pass(100);
            for (var i = 0; i < 100; i++) menu.Desk.Tick(.01f);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 1000; i++) menu.Desk.Tick(.01f);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(1000), "bytes for 1,000 pictures");

            // And what is new still shows.
            var text = menu.Part("Top/Energy").Text;
            menu.Pass(1000);
            Assert.AreNotEqual(text, menu.Part("Top/Energy").Text);
        }

        /// <summary>The place of a counter does not grow, so a long number is written in short, never more than there is.</summary>
        [TestCase(99_999, "99,999", "99,999")]
        [TestCase(100_000, "100K", "100,000")]
        [TestCase(999_999, "999K", "999,999")]
        [TestCase(1_290_000, "1.2M", "1,290,000")]
        [TestCase(1_000_000, "1M", "1,000,000")]
        [TestCase(12_990_000, "12M", "12,990,000")]
        [TestCase(999_999_999, "999M", "999M")]
        [TestCase(99_999_999, "99M", "99,999,999")]
        [TestCase(1_250_000_000, "1.2B", "1.2B")]
        public void LongNumbersFit(long count, string crystals, string gold)
        {
            using var menu = new PaperMenu();
            (menu.Player.Wallet["crystals"], menu.Player.Wallet["gold"]) = (count, count);
            menu.Start();
            Assert.AreEqual((crystals, gold), (menu.Part("Top/Crystals").Text, menu.Part("Top/Gold").Text));
            foreach (var (chip, end) in new[] { ("Top/Crystals", 38), ("Top/Gold", 54) })
            {
                // Barlow Semi Condensed at 40: a digit is 20.4 wide, a comma or a point 9.9, K, M and B 25.2. The coin ends at 54 of its 60. Five digits may touch the corner of the crystal.
                var number = menu.Pieces.Single(p => p.Id == chip + "/Number");
                var wide = number.Text!.Sum(c => char.IsDigit(c) ? 20.4f : char.IsLetter(c) ? 25.2f : 9.9f);
                Assert.That(number.Box.Right - wide, Is.GreaterThan(menu.Pieces.Single(p => p.Id == chip + "/Icon").Box.X + end), chip + " lies over its picture");
            }
        }

        /// <summary>The number is still running when the next one comes, too long to run: it does not end at the old one.</summary>
        [Test]
        public void AShortNumberStopsTheRun()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Desk.Player.Take(menu.Player.Got(FakeGoods(("crystals", 5000))));
            menu.Pass(100);
            menu.Desk.Player.Take(menu.Player.Got(FakeGoods(("crystals", 500_000))));
            menu.Pass(3000);
            Assert.AreEqual("506K", menu.Part("Top/Crystals").Text);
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

        /// <summary>What is gone on the server is gone here, and who asks while an answer is on its way gets a newer one.</summary>
        [Test]
        public void AskingAgainForgetsWhatIsGone()
        {
            using var menu = new PaperMenu();
            menu.Start();
            Assert.AreEqual(34, menu.Desk.Player.Count("xp_big"));
            menu.Hold = true;
            _ = menu.Desk.Player.LoadAsync();
            menu.Player.Wallet.Remove("xp_big");
            _ = menu.Desk.Player.LoadAsync();
            menu.Hold = false;
            Assert.AreEqual(0, menu.Desk.Player.Count("xp_big"));
            CollectionAssert.DoesNotContain(menu.Desk.Player.Goods.Select(g => g.Key), "xp_big");
            Assert.AreEqual(3, menu.Server.Calls.Count(c => c == "GetWallet"), "at the start, and then two in turn");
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

        /// <summary>
        /// Nor for a moment, until the newer one is there: the page of the first session saw its old step once more after the first fight, sent it again, and a new
        /// player read "Something is different by now, perhaps on another phone".
        /// </summary>
        [Test]
        public void NobodySeesTheOldAnswer()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Hold = true;
            _ = menu.Desk.Player.LoadAsync();
            menu.Desk.Player.Take(new ProgressReply { Progress = new ProgressInfo { Session = new FirstSessionInfo { Step = SessionStep.Starter } }, Received = menu.Player.Got() });
            var seen = new System.Collections.Generic.List<SessionStep>();
            menu.Desk.Player.Changed += () => seen.Add(menu.Desk.Player.Progress.Session.Step);
            for (var i = 0; i < 7; i++) menu.LetOneCome(); // all that was asked for before the step
            CollectionAssert.IsEmpty(seen);
            Assert.AreEqual(SessionStep.Starter, menu.Desk.Player.Progress.Session.Step);
            menu.Hold = false;
            Assert.AreEqual(1, seen.Count, "the newer one is there");
        }

        /// <summary>The bars run like the numbers beside them (T-251): within .4 to .9 s, without a step back, and with a new rank over the end and on from 0. The words are right at once.</summary>
        [Test]
        public void TheBarsRun()
        {
            using var menu = new PaperMenu();
            menu.Start();
            void Energy(int points) => menu.Desk.Player.Take(new DailyInfo { Energy = new EnergyInfo { Points = points, Cap = 100, MsForOnePoint = 180_000, NextPointAtMs = menu.Server.TimeMs + 3_600_000 } });
            Energy(20);
            menu.Pass(1000);
            Assert.AreEqual(.2f, menu.Part("Top/Energy").Value, .001f);
            Energy(80);
            Assert.AreEqual("80/100", menu.Part("Top/Energy").Text2);
            var seen = Values(menu, "Top/Energy");
            CollectionAssert.AreEqual(seen.OrderBy(v => v), seen);
            Assert.That(seen.Distinct().Count(), Is.GreaterThan(10), "it jumped");
            Assert.That(seen.First(), Is.LessThan(.5f));
            Assert.AreEqual(.8f, seen.Last(), .0001f);
            // The next change in the middle of it goes on from where the bar is.
            Energy(100);
            menu.Pass(100);
            var at = menu.Part("Top/Energy").Value;
            Energy(10);
            menu.Pass(PaperMenu.Picture);
            Assert.AreEqual(at, menu.Part("Top/Energy").Value, .2f);
            seen = Values(menu, "Top/Energy");
            CollectionAssert.AreEqual(seen.OrderByDescending(v => v), seen);
            Assert.AreEqual(.1f, seen.Last(), .0001f);

            void Rank(int rank, int xp) => menu.Desk.Player.Take(new RankEarned { After = new RankProgress { Rank = rank, Xp = xp, Need = 100 } });
            Rank(5, 70);
            menu.Pass(1500);
            Rank(6, 30);
            seen = Values(menu, "Top/Rank");
            var turn = seen.ToList().FindIndex(v => v < .5f);
            Assert.That(seen[turn - 1], Is.GreaterThan(.85f), "over the end");
            Assert.That(seen[turn], Is.LessThan(.3f), "and on from 0");
            CollectionAssert.AreEqual(seen.Skip(turn).OrderBy(v => v), seen.Skip(turn));
            Assert.AreEqual(.3f, seen.Last(), .0001f);
        }

        /// <summary>Who wants less movement has them where they belong at once.</summary>
        [Test]
        public void TheBarsStandStill()
        {
            using var menu = new PaperMenu();
            menu.Start();
            MenuDesk.Still = () => true;
            try
            {
                menu.Desk.Player.Take(new RankEarned { After = new RankProgress { Rank = 50, Xp = 25, Need = 100 } });
                Assert.AreEqual(.25f, menu.Part("Top/Rank").Value, .0001f);
            }
            finally { MenuDesk.Still = null; }
        }

        private static float[] Values(PaperMenu menu, string id) => Enumerable.Range(0, 60).Select(_ =>
        {
            menu.Pass(PaperMenu.Picture);
            return menu.Part(id).Value;
        }).ToArray();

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
