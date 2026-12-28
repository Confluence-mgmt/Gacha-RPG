using System;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.SummonScreens.Tests
{
    /// <summary>T-144: the page of chances of a banner with one hero (ruling R83).</summary>
    public sealed class RatesPageTests
    {
        private string _folder = "";

        [SetUp]
        public void NewPhone() => _folder = Path.Combine(Path.GetTempPath(), "pulls-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void ThrowAway()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void SaysWhenItComes()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            summon.OneHero();
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_lim");
            // The poster: whom, how likely, after how many at the latest. Nothing else, and nobody else.
            Assert.AreEqual("Your next summon: Kaeda Voss 1.03 %", menu.Part("Stage/Line/0").Text);
            Assert.AreEqual("Kaeda Voss for sure by summon 90 since the last one", menu.Part("Stage/Line/1").Text);
            Assert.That(menu.Part("Stage/Line/2").Text, Is.Null.Or.Empty);

            Assert.IsTrue(menu.Tap("Details"));
            menu.Pass(300);
            var words = SummonScreenTests.Lines(menu).Select(l => l.Words).ToArray();
            CollectionAssert.Contains(words, "In the standard summon too from 13 September 2099");
            CollectionAssert.Contains(words, "Kaeda Voss is not stronger than other 5-star heroes");
            CollectionAssert.Contains(words, "Kaeda Voss for sure by summon 90 since the last one");
            CollectionAssert.Contains(words, "Number 11 of 11, if none before it was Kaeda Voss");
            Assert.IsEmpty(words.Where(w => w.StartsWith("Of all", StringComparison.Ordinal) || w.Contains("Ascended") || w == "5 stars"));

            // Each number stands beside the line it belongs to.
            var lines = SummonScreenTests.Lines(menu);
            var sent = summon.Banners[0].Info.Next.Tiers.Concat(summon.Banners[0].Info.Next.LastOfMulti).Concat(summon.Banners[0].Rows.SelectMany(r => r.Each.Concat(r.LastOfMulti)));
            CollectionAssert.AreEqual(sent.Select(t => (t.OfBanner ? "The hero of this banner" : t.Tier == SummonTier.Star5 ? "Other 5-star heroes" : "4 stars", t.Percent + " %")),
                lines.Where(l => l.Number != "" && !l.Words.StartsWith(" ", StringComparison.Ordinal)));
            menu.Tap("Close");
            menu.Pass(300);

            // Back on a banner after his day: he is there already. And a server that says nothing about it is not made to.
            foreach (var (day, says) in new[] { (1L, true), (0L, false) })
            {
                summon.Banners[0].Info.StandardFromMs = day;
                menu.Desk.Load(menu.Desk.Page!);
                menu.Pass(300);
                menu.Tap("Details");
                menu.Pass(300);
                words = SummonScreenTests.Lines(menu).Select(l => l.Words).ToArray();
                Assert.AreEqual(says, words.Contains("In the standard summon too"));
                Assert.IsEmpty(words.Where(w => w.StartsWith("In the standard summon too from", StringComparison.Ordinal)));
                menu.Tap("Close");
                menu.Pass(300);
            }

            // The one that is sure now, and the one that is sure inside of the many.
            summon.Banners[0].Info.Next.Sure = true;
            summon.Banners[0].Info.Next.LastOfMulti = Array.Empty<TierChance>();
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(300);
            Assert.AreEqual("Your next summon is Kaeda Voss for sure", menu.Part("Stage/Line/0").Text);
            menu.Tap("Details");
            menu.Pass(300);
            CollectionAssert.Contains(SummonScreenTests.Lines(menu).Select(l => l.Words), "One of the 11 is Kaeda Voss for sure");
        }
    }
}
