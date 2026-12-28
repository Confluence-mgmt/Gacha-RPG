using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Purchases;
using MenuWords = Game.Menu.Written;

namespace Game.MoneyShop
{
    /// <summary>What is in a pack, how many summons that is and what one costs, for the row and for the window.</summary>
    public static class PackWords
    {
        private const string Crystals = "crystals";

        /// <summary>What comes when it is booked, with the doubling.</summary>
        public static long Now(MoneyOffer offer, bool isDouble) => offer.Gives.Where(g => g.Id == Crystals).Sum(g => (long)g.Count) * (isDouble ? 2 : 1);

        /// <summary>With all days of a card.</summary>
        public static long All(MoneyOffer offer, bool isDouble) => Now(offer, isDouble) + (offer.Daily is { } daily ? (long)daily.Crystals * daily.Days : 0);

        /// <summary>One summon alone, on the dearest banner that there is. Eleven at once cost less, so nobody gets fewer than this says.</summary>
        public static long OnePull(MenuDesk desk) => Dearest(desk.Config.Tables.BannerTable.All.Select(b => (b.CrystalsSingle, b.Closed != null)));

        public static long Dearest(IEnumerable<(int Price, bool IsClosed)> banners) => banners.Where(b => !b.IsClosed).Select(b => (long)b.Price).DefaultIfEmpty(0).Max();

        /// <summary>The whole price for the summons that can really be made with it: what is left over is paid for too. Null: not one.</summary>
        private static string? Each(StorePrice price, long one, long crystals) => one <= 0 || crystals < one ? null : StoreMoney.Times(price, 1, crystals / one);

        /// <summary>The same in two short lines, for a row: how many, and what one costs. Null: nobody can say it.</summary>
        public static (string? Count, string? Each) Lines(MenuDesk desk, MoneyOffer offer, bool isDouble, StorePrice? price, float wide)
        {
            var one = OnePull(desk);
            var all = All(offer, isDouble);
            if (one <= 0 || all <= 0) return (null, null);
            if (desk.Player.CrystalsOwed > 0)
            {
                var left = all - desk.Player.CrystalsOwed;
                return left <= 0 ? (desk.Words.Text(TextIds.RowDebt), null) : (desk.Words.Text(TextIds.RowDebtLeft, ("left", MenuWords.Number(left))), desk.Words.Text(TextIds.RowPulls, ("count", MenuWords.Number(left / one))));
            }
            var count = all % one == 0 ? desk.Words.Text(TextIds.RowPulls, ("count", MenuWords.Number(all / one))) : desk.Words.Text(TextIds.RowPullsLeft, ("count", MenuWords.Number(all / one)), ("left", all % one));
            if (price == null || Each(price, one, all) is not { } each) return (count, null);
            if (isDouble && Each(price, one, All(offer, false)) is { } later)
            {
                var both = desk.Words.Text(TextIds.RowEachLater, ("price", each), ("later", later));
                if (later != each && PlayerNames.Wide(both) * desk.Look.Role("small").Size <= wide) return (count, both); // else the window says it
            }
            return (count, desk.Words.Text(TextIds.RowEach, ("price", each)));
        }

        /// <summary>What it always gives. What comes the first time stands beside it.</summary>
        public static string Title(MenuDesk desk, MoneyOffer offer) =>
            offer.Kind == OfferKind.CrystalPack ? desk.Words.Text(TextIds.Crystals, ("count", MenuWords.Number(Now(offer, false)))) : Said.Pack(desk, offer.Id);

        /// <summary>What a pack gives at once, a line for each thing, by number and name.</summary>
        public static IEnumerable<string> Inside(MenuDesk desk, MoneyOffer offer) => offer.Gives.Select(g =>
            g.Id == Crystals ? desk.Words.Text(TextIds.Crystals, ("count", MenuWords.Number(g.Count))) : MenuWords.Number(g.Count) + " " + Named(desk, g.Id ?? "", g.Count));

        private static string Named(MenuDesk desk, string item, int count) => count > 1 && desk.Words.HasText("money_shop.many." + item) ? desk.Words.Text("money_shop.many." + item) : Things.Name(desk.Words, item);

