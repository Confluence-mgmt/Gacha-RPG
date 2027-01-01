using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Menu.Tests;
using Game.SummonScreens;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-267: words that stopped a reader in the first 15 minutes do not come back, and "Worn" says one thing only.</summary>
    public sealed class PlainWordsTests
    {
        private static readonly string All = string.Join("\n", Directory.GetFiles(Path.Combine(PaperMenu.Repo, "strings"), "*.json", SearchOption.AllDirectories).Select(File.ReadAllText));

        [TestCase("since the last one")]
        [TestCase("Painted. In a fight")]
        [TestCase("items help first")]
        [TestCase("when you have won {stage}")]
        [TestCase("Breaks the limit of")]
        public void NobodyReadsItAgain(string words) => StringAssert.DoesNotContain(words, All);

        [Test]
        public void WornIsASignAndNoName()
        {
            var names = File.ReadAllText(Path.Combine(PaperMenu.Repo, "strings/names.en.json"));
            StringAssert.DoesNotContain("\"Worn ", names);
            foreach (var item in PaperMenu.Config.Tables.EquipmentTable.All.Where(i => i.Id.StartsWith("eq_worn_", StringComparison.Ordinal)))
                StringAssert.StartsWith("Old ", PaperMenu.Words.Name("item." + item.Id));
        }

        /// <summary>While every summon is sure, nobody counts to one: "5 stars for sure by summon 1", "Sure at 1, 0/1".</summary>
        [Test]
        public void NobodyCountsToOne()
        {
            using var menu = new PaperMenu();
            menu.Start();
            var info = new BannerInfo { SureAt = 1, Next = new NextPull { Sure = true, Tiers = new[] { new TierChance { Tier = SummonTier.Star5, Percent = "100" } } } };
            CollectionAssert.AreEqual(new[] { "Every summon brings 5 stars" }, Say.Promises(menu.Desk, info).ToArray());
            foreach (var line in Say.Promises(menu.Desk, info)) Assert.IsFalse(Regex.IsMatch(line, @"\b1\b"), line);
        }
    }
}
