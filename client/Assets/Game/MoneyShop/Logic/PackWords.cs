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
    internal static class PackWords
    {
        private const string Crystals = "crystals";

        /// <summary>What comes when it is booked, with the doubling.</summary>
        public static long Now(MoneyOffer offer, bool isDouble) => offer.Gives.Where(g => g.Id == Crystals).Sum(g => (long)g.Count) * (isDouble ? 2 : 1);

        /// <summary>With all days of a card.</summary>
        public static long All(MoneyOffer offer, bool isDouble) => Now(offer, isDouble) + (offer.Daily is { } daily ? (long)daily.Crystals * daily.Days : 0);

        /// <summary>One summon alone, on the dearest banner that there is. Eleven at once cost less, so nobody gets fewer than this says.</summary>
        public static long OnePull(MenuDesk desk) => desk.Config.Tables.BannerTable.All.Where(b => b.Closed == null).Select(b => (long)b.CrystalsSingle).DefaultIfEmpty(0).Max();

        /// <summary>How many summons, and what one costs in the money of the player. Null: there is no banner.</summary>
        public static string? Pulls(MenuDesk desk, MoneyOffer offer, bool isDouble, StorePrice? price)
        {
            var one = OnePull(desk);
            var all = All(offer, isDouble);
            if (one <= 0 || all <= 0) return null;
            var (count, left) = (MenuWords.Number(all / one), all % one);
            var each = price == null ? null : StoreMoney.Times(price, one, all);
            return each == null
                ? left == 0 ? desk.Words.Text(TextIds.PullsOnly, ("count", count)) : desk.Words.Text(TextIds.PullsOnlyLeft, ("count", count), ("left", left))
                : left == 0 ? desk.Words.Text(TextIds.Pulls, ("count", count), ("price", Said.Whole(each))) : desk.Words.Text(TextIds.PullsLeft, ("count", count), ("left", left), ("price", Said.Whole(each)));
        }

        public static string Title(MenuDesk desk, MoneyOffer offer, bool isDouble) =>
            offer.Kind == OfferKind.CrystalPack ? desk.Words.Text(TextIds.Crystals, ("count", MenuWords.Number(Now(offer, isDouble)))) : Said.Pack(desk, offer.Id);

        /// <summary>All of it in whole sentences, for the window.</summary>
        public static string What(MenuDesk desk, MoneyOffer offer, bool isDouble)
        {
            var words = desk.Words;
            var now = MenuWords.Number(Now(offer, isDouble));
            if (offer.Daily is { } daily) return words.Text(TextIds.WhatCard, ("now", now), ("each", daily.Crystals), ("days", daily.Days), ("count", MenuWords.Number(All(offer, isDouble))));
            if (offer.ChoiceOf.Count > 0)
                return words.Text(TextIds.WhatStarter, ("things", string.Join(", ", offer.Gives.Select(g => g.Id == Crystals ? words.Text(TextIds.Crystals, ("count", MenuWords.Number(g.Count))) : MenuWords.Number(g.Count) + " " + Things.Name(words, g.Id ?? "")))));
            return isDouble ? words.Text(TextIds.WhatFirst, ("count", now), ("once", MenuWords.Number(Now(offer, false)))) : words.Text(TextIds.What, ("count", now));
        }

        /// <summary>With a debt: how much of what comes now goes to it. Null: nothing is owed.</summary>
        public static string? Debt(MenuDesk desk, long comes)
        {
            var owed = desk.Player.CrystalsOwed;
            if (owed <= 0 || comes <= 0) return null;
            var pays = Math.Min(owed, comes);
            return desk.Words.Text(TextIds.PaysDebt, ("owed", MenuWords.Number(owed)), ("count", MenuWords.Number(comes)), ("pays", MenuWords.Number(pays)), ("rest", MenuWords.Number(comes - pays)));
        }

        /// <summary>What it counts for the own limit. Null: there is none.</summary>
        public static string? Counts(MenuDesk desk, SpendingInfo? spending, long cents) =>
            spending?.LeftCents is { } left ? desk.Words.Text(TextIds.Counts, ("dollars", Said.Dollars(cents)), ("left", Said.Dollars(left))) : null;

        public static string Paragraphs(params string?[] parts) => string.Join(Said.Gap, parts.Where(p => !string.IsNullOrEmpty(p)));

        /// <summary>The largest letters in which a price fits on its button. A price is never cut.</summary>
        public static string PriceRole(MenuDesk desk, string price, float width) => PlayerNames.Role(desk.Look, price, width, "section", "button", "label", "small");
    }
}
