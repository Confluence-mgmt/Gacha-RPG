using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.UiKit.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>T-244: what can be given has a word and a picture.</summary>
    public sealed class ThingsTests
    {
        private static readonly string[] Kinds = { "currency", "material", "equipment", "unit" };

        /// <summary>Every thing that a file of the config names: what it gives and takes, what is made, what an event is paid in, who can be had.</summary>
        private static IEnumerable<string> Named()
        {
            foreach (var file in Directory.GetFiles(Path.Combine(PaperMenu.Repo, "config"), "*.json"))
                foreach (var row in ((JContainer)JToken.Parse(File.ReadAllText(file))).DescendantsAndSelf().OfType<JObject>())
                {
                    // With a count it is a gift or a price. Without one it is an ability or a banner of that kind.
                    if (Kinds.Contains(Text(row, "kind")) && row["count"] != null && Text(row, "id") is { } id) yield return id;
                    if (Text(row, "currency") is { } pays) yield return pays;
                    if (Text(row, "makes") is { } makes) yield return makes;
                }
            foreach (var item in PaperMenu.Config.Tables.EquipmentTable.All) yield return item.Id;
            foreach (var unit in PaperMenu.Config.Tables.UnitTable.All) yield return unit.Id;
            foreach (var stone in PaperMenu.Config.Equipment!.BreakStones.All().Values) yield return stone;
        }

        private static string? Text(JObject row, string key) => row[key] is { Type: JTokenType.String } text ? (string?)text : null;

        [Test]
        public void EveryThingHasAWord()
        {
            var all = Named().Distinct().ToArray();
            CollectionAssert.IsSubsetOf(new[] { "gold", "rope_strand", "raid_core", "eq_storm_glass", "enhance_small", "stone_heal", "u01" }, all, "the search finds all kinds");
            CollectionAssert.IsEmpty(all.Where(id => !PaperMenu.Words.HasName("item." + id) && !PaperMenu.Words.HasName("unit." + id)), "a player would not know what he gets");
            Assert.AreEqual("Event goods", Things.Name(PaperMenu.Words, "event_shell"), "of a newer config, and still no id");
        }

        /// <summary>Its own picture, or the sign of its kind in the color of that: whoever draws it asks no more.</summary>
        [Test]
        public void EveryThingHasAPicture()
        {
            var files = Directory.GetFiles(KitFiles.Assets, "*.png", SearchOption.AllDirectories).Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/")).ToLookup(Path.GetFileNameWithoutExtension);
            foreach (var id in Named().Distinct())
            {
                var (art, tint) = Things.Picture(id);
                Assert.AreEqual(1, files[art].Count(), id + " is drawn as " + art);
                if (tint != null) Assert.IsTrue(KitFiles.Plain().HasColor(tint), id + " " + tint);
            }
        }

        /// <summary>Which id shows which file, by a list made by hand (art-src/items/shown.json). That the painted thing of the list is in the file is asked by tools/art/post/tests/pictures.</summary>
        [Test]
        public void EachPaintedItemShowsWhatTheListSays()
        {
            var shown = ((JObject)JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "art-src/items/shown.json")))["shown"]!).Properties().ToDictionary(p => p.Name, p => (string)p.Value[0]!);
            // Also what nobody gives yet, as the fragments of two giants.
            var all = Named().Concat(PaperMenu.Config.Tables.MaterialTable.All.Select(m => m.Id)).Concat(PaperMenu.Config.Tables.CurrencyTable.All.Select(c => c.Id)).Distinct().ToArray();
            CollectionAssert.IsSubsetOf(shown.Keys, all, "the list names what the config has");
            CollectionAssert.IsEmpty(shown.Where(s => Things.Picture(s.Key).Art != s.Value).Select(s => $"{s.Key} is drawn as {Things.Picture(s.Key).Art}, and the list says {s.Value}"));
            CollectionAssert.IsEmpty(all.Where(id => !shown.ContainsKey(id) && shown.ContainsValue(Things.Picture(id).Art)), "a second thing with a painted picture, and not on the list");
        }

        /// <summary>
        /// Ruling R120, by what is IN the files and not by their names: two names of one file are one picture. Not a family either: five kinds of stones in one gray file were five colors only on pages that asked for the color (T-272).
        /// </summary>
        [Test]
        public void NoTwoThingsLookAlike()
        {
            var goods = PaperMenu.Config.Tables.CurrencyTable.All.Select(c => c.Id).Concat(PaperMenu.Config.Tables.MaterialTable.All.Select(m => m.Id)).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "arena_medal", "guild_mark", "market_bell", "enhance_small", "stone_support", "stone_defense", "boost_hp_king", "raid_core" }, goods);
            CollectionAssert.IsEmpty(Alike(goods));
            CollectionAssert.IsEmpty(goods.GroupBy(id => Inside(Things.Picture(id).Art)).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g)), "one file, and a page that forgets the color shows one thing");
        }

        /// <summary>All signs of the kit, not only those of things: "Now open for you" shows the Arena and Enhance equipment one after the other.</summary>
        [Test]
        public void NoTwoSignsAreOneFile()
        {
            var signs = Directory.GetFiles(KitFiles.Assets, "icon_*.png", SearchOption.AllDirectories).Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/")).Select(f => Path.GetFileNameWithoutExtension(f)!).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "icon_arena", "icon_equip", "icon_shop", "icon_chest", "icon_guild", "icon_raid", "icon_units" }, signs);
            CollectionAssert.IsEmpty(signs.GroupBy(Inside).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g)));
        }

        /// <summary>What a line of the shop gives looks like nothing that it costs, and like nothing else it gives.</summary>
        [Test]
        public void NoOfferLooksLikeItsPrice()
        {
            var lines = PaperMenu.Config.Tables.ShopRowTable.All.SelectMany(s => s.Lines).ToArray();
            Assert.Greater(lines.Length, 20);
            foreach (var line in lines)
                CollectionAssert.IsEmpty(Alike(line.Gives.Select(g => g.Id).Concat(line.Price.Select(p => p.Id)).OfType<string>().Distinct()), line.Id);
        }

        private static IEnumerable<string> Alike(IEnumerable<string> ids) => ids.GroupBy(id =>
        {
            var (art, tint) = Things.Picture(id);
            // As it is painted: no tint, or the word for that.
            if (tint is null or "sign") return Inside(art);
            var color = KitFiles.Plain().Color(tint);
            return Inside(art) + $" {color.R} {color.G} {color.B}";
        }).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g));

        private static string Inside(string art)
        {
            var file = Directory.GetFiles(KitFiles.Assets, art + ".png", SearchOption.AllDirectories).Single(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/"));
            using var sha = System.Security.Cryptography.SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)));
        }

        [Test]
        public void AnItemThatThisAppDoesNotKnowHasTheSignOfItsKind()
        {
            foreach (var id in new[] { "eq_new", "eq_worn_new", "eq_", "item_storm_glass", "eq_storm_glass_2" })
                StringAssert.StartsWith("icon_", Things.Picture(id).Art, id);
            Assert.AreEqual(("icon_gold", (string?)"gold"), Things.Picture("gold"));
            Assert.AreEqual(("icon_book_fire", (string?)"sign"), Things.Picture("xp_fire"));
            Assert.AreEqual(("shard", "gem_small_dark", "element_dark", "sign"), (Things.Icon("giant_wind_fragment"), Things.Icon("small_dark"), Things.Card("small_dark"), Things.Card("raid_core")));
        }
    }
}
