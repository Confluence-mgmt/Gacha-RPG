using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Purchases;
using Game.ShopScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.MoneyPages.Tests
{
    /// <summary>Every page and window with its longest words, on each glass: all of it is there to read, and nothing lies over another. Writes their pieces for the preview, too.</summary>
    public sealed class MoneyPictureTests
    {
        [Test]
        public void EveryWordFits()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                foreach (var (as_, on) in Shown(glass))
                {
                    using (on)
                    {
                        Holds(on.Menu, name + " " + as_);
                        on.Menu.WritePieces("Money-" + as_, name);
                        // And its end.
                        if (on.Menu.Desk.PopUp != null) continue;
                        on.Menu.Scroll(100_000);
                        on.Menu.Pass(100);
                        if (on.Menu.ListAt < 50) continue;
                        on.Menu.WritePieces("Money-" + as_ + "-end", name);
                    }
                }
            }
        }

        private static void Holds(PaperMenu menu, string where)
        {
            Touch.Apart(menu, where);
            CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && !Letters.Fit(p, menu.Look)).Select(p => p.Id + " \"" + p.Text + "\""), where);
            foreach (var p in menu.Pieces.Where(p => p.Kind == PieceKind.Word)) Assert.IsTrue(p.Text.All(c => c == '\n' || Letters.Has(c, menu.Look.Role(p.Role))), where + ": nobody can see a sign of " + p.Text);
            var parts = menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "").ToArray();
            foreach (var a in parts)
                foreach (var b in parts)
                    if (string.CompareOrdinal(a.Id, b.Id) < 0 && a.Window != null && b.Window != null && a.Box.X < b.Box.Right && b.Box.X < a.Box.Right && a.Box.Y < b.Box.Bottom - 1 && b.Box.Y < a.Box.Bottom - 1)
                        Assert.Fail(where + ": " + a.Id + " and " + b.Id);
            if (menu.Desk.PopUp == null) return;
            var box = menu.Place("Box");
            foreach (var id in menu.Ids.Where(i => i.StartsWith("Words", StringComparison.Ordinal) || i == "Close" || i == "Yes" || i == "None" || i == "Set" || i == MoneyPlaces.Limit))
                Assert.IsTrue(menu.Place(id).Y >= box.Y && menu.Place(id).Bottom <= box.Bottom, where + ": " + id + " leaves its box");
            Assert.GreaterOrEqual(box.Y, 0, where);
        }

        private static IEnumerable<(string, MoneyMenu)> Shown(Glass glass)
        {
            yield return ("limit", new MoneyMenu(MoneyPlaces.Limit, null, glass));
            yield return ("limit-none", new MoneyMenu(MoneyPlaces.Limit, m => (m.Limit, m.Used, m.Waiting) = (null, 0, 0), glass));
            yield return ("limit-long", new MoneyMenu(MoneyPlaces.Limit, m =>
            {
                (m.Limit, m.Used, m.Waiting, m.Raise) = (8_888_800, 9_888_888, 1_888_888, (9_999_900, 1_798_822_800_000));
                m.Phone.Front.Prices["crystals_5"] = "Rp 1.888.888.888,00";
            }, glass));
            var type = new MoneyMenu(MoneyPlaces.Limit, m => m.Raise = (9_999_900, 1_798_822_800_000), glass);
            type.Tap("Change");
            type.Tap("Amount");
            type.Money.Keys.Type("88888");
            type.Menu.Pass(100);
            yield return ("choose", type);
            var ask = new MoneyMenu(MoneyPlaces.Limit, m => (m.Raise, m.Used) = ((null, 1_798_822_800_000), 888_888), glass);
            ask.Tap("Change");
            ask.Tap("Amount");
            ask.Money.Keys.Type("10");
            ask.Menu.Pass(100);
            ask.Tap("Set");
            yield return ("lower", ask);
            var stop = new MoneyMenu(null, m => (m.Used, m.Limit, m.Shop.Gate) = (4_800, 5_000, PrivacyErrorCodes.OverLimit), glass);
            _ = LimitStop.BuyAsync(stop.Menu.Desk, stop.Money.Phone.Flow, "crystals_13");
            stop.Menu.Pass(1000);
            yield return ("stop", stop);

            yield return ("purchases-empty", new MoneyMenu(MoneyPlaces.Purchases, null, glass));
            yield return ("purchases", new MoneyMenu(MoneyPlaces.Purchases, Many, glass));
            var found = new MoneyMenu(MoneyPlaces.Purchases, Many, glass);
            foreach (var (product, no) in new[] { ("crystals_5", null), ("crystals_13", PurchasesErrorCodes.NotGood), ("crystals_27", PurchasesErrorCodes.NotGood), ("crystals_56", PurchasesErrorCodes.NotGood), ("crystals_145", PurchasesErrorCodes.NotGood), ("crystals_300", PurchasesErrorCodes.StoreAway) })
                found.Money.Shop.NewPaper(product, null, Purchases.Tests.Money.Taken).Refused = no;
            found.Tap("Again");
            yield return ("found", found);
            for (var i = 0; i < Each.Length; i++)
            {
                var one = new MoneyMenu(MoneyPlaces.Purchases, m => Each[i](m), glass);
                one.Tap("Purchase/0");
                yield return ("one-" + i, one);
            }
        }

        private static readonly Action<MoneyCalls>[] Each =
        {
            m => m.Has(MyPurchaseState.Begun),
            m => m.Has(MyPurchaseState.Waiting),
            m => m.Has(MyPurchaseState.Held),
            m => m.Has(MyPurchaseState.MoneyBack),
            m => m.Has(MyPurchaseState.Given, p => (p.Crystals, p.Pieces, p.WasDouble, p.IsTest, p.Refund, p.RefundedCrystals) = (300_300, 1000, true, true, MyRefund.Part, 150_150), "crystals_300"),
            m => m.Has(MyPurchaseState.Given, p => (p.Crystals, p.WasDouble, p.Refund, p.RefundedCrystals) = (26, true, MyRefund.Part, 13)),
            m => m.Has(MyPurchaseState.Given, p => (p.Crystals, p.Refund, p.RefundedCrystals) = (26, MyRefund.All, 26)),
        };

        private static void Many(MoneyCalls m)
        {
            m.PageSize = 10;
            m.Has(MyPurchaseState.Waiting);
            m.Has(MyPurchaseState.Given, p => (p.Crystals, p.Pieces) = (300_300, 1000), "crystals_300");
            m.Has(MyPurchaseState.Begun);
            m.Has(MyPurchaseState.Given, p => (p.Refund, p.RefundedCrystals) = (MyRefund.All, 13));
            m.Has(MyPurchaseState.Held);
            m.Has(MyPurchaseState.MoneyBack);
            m.Has(MyPurchaseState.NotPaid);
            for (var i = 0; i < 6; i++) m.Has(MyPurchaseState.Given, null, "crystals_56");
        }
    }
}
