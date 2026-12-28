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
    }
}
