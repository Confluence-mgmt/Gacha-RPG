using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Strings;

namespace Game.ShopScreens
{
    /// <summary>What a shop sells and takes, in words and pictures. Places in the box are no things of the config, so they are called here.</summary>
    public static class ShopWords
    {
        public static string Shop(StringTable words, string shop) => words.HasName("shop." + shop) ? words.Name("shop." + shop) : words.Text(TextIds.Nameless);

        public static string Name(StringTable words, string id) => id switch
        {
            ShopsItems.UnitPlaces => words.Text(TextIds.UnitPlaces),
            ShopsItems.ItemPlaces => words.Text(TextIds.ItemPlaces),
            _ => Things.Name(words, id),
        };

        public static string Icon(string id) => id switch
        {
            ShopsItems.UnitPlaces => "units",
            ShopsItems.ItemPlaces => "equip",
            _ => Things.Icon(id),
        };

        public static string Amount(StringTable words, ItemCount thing, long times = 1) => words.Text(TextIds.Thing, ("name", Name(words, thing.Item)), ("count", Written.Number(thing.Count * times)));

        public static string All(StringTable words, IEnumerable<ItemCount> things, long times = 1) => string.Join(", ", things.Select(t => Amount(words, t, times)));

        /// <summary>Such as "2 of 5 left this month". Null: it has no end.</summary>
        public static string? Stock(StringTable words, ShopLineInfo line) => line.Stock == 0 ? null
            : words.Text(TextIds.Stock + line.StockEvery.ToString().ToLowerInvariant(), ("left", Written.Number(line.Left)), ("stock", Written.Number(line.Stock)));

        public static bool SoldOut(ShopLineInfo line) => line.Stock > 0 && line.Left <= 0;

        public static bool OnlyPlaces(ShopLineInfo line) => line.Gives.Length > 0 && line.Gives.All(g => g.Item == ShopsItems.UnitPlaces || g.Item == ShopsItems.ItemPlaces);

        /// <summary>The sentence for a code of the server.</summary>
        public static string Why(StringTable words, string code) => words.HasText("refused." + code) ? words.Text("refused." + code) : words.Text(Menu.TextIds.TroubleBody);
    }
}
