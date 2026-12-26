using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>One line of a shop as a large card: what is inside at the left, how often and what it costs at the right, its end in the corner.</summary>
    internal static class Offer
    {
        public const string Prefix = "Offer/";
        private const float Left = 87, Width = 906, Height = 357;

        /// <summary>So many things have a line of their own. A fourth line says how many more there are.</summary>
        private const int Lines = 4;

        public static string Id(string shop, string line) => Prefix + shop + "/" + line;

        /// <param name="aside">How far it stands beside its place while it comes or goes. Null: it stands there.</param>
        public static IEnumerable<Element> Parts(MenuDesk desk, ShopPageInfo shop, ShopLineInfo line, float y, float? aside)
        {
            var words = desk.Words;
            var id = Id(shop.Shop.Id, line.Id);
            var x = Left + (aside ?? 0);
            var soldOut = ShopWords.SoldOut(line);
            Element It(Element e)
            {
                e.Still = aside != null;
                return e;
            }
            Element Words(string name, float atX, float atY, float width, float height, string text, string role, string align = "left") => It(Make.Text(id + name, "list", x + atX, y + atY, width, height, text, role, align));

            yield return It(Make.Part(id, "banner-card", "list", x, y, Width, Height, e =>
            {
                e.Text2 = shop.Shop.ClosesAtMs == 0 ? null : words.Text(TextIds.Ends, ("time", desk.Left(shop.Shop.ClosesAtMs)));
                if (soldOut) (e.Flag, e.FlagTint) = (words.Text(TextIds.SoldOut), "off");
                // The arrows beside it have their own room for a finger.
                (e.HitNumbers, e.Swipe) = (new[] { x + 43, y, Width - 86, Height }, Prefix + shop.Shop.Id);
            }));
            yield return It(Make.Part(id + "/Inside", "panel", "list", x + 22, y + 22, 590, 252));
            yield return Words("/Title", 48, 32, 540, 56, ShopWords.Name(words, line.Gives.Length > 0 ? line.Gives[0].Item : ""), "section");
            var rows = line.Gives.Length > Lines ? Lines - 1 : line.Gives.Length;
            for (var i = 0; i < rows; i++)
            {
                var (row, thing) = (i, line.Gives[i]);
                yield return It(Make.Part(id + "/Gives/" + row, "art", "list", x + 48, y + 92 + 44 * row, 38, 38, e => (e.Art, e.Tint) = ("icon_" + ShopWords.Icon(thing.Item), "sign")));
                yield return Words("/Gives/" + row + "/Name", 98, 88 + 44 * row, 500, 44, ShopWords.Amount(words, thing), "label");
            }
            if (rows < line.Gives.Length) yield return Words("/More", 98, 88 + 44 * rows, 500, 44, words.Text(TextIds.AndMore, ("count", line.Gives.Length - rows)), "label");
            yield return It(Make.Part(id + "/Picture", "art", "list", x + 674, y + 82, 150, 150, e =>
            {
                var first = line.Gives.Length > 0 ? line.Gives[0].Item : "";
                if (Things.IsUnit(first)) e.Art = Things.Face(first);
                else (e.Art, e.Tint) = ("icon_" + ShopWords.Icon(first), Things.Tint(first));
            }));
            if (ShopWords.Stock(words, line) is { } stock)
            {
                yield return It(Make.Part(id + "/Stock", "name-plate", "list", x + 622, y + 230, 262, 48, e => (e.Text, e.Role) = (stock, "small")));
            }
            // All of the price in one line, from the right, each with the sign of what is asked for.
            var end = x + Width - 28;
            for (var i = line.Price.Length - 1; i >= 0; i--)
            {
                var (at, price) = (i, line.Price[i]);
                var wide = line.Price.Length > 2 ? 150f : 210f;
                yield return It(Make.Text(id + "/Price/" + at, "list", end - wide, y + 285, wide, 60, Written.Number(price.Count, 1_000_000), "numberBig", "right"));
                yield return It(Make.Part(id + "/Price/" + at + "/Sign", "art", "list", end - wide - 56, y + 289, 52, 52, e => (e.Art, e.Tint) = ("icon_" + ShopWords.Icon(price.Item), Things.Tint(price.Item))));
                end -= wide + 72;
            }
        }
    }
}
