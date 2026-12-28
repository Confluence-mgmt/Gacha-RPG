using System;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.SummonScreens.Tests
{
    /// <summary>T-184: what the page of chances says about promises from before.</summary>
    public sealed class ChancesTests
    {
        private string _folder = "";

        [SetUp]
        public void NewPhone() => _folder = Path.Combine(Path.GetTempPath(), "pulls-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void ThrowAway()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>
        /// Somebody has a promise from the time when half of the best ones were somebody else. On a banner with one hero there is nobody else,
        /// so the same chances hold before and after him. On any other banner the sentence stays.
        /// </summary>
        [Test]
        public void NoOldPromise()
        {
            foreach (var hero in new[] { true, false })
            {
                var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, hero.ToString()));
                using var _1 = menu;
                if (hero) summon.OneHero();
                summon.Banners[0].Info.Counters = new PullCounters { SinceBest = 12, Pulls = 31, FeaturedSure = true };
                menu.Start();
                SummonScreenTests.ToBanner(menu, "ba_lim");
                menu.Tap("Details");
                menu.Pass(300);
                var words = SummonScreenTests.Lines(menu).Select(l => l.Words).ToArray();
                CollectionAssert.Contains(words, "Everybody, from summon 1 on");
                Assert.AreEqual(!hero, words.Contains("These hold again after your promised Kaeda Voss:"));
                // The line with nothing before the sentence goes with it: never two of them one after the other.
                Assert.IsEmpty(words.Zip(words.Skip(1), (one, next) => one + next).Where(both => both == ""));
            }
        }

        /// <summary>The server sends the lines in its own order. What counts is the mark, and without one the stars.</summary>
        [Test]
        public void TheBestIsNotJustTheFirstLine()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            menu.Start();
            foreach (var says in new[] { "Your next summon: Ascended 1.63 %", "Your next summon: Kaeda Voss 1.03 %" })
            {
                if (says.Contains("Kaeda")) summon.OneHero();
                foreach (var _ in new[] { "as sent", "the other way round" })
                {
                    SummonScreenTests.ToBanner(menu, "ba_lim");
                    menu.Desk.Load(menu.Desk.Page!);
                    menu.Pass(300);
                    Assert.AreEqual(says, menu.Part("Stage/Line/0").Text);
                    Array.Reverse(summon.Banners[0].Info.Next.Tiers);
                }
            }
        }

        /// <summary>"Other 5-star heroes" is said beside the hero of the banner, and nowhere else: on the banner of equipment they are items.</summary>
        [Test]
        public void OthersOnlyBesideAHero()
        {
            var (menu, _) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_gear");
            menu.Tap("Details");
            menu.Pass(300);
            var words = SummonScreenTests.Lines(menu).Select(l => l.Words).ToArray();
            CollectionAssert.Contains(words, "5 stars");
            CollectionAssert.DoesNotContain(words, "Other 5-star heroes");
        }

        /// <summary>In the last moment before the day he is on his way, and in its first one he is there, as the server has it.</summary>
        [TestCase(-1, "Kaeda Voss joins \"Always here\" on 13 September 2099")]
        [TestCase(0, "Kaeda Voss is in \"Always here\" too")]
        public void TheFirstMomentOfTheDay(int after, string says)
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            summon.OneHero();
            summon.Banners[0].Info.EndsAtMs = 0;
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_lim");
            menu.Server.TimeMs += summon.Banners[0].Info.StandardFromMs + after - menu.Desk.Now.ToUnixTimeMilliseconds();
            menu.Tap("Details");
            menu.Pass(300);
            CollectionAssert.Contains(SummonScreenTests.Lines(menu).Select(l => l.Words), says);
        }

        /// <summary>The day is the one of the server, all over the world, and not one later where the sun rises first.</summary>
        [Test]
        public void TheDayIsTheSameEverywhere()
        {
            var before = Environment.GetEnvironmentVariable("TZ");
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            summon.OneHero();
            summon.Banners[0].Info.StandardFromMs = new DateTimeOffset(2100, 1, 31, 23, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
            try
            {
                // Only .NET on Linux and macOS looks at this. Elsewhere the test asks for the sentence alone.
                Environment.SetEnvironmentVariable("TZ", "Asia/Tokyo");
                TimeZoneInfo.ClearCachedData();
                menu.Start();
                SummonScreenTests.ToBanner(menu, "ba_lim");
                menu.Tap("Details");
                menu.Pass(300);
                CollectionAssert.Contains(SummonScreenTests.Lines(menu).Select(l => l.Words), "Kaeda Voss joins \"Always here\" on 31 January 2100");
            }
            finally
            {
                Environment.SetEnvironmentVariable("TZ", before);
                TimeZoneInfo.ClearCachedData();
            }
        }
    }
}
