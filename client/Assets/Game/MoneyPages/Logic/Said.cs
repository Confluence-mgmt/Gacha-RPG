using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MoneyPages
{
    /// <summary>How money, times and packs are written on these pages.</summary>
    internal static class Said
    {
        /// <summary>US dollars, for the limit only. No price: that is the store's.</summary>
        public static string Dollars(long cents) => "$" + (cents / 100m).ToString("N2", CultureInfo.InvariantCulture);

        public static string Limit(MenuDesk desk, long? cents) => cents is { } some ? Dollars(some) : desk.Words.Text(TextIds.NoLimit);

        /// <summary>Where the phone is, as the news about a purchase have it.</summary>
        public static string Time(long atMs) => Whole(DateTimeOffset.FromUnixTimeMilliseconds(atMs).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));

        /// <summary>A price or a time that no line break takes apart.</summary>
        public static string Whole(string words) => words.Replace(' ', '\u00A0');

        /// <summary>Never shorter than it is.</summary>
        public static string Days(MenuDesk desk, long milliseconds)
        {
            var days = (long)Math.Ceiling(milliseconds / 86_400_000.0);
            return days == 1 ? desk.Words.Text(TextIds.OneDay) : desk.Words.Text(TextIds.Days, ("count", days));
        }

        /// <summary>What the pack is called, from what it gives. An app that is older than the pack does not know it.</summary>
        public static string Pack(MenuDesk desk, string offer, int pieces = 1)
        {
            var words = desk.Words;
            var name = !desk.Config.Tables.MoneyOfferTable.TryFindById(offer, out var it) ? words.Text(TextIds.PackUnknown) : it.Kind switch
            {
                OfferKind.CrystalPack => words.Text(TextIds.PackCrystals, ("count", Written.Number(it.Gives.Sum(g => (long)g.Count)))),
                OfferKind.DirectPull => it.Pull!.Count == 1 ? words.Text(TextIds.PackPull) : words.Text(TextIds.PackPulls, ("count", it.Pull.Count)),
                OfferKind.MonthlyCard => words.Text(TextIds.PackCard),
                OfferKind.StarterPack => words.Text(TextIds.PackStarter),
                _ => words.Text(TextIds.PackUnknown),
            };
            return pieces > 1 ? words.Text(TextIds.Pieces, ("count", pieces), ("pack", name)) : name;
        }

        /// <summary>How high these words are when they break into lines of this width. Rather a little more, since only the glass knows the font.</summary>
        public static float High(MenuDesk desk, string text, float width, string role = "body")
        {
            var size = desk.Look.Role(role).Size;
            var parts = text.Split(new[] { Gap }, StringSplitOptions.None);
            return (parts.Length - 1) * GapHigh + parts.Sum(part => (float)Math.Ceiling(Wrap.Lines(part, width, words => PlayerNames.Wide(words) * size).Count * size * Wrap.Lead));
        }

        /// <summary>Between two paragraphs. Each is a text of its own: the check of the pictures (tools/ui) takes an empty line for a fault.</summary>
        public const string Gap = "\n\n";
        private const float GapHigh = 32;

        /// <summary>Words of one or more paragraphs, as high as High says. The first has the id, the others the id and their number.</summary>
        public static IEnumerable<UiKit.Element> Paragraphs(MenuDesk desk, string id, string at, float y, float width, string text, string align = "left")
        {
            var parts = text.Split(new[] { Gap }, StringSplitOptions.None);
            for (var i = 0; i < parts.Length; i++)
            {
                var high = High(desk, parts[i], width);
                yield return Make.Text(i == 0 ? id : id + "/" + i, at, 540 - width / 2, y, width, high, parts[i], "body", align, true);
                y += high + GapHigh;
            }
        }

        /// <summary>The list of a page ends above Back: a button that lies half under it is a button that nobody hits.</summary>
        public static UiKit.Element AboveBack() => Make.Room("Above", "bottom", 1909 - 8);

        public static string Store(MenuDesk desk, PurchaseStore store) => desk.Words.Text(store == PurchaseStore.Apple ? TextIds.Apple : TextIds.Google);
    }
}
