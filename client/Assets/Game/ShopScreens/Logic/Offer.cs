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
        private const float Digit = 34;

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
            // One thing alone has room for what it is good for. What is in a pack says it in the question after the tap.
            if (line.Gives.Length == 1 && ShopWords.About(words, first) is { } about)
                yield return It(Make.Text(id + "/About", "list", x + 48, y + from + step, 440, high - Foot - 10 - from - step, about, "quiet", "left", true));
            if (rows < line.Gives.Length) yield return Words("/More", 102, from + step * rows, 496, 46, words.Text(TextIds.AndMore, ("count", line.Gives.Length - rows)), "label");
            // Between the end in the corner and the price.
            var size = Math.Min(260, high - Foot - 72);
            foreach (var e in ShopArt.Parts(id + "/Picture", "list", x + 748 - size / 2, y + 66 + (high - Foot - 72 - size) / 2, size, first, soldOut)) yield return It(e);
            // All of the price in one line, from the right, each with the sign of what is asked for, on a plate that looks like the button the card is. Dull: it cannot be had now.
            var count = line.Price.Length;
            var sign = count > 2 ? 50f : 60f;
            const float Gap = 28;
            var most = Math.Min(236, (Width - 84) / Math.Max(1, count) - sign - Gap);
            var end = x + Width - 44;
            var foot = y + high - Foot - 4;
            var at = new (float X, float Wide, string Number)[count];
            for (var i = count - 1; i >= 0; i--)
            {
                var number = Written.Number(line.Price[i].Count, count > 2 ? 10_000 : 1_000_000);
                var wide = Math.Min(most, 12 + number.Sum(c => char.IsDigit(c) ? Digit : char.IsLetter(c) ? 1.4f * Digit : Digit / 2));
                at[i] = (end - wide, wide, number);
                end -= wide + sign + Gap;
            }
            if (count > 0) yield return It(Make.Part(id + "/Price", "art", "list", end, foot, x + Width - 16 - end, 80, e => (e.Art, e.Tint) = ("button", line.Refused != null ? "off" : "button")));
            for (var i = 0; i < count; i++)
            {
                var (row, price) = (i, line.Price[i]);
                yield return It(Make.Text(id + "/Price/" + row, "list", at[i].X, foot, at[i].Wide, 76, at[i].Number, "title", "right"));
                yield return It(Make.Part(id + "/Price/" + row + "/Sign", "art", "list", at[i].X - sign - 4, foot + (80 - sign) / 2, sign, sign, e => (e.Art, e.Tint) = ("icon_" + ShopWords.Icon(price.Item), ShopArt.Tint(price.Item))));
            }
            // Beside the price: how many are left, and what the player has of what is asked for. Where that does not fit beside two or three prices, the question after the tap says it.
            var room = end - x - 60;
            // What cannot be paid yet says when instead of how many: nobody counts what he cannot have.
            var needs = ShopWords.Needs(desk, line);
            var stock = needs ?? ShopWords.Stock(words, line);
            var stockWide = stock == null ? 0 : 20 + 17f * stock.Length;
            if (room >= stockWide)
            {
                if (stock != null) yield return Words("/Stock", 48, high - Foot - 4, stockWide, 80, stock, "label");
                string Held(bool named) => words.Text(TextIds.Held, ("things", string.Join(" / ", line.Price.Select(p => Written.Number(desk.Player.Count(p.Item), 100_000) + (named ? " " + ShopWords.Name(words, p.Item) : "")))));
                // With the name of the thing where there is room for it, else the number alone: the sign stands on the price.
                var held = count == 0 || needs != null ? null : new[] { Held(true), Held(false) }.FirstOrDefault(h => room >= stockWide + 20 + 17f * h.Length);
                if (held != null) yield return Words("/Held", 48 + stockWide, high - Foot - 4, 20 + 17f * held.Length, 80, held, line.Price.Any(p => desk.Player.Count(p.Item) < p.Count) ? ShopArt.TooLittle : "label");
            }
            else if (stock != null) yield return It(Make.Part(id + "/Stock", "name-plate", "list", x + Width - 30 - 300, y + high - Foot - 58, 300, 48, e => (e.Text, e.Role) = (stock, "small")));
        }
    }
}
