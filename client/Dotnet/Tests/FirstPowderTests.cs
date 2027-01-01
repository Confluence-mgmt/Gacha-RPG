using System;
using System.Linq;
using Game.Contracts;
using Game.Equip;
using Game.Home;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.News;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;
using Opening = Game.News.Opening;
using Unlock = Game.Contracts.Unlock;

namespace Game.Client.Tests
{
    /// <summary>T-267, the first point: "Now open for you: Enhance equipment" led to "Not enough". With nothing in the bag but what the first win of that stage gives, he enhances whatever piece he takes.</summary>
    [NonParallelizable]
    public sealed class FirstPowderTests
    {
        [TestCase("eq_worn_clapper_spear")]
        [TestCase("eq_polished_storm_glass")]
        [TestCase("eq_yoke_hammer")]
        public void TheWayFromTheMessageEndsWithAnEnhancedPiece(string item)
        {
            var stage = PaperMenu.Config.Story!.Unlocks.Single(u => u.Feature == Config.UnlockFeature.EquipmentUpgrade).Stage!;
            var first = PaperMenu.Config.Tables.StageTable.FindById(stage).Story!.First;
            foreach (var (name, glass) in NewPlayerPicturesTests.Glasses)
            {
                using var menu = new PaperMenu(glass, HomePlaces.All().Concat(UnitPlaces.All()).Concat(EquipPlaces.All()).ToArray());
                menu.Player.WithUnits().WithGear();
                menu.Player.Items.Clear();
                menu.Player.Items.Add(new ItemInfo { Id = 900, Item = item, Level = 1 });
                foreach (var mine in menu.Player.Wallet.Keys.ToArray()) menu.Player.Wallet.Remove(mine);
                foreach (var gift in first) menu.Player.Wallet[gift.Id!] = gift.Count;
                menu.Start();
                menu.Tap("Close");
                menu.Pass(1000);
                menu.Desk.Open(new OpenedPopUp(Opening.All.Where(o => o.What == Unlock.EquipmentUpgrade).ToArray()));
                menu.Pass(1000);
                var writes = item.Contains("worn");
                if (writes) menu.WritePieces("T267-opened", name);
                Assert.IsTrue(menu.Tap("Open/EquipmentUpgrade"));
                menu.Pass(1000);
                Assert.IsTrue(menu.Tap(menu.Ids.First(i => i.StartsWith("Card/", StringComparison.Ordinal))), string.Join(" ", menu.Ids));
                menu.Pass(1500);
                if (writes) menu.WritePieces("T267-enhance", name);
                Assert.AreNotEqual("Not enough", menu.Part("Main").Text);
                menu.Tap("Main");
                menu.Pass(1000);
                Assert.AreEqual(2, menu.Player.Items.Single().Level, item + " on " + name);
            }
        }
    }
}
