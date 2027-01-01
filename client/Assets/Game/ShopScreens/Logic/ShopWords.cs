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

        public static string Icon(string id) => ShopArt.Icon(id);

        public static string Amount(StringTable words, ItemCount thing, long times = 1) => words.Text(TextIds.Thing, ("name", Name(words, thing.Item)), ("count", Written.Number(thing.Count * times)));

        public static string All(StringTable words, IEnumerable<ItemCount> things, long times = 1) => string.Join(", ", things.Select(t => Amount(words, t, times)));

        /// <summary>What it is good for, in a sentence: the one of the page Items. Null: room in the box says it by its name.</summary>
        public static string? About(StringTable words, string id) => id == ShopsItems.UnitPlaces || id == ShopsItems.ItemPlaces ? null : Things.Words(words, TextIds.About, id);

        /// <summary>The same for all that one line gives. Several things say it only when they are of one kind, such as three kinds of seeds: the words of that kind.</summary>
        public static string? About(StringTable words, ItemCount[] gives)
        {
            if (gives.Length == 1) return About(words, gives[0].Item);
            var kinds = gives.Select(g => g.Item.Split('_')[0]).Distinct().ToArray();
            return kinds.Length == 1 ? About(words, kinds[0]) : null;
        }

        /// <summary>Where a currency comes from, when that is a place which opens later.</summary>
        private static readonly (string Item, Unlock From, string Place)[] Later = { ("arena_medal", Unlock.Arena, TextIds.PlaceArena), ("guild_mark", Unlock.Guilds, TextIds.PlaceGuild), ("raid_core", Unlock.WeeklyRaid, TextIds.PlaceRaid) };

        /// <summary>Nobody can have what this costs yet: what has to open first, and when, such as "Arena: from rank 10". Null: nothing stands in the way.</summary>
        public static string? Needs(MenuDesk desk, ShopLineInfo line)
        {
            if (!desk.Player.Loaded) return null;
            foreach (var (item, from, place) in Later)
            {
                // Whoever has some already, as a gift, can pay with it.
                if (desk.Player.Count(item) > 0 || line.Price.All(p => p.Item != item) || !(desk.Player.Progress.Unlocks.FirstOrDefault(u => u.What == from) is { Open: false } needs)) continue;
                var name = ("place", (object?)desk.Words.Text(place));
                // The raid needs a rank and an awakened unit (T-145). Who has the rank reads what is left.
                if (needs.Unit == UnlockUnit.Awakened && desk.Player.Rank.Rank >= needs.Rank) return desk.Words.Text(TextIds.NeedsAwakened, name);
                if (needs.Rank > 0) return desk.Words.Text(TextIds.NeedsRank, name, ("rank", needs.Rank));
                if (needs.Chapter > 0) return desk.Words.Text(TextIds.NeedsChapter, name, ("chapter", needs.Chapter));
                if (needs.Stage != null && desk.Words.HasName("stage." + needs.Stage)) return desk.Words.Text(TextIds.NeedsStage, name, ("stage", desk.Words.Name("stage." + needs.Stage)));
                return desk.Words.Text(TextIds.NeedsLater, name);
            }
            return null;
        }

        /// <summary>Such as "2 of 5 left this month". Null: it has no end.</summary>
        public static string? Stock(StringTable words, ShopLineInfo line) => line.Stock == 0 ? null
            : words.Text(TextIds.Stock + line.StockEvery.ToString().ToLowerInvariant(), ("left", Written.Number(line.Left)), ("stock", Written.Number(line.Stock)));

        public static bool SoldOut(ShopLineInfo line) => line.Stock > 0 && line.Left <= 0;

        public static bool OnlyPlaces(ShopLineInfo line) => line.Gives.Length > 0 && line.Gives.All(g => g.Item == ShopsItems.UnitPlaces || g.Item == ShopsItems.ItemPlaces);

        /// <summary>The sentence for a code of the server.</summary>
        public static string Why(StringTable words, string code) => words.HasText("refused." + code) ? words.Text("refused." + code) : words.Text(Menu.TextIds.TroubleBody);
    }
}