        /// <summary>The lines of a row of the shop that say what is in it. Empty: its name says it.</summary>
        public static string[] About(MenuDesk desk, MoneyOffer offer)
        {
            var words = desk.Words;
            if (offer.Daily is { } daily)
                return new[] { words.Text(TextIds.CardNow, ("now", MenuWords.Number(Now(offer, false)))), words.Text(TextIds.CardEach, ("each", daily.Crystals), ("days", daily.Days)), DaysBefore(offer) is > 0 and var days ? words.Text(TextIds.CardAfter, ("days", days)) : null }
                    .Where(line => line != null).Select(line => line!).ToArray();
            return offer.ChoiceOf.Count > 0 ? Inside(desk, offer).Append(words.Text(TextIds.StarterUnit)).ToArray() : Array.Empty<string>();
        }

        /// <summary>A second card runs after the first one.</summary>
        private static int DaysBefore(MoneyOffer offer) => offer.Daily != null && MoneyBook.Now.Packs is { } packs ? packs.Card.DaysToCome : 0;

        /// <summary>The same as a sentence, for the window. Null: it begins today.</summary>
        public static string? StartsAfter(MenuDesk desk, MoneyOffer offer) => DaysBefore(offer) is > 0 and var days ? desk.Words.Text(TextIds.CardDays, ("days", days)) : null;

        /// <summary>All that the player should know before he pays, by numbers.</summary>
        internal static Rows Table(MenuDesk desk, MoneyOffer offer, bool isDouble, StorePrice? price, SpendingInfo? spending, long cents)
        {
            var words = desk.Words;
            var rows = new Rows();
            string Number(long count) => MenuWords.Number(count);
            if (offer.Daily is { } daily)
            {
                rows.Add(words.Text(TextIds.RNow), Number(Now(offer, false)));
                rows.Add(words.Text(TextIds.RDay, ("days", daily.Days)), Number(daily.Crystals));
                rows.Add(words.Text(TextIds.RAll), Number(All(offer, false)));
            }
            else
            {
                rows.Add(words.Text(TextIds.RCrystals), Number(Now(offer, false)));
                if (isDouble) rows.Add(words.Text(TextIds.RFirst), "+" + Number(Now(offer, false)));
                foreach (var g in offer.Gives.Where(g => g.Id != Crystals)) rows.Add(Named(desk, g.Id ?? "", g.Count), Number(g.Count));
            }
            var all = All(offer, isDouble);
            var pays = Math.Min(all, Math.Max(0, desk.Player.CrystalsOwed));
            if (pays > 0)
            {
                rows.Cut();
                rows.Add(words.Text(TextIds.RDebt), "-" + Number(pays), true);
                rows.Add(words.Text(TextIds.RKeep), Number(all - pays), all == pays);
            }
            var one = OnePull(desk);
            if (one > 0)
            {
                var kept = all - pays;
                rows.Cut();
                rows.Add(words.Text(TextIds.RPulls, ("one", one)), Number(kept / one), kept < one);
                if (kept >= one && kept % one > 0) rows.Add(words.Text(TextIds.ROver), Number(kept % one));
                if (price != null)
                {
                    var each = Each(price, one, kept);
                    rows.Add(words.Text(TextIds.REach), each);
                    if (isDouble && Each(price, one, All(offer, false)) is { } later && later != each) rows.Add(words.Text(TextIds.RLater), later);
                }
            }
            if (spending?.LeftCents is { } left)
            {
                rows.Cut();
                rows.Add(words.Text(TextIds.RLeft), Said.Dollars(left));
                if (cents <= left) rows.Add(words.Text(TextIds.RAfter), Said.Dollars(left - cents));
                else rows.Add(words.Text(TextIds.RCounts) + ". " + words.Text(TextIds.Above), Said.Dollars(cents), true);
            }
            return rows;
        }

        public static string Paragraphs(params string?[] parts) => string.Join(Said.Gap, parts.Where(p => !string.IsNullOrEmpty(p)));

        /// <summary>The largest letters in which a price fits on its button. A price is never cut.</summary>
        public static string PriceRole(MenuDesk desk, string price, float width) => PlayerNames.Role(desk.Look, price, width, "section", "button", "label", "small");
    }
}
