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

        [Test]
        public void AnItemThatThisAppDoesNotKnowHasTheSignOfItsKind()
        {
            foreach (var id in new[] { "eq_new", "eq_worn_new", "eq_", "item_storm_glass", "eq_storm_glass_2" })
                StringAssert.StartsWith("icon_", Things.Picture(id).Art, id);
            Assert.AreEqual(("icon_gold", (string?)"gold"), Things.Picture("gold"));
            Assert.AreEqual(("icon_book", (string?)"element_fire"), Things.Picture("xp_fire"));
        }
    }
}
