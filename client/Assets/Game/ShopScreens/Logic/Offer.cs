using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>
    /// One line of a shop as a large card: the picture of its group, before it the thing itself, large. At the left what is inside, at the foot how often and, as the
    /// largest word of all, what it costs. Its end in the corner. Nothing here says more than the server does: no old price, no seconds that run.
    /// </summary>
    internal static class Offer
    {
        public const string Prefix = "Offer/";
        private const float Left = 87, Width = 906;

        /// <summary>As high as in the reference, when the card does not grow.</summary>
        public const float Height = 357;

        /// <summary>The dark strip at the foot of the card.</summary>
        private const float Foot = 84;

        /// <summary>Room for one digit of a price.</summary>
        private const float Digit = 38;

        /// <summary>So many things have a line of their own. A fourth line says how many more there are.</summary>
        private const int Lines = 4;

        public static string Id(string shop, string line) => Prefix + shop + "/" + line;

        /// <param name="aside">How far it stands beside its place while it comes or goes. Null: it stands there.</param>
        /// <param name="taller">So many times as high as usual.</param>
        public static IEnumerable<Element> Parts(MenuDesk desk, ShopPageInfo shop, ShopLineInfo line, string art, float y, float taller, float? aside)
        {
            var words = desk.Words;
            var id = Id(shop.Shop.Id, line.Id);
            var x = Left + (aside ?? 0);
            var high = Height * taller;
            var soldOut = ShopWords.SoldOut(line);
            Element It(Element e)
            {
                e.Still = aside != null;
                return e;
            }
            Element Words(string name, float atX, float atY, float width, float height, string text, string role, string align = "left") => It(Make.Text(id + name, "list", x + atX, y + atY, width, height, text, role, align));

            yield return It(Make.Part(id, "banner-card", "list", x, y, Width, high, e =>
            {
                e.Art = art;
                e.Text2 = shop.Shop.ClosesAtMs == 0 ? null : words.Text(TextIds.Ends, ("time", desk.Left(shop.Shop.ClosesAtMs)));
                if (soldOut) (e.Flag, e.FlagTint) = (words.Text(TextIds.SoldOut), "off");
                // The arrows beside it have their own room for a finger.
                (e.HitNumbers, e.Swipe) = (new[] { x + 43, y, Width - 86, high }, Prefix + shop.Shop.Id);
            }));
            // Soft dark under the words only: the picture stays a picture.
            yield return It(Make.Part(id + "/Shade", "art", "list", x + 10, y + 10, 520, high - 20 - Foot, e => (e.Art, e.Tint) = ("band", "scrim")));
            yield return It(Make.Part(id + "/Foot", "art", "list", x + 10, y + high - Foot - 10, Width - 20, Foot, e => (e.Art, e.Tint) = ("band", "shade")));
            var first = line.Gives.Length > 0 ? line.Gives[0].Item : "";
            var step = 46 * taller;
            var from = 24 + 68 * taller;
            yield return Words("/Title", 48, 22 * taller, 560, 66, ShopWords.Name(words, first), "section");
            var rows = line.Gives.Length > Lines ? Lines - 1 : line.Gives.Length;
            for (var i = 0; i < rows; i++)
            {
                var (row, thing) = (i, line.Gives[i]);
                yield return It(Make.Part(id + "/Gives/" + row, "art", "list", x + 48, y + from + step * row + 3, 40, 40, e => (e.Art, e.Tint) = Things.IsUnit(thing.Item) ? (Things.Face(thing.Item), null) : ("icon_" + ShopWords.Icon(thing.Item), ShopArt.Tint(thing.Item))));
                yield return Words("/Gives/" + row + "/Name", 102, from + step * row, 496, 46, ShopWords.Amount(words, thing), "label");
            }
            if (rows < line.Gives.Length) yield return Words("/More", 102, from + step * rows, 496, 46, words.Text(TextIds.AndMore, ("count", line.Gives.Length - rows)), "label");
            // Between the end in the corner and the price.
            var size = Math.Min(260, high - Foot - 72);
            foreach (var e in ShopArt.Parts(id + "/Picture", "list", x + 748 - size / 2, y + 66 + (high - Foot - 72 - size) / 2, size, first, soldOut)) yield return It(e);
            // All of the price in one line, from the right, each with the sign of what is asked for.
            var count = line.Price.Length;
            var sign = count > 2 ? 52f : 64f;
            var end = x + Width - 32;
            var most = Math.Min(236, (Width - 64) / Math.Max(1, count) - sign - 16);
            for (var i = count - 1; i >= 0; i--)
            {
                var (at, price) = (i, line.Price[i]);
                var number = Written.Number(price.Count, count > 2 ? 10_000 : 1_000_000);
                var wide = Math.Min(most, 24 + Digit * number.Length); // its sign stands right before it
                yield return It(Make.Text(id + "/Price/" + at, "list", end - wide, y + high - Foot - 8, wide, 80, number, "title", "right"));
                yield return It(Make.Part(id + "/Price/" + at + "/Sign", "art", "list", end - wide - sign, y + high - Foot - 8 + (80 - sign) / 2, sign, sign, e => (e.Art, e.Tint) = ("icon_" + ShopWords.Icon(price.Item), ShopArt.Tint(price.Item))));
                end -= wide + sign + 16;
            }
            if (ShopWords.Stock(words, line) is { } stock)
            {
                // Beside the price, or over it when three prices take all of the foot.
                var room = end - x - 48;
                if (room >= 250) yield return Words("/Stock", 48, high - Foot - 8, room, 80, stock, "label");
                else yield return It(Make.Part(id + "/Stock", "name-plate", "list", x + Width - 30 - 300, y + high - Foot - 58, 300, 48, e => (e.Text, e.Role) = (stock, "small")));
            }
        }
    }
}
