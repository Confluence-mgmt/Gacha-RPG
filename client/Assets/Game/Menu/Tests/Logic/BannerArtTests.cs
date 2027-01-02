using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.UiKit;
using Game.UiKit.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>T-216: the closed list of banners, and the pictures behind it.</summary>
    public sealed class BannerArtTests
    {
        private static readonly string Folder = Path.Combine(KitFiles.Assets, "Art/Banners");
        private static readonly string Pictures = Path.Combine(Folder, "Resources/Looks/Plain/Pictures");

        [Test]
        public void EachPictureIsThere()
        {
            foreach (var name in BannerArt.All) Assert.IsTrue(File.Exists(Path.Combine(Pictures, name + ".png")), name);
            // And nothing lies there that nobody shows: the town, the console and the fade have names of their own.
            var others = new Regex("^(town_|home_console|home_ground|ground_fade|banner_sky)");
            CollectionAssert.IsSubsetOf(Directory.GetFiles(Pictures, "*.png").Select(Path.GetFileNameWithoutExtension).Where(f => !others.IsMatch(f!)), BannerArt.All.ToArray());
        }

        /// <summary>From everything that is in the config today, and from ids that nobody knows.</summary>
        [Test]
        public void EachAnswerIsInTheList()
        {
            var all = BannerArt.All.ToArray();
            var config = PaperMenu.Config.Tables;
            var ids = config.GameEventTable.All.Select(e => e.Id).Concat(new[] { "ev_test", "", "_", "ev_rope" }).ToArray();
            foreach (var id in ids)
            {
                CollectionAssert.Contains(all, BannerArt.OfEvent(id), id);
                CollectionAssert.Contains(all, BannerArt.CardOfEvent(id), id);
            }
            foreach (var chapter in Enumerable.Range(0, 12))
                foreach (var place in Enumerable.Range(0, 9)) CollectionAssert.Contains(all, BannerArt.OfPlace(chapter, place), chapter + " " + place);
            foreach (var element in new[] { "fire", "water", "earth", "light", "dark", "neutral", "" })
            {
                CollectionAssert.Contains(all, BannerArt.OfGiant(element));
                if (BannerArt.HeroOf(element) is { } hero) CollectionAssert.Contains(all, hero);
                Assert.DoesNotThrow(() => KitFiles.Plain().Role(BannerArt.NameIn(element)), element);
            }
            foreach (var kind in config.StageTable.All.Where(s => s.Daily != null).Select(s => s.Id).Concat(new[] { "d_new", "" })) CollectionAssert.Contains(all, BannerArt.OfDaily(kind), kind);
            CollectionAssert.AreEqual(new[] { "banner_u01", "banner_u02", "banner_u07", "banner_u05", "banner_u15" }, new[] { "fire", "water", "earth", "light", "dark" }.Select(e => BannerArt.HeroOfDaily("d_evolve_" + e)), "who stands before each shrine");
            Assert.IsNull(BannerArt.Hero("u99"), "nobody stands in for one who is not painted");
            Assert.IsNull(BannerArt.Hero(null));
        }

        /// <summary>Told apart at a glance: every event of the calendar, every place of a chapter and every shrine has its own.</summary>
        [Test]
        public void NoTwoNeighboursShowTheSame()
        {
            var events = PaperMenu.Config.Tables.GameEventTable.All.Select(e => BannerArt.OfEvent(e.Id)).ToArray();
            Assert.AreEqual(events.Length, events.Distinct().Count());
            foreach (var chapter in new[] { 1, 2, 3 }) Assert.AreEqual(5, Enumerable.Range(1, 5).Select(p => BannerArt.OfPlace(chapter, p)).Distinct().Count());
            foreach (var row in new[] { new[] { "a", "a", "a", "a" }, new[] { BannerArt.Sky, BannerArt.Sky, BannerArt.Event, BannerArt.Event }, new[] { "a", "b", "b", BannerArt.Sky } })
            {
                var apart = BannerArt.Apart(row);
                Assert.AreEqual(row.Length, apart.Length);
                for (var i = 1; i < apart.Length; i++) Assert.AreNotEqual(apart[i - 1], apart[i], string.Join(" ", apart));
            }
            CollectionAssert.AreEqual(new[] { "a", "b", "a" }, BannerArt.Apart(new[] { "a", "b", "a" }), "who is different stays as he is");
        }

        /// <summary>A banner that leads on shows its own place. One with the picture of a daily stage, an event or a chapter would promise that (review of 55118eaa: the Alchemist had the gold stage).</summary>
        [Test]
        public void ALeadHasAPictureOfItsOwn()
        {
            var config = PaperMenu.Config.Tables;
            var others = config.StageTable.All.Where(s => s.Daily != null).Select(s => BannerArt.OfDaily(s.Id))
                .Concat(config.GameEventTable.All.SelectMany(e => new[] { BannerArt.OfEvent(e.Id), BannerArt.CardOfEvent(e.Id) }))
                .Concat(Enumerable.Range(1, 3).SelectMany(c => Enumerable.Range(1, 5).Select(p => BannerArt.OfPlace(c, p))))
                .Concat(new[] { "fire", "earth", "dark" }.Select(BannerArt.OfGiant)).ToArray();
            // What one knows it by: what stands before it, or the picture itself.
            var shown = MenuFrame.Leads.Values.Select(l => l.Before ?? l.Art).ToArray();
            CollectionAssert.AllItemsAreUnique(shown);
            // The story alone may show a place of a chapter: it keeps what that promises (T-280).
            CollectionAssert.IsEmpty(MenuFrame.Leads.Where(l => l.Key != MenuFrame.Story).SelectMany(l => new[] { l.Value.Art, l.Value.Before ?? l.Value.Art }).Intersect(others));
            Assert.AreEqual(BannerArt.OfPlace(1, 1), MenuFrame.Leads[MenuFrame.Story].Art);
            foreach (var name in shown) Assert.IsTrue(File.Exists(Path.Combine(Pictures, name + ".png")), name);
        }

        /// <summary>Law 8, and R74: out of which paid picture each came, and none of those with a bell.</summary>
        [Test]
        public void TheRecordNamesTheSources()
        {
            var record = JObject.Parse(File.ReadAllText(Path.Combine(Folder, "asset.json")));
            var sources = ((JObject)record["sources"]!).Properties().Concat(((JObject)record["heroes"]!).Properties()).ToArray();
            Assert.That(sources.Length, Is.GreaterThan(20));
            foreach (var source in sources)
            {
                var from = Path.Combine(KitFiles.Repo, (string)source.Value["from"]!);
                Assert.IsTrue(File.Exists(from), source.Name);
                Assert.AreEqual((string)JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(from)!, "asset.json")))["file"]!["sha256"]!, (string)source.Value["sha256"]!, source.Name);
            }
            var programs = string.Join("\n", Directory.GetFiles(Path.Combine(Folder, "Paint~"), "*.py").Select(File.ReadAllText));
            foreach (var bell in new[] { "field_a_mid", "field_b_mid", "home_day", "home_dusk", "emblem_a", "emblem_b" })
            {
                Assert.IsFalse(sources.Any(s => s.Name == bell), bell);
                Assert.IsFalse(Regex.IsMatch(programs, "['\"]" + bell + "['\"]"), bell);
            }
        }

        /// <summary>One size, so that a list does not leap, and small enough on a phone.</summary>
        [Test]
        public void TheyArePackedForPhones()
        {
            StringAssert.Contains("\"/Art/Banners/\"", File.ReadAllText(Path.Combine(KitFiles.Assets, "Game/UiKit/Editor/LookPictures.cs")));
            long packed = 0;
            foreach (var file in Directory.GetFiles(Pictures, "*.png"))
            {
                var bytes = File.ReadAllBytes(file);
#if !UNITY_5_3_OR_NEWER
                // GitHub's check for every push fetches no pictures.
                if (!KitFiles.IsPicture(bytes) && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") return;
#endif
                Assert.IsTrue(KitFiles.IsPicture(bytes), file + ": git lfs pull");
                int wide = Number(bytes, 16), high = Number(bytes, 20);
                var name = Path.GetFileNameWithoutExtension(file)!;
                if (Regex.IsMatch(name, "^banner_u\\d")) Assert.AreEqual((462, 420), (wide, high), name);
                else if (name.StartsWith("banner_", StringComparison.Ordinal)) Assert.AreEqual((1200, 400), (wide, high), name);
                else if (name.StartsWith("card_", StringComparison.Ordinal)) Assert.AreEqual((400, 400), (wide, high), name);
                packed += (wide + 5) / 6 * ((high + 5) / 6) * 16L; // ASTC 6x6: 16 bytes for each block
            }
            Assert.That(packed, Is.GreaterThan(5_000_000).And.LessThan(20_000_000));

            static int Number(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        }

        /// <summary>The name is real text, large, in the color of its element, and keeps clear of the hero at the right.</summary>
        [Test]
        public void TheNameStandsLargeAndClearOfTheHero()
        {
            var look = KitFiles.Plain();
            var banner = new Element { Id = "X", Part = "banner-card", Form = "place", Text = "The Ember Shrine", Role = "name_fire", Art = "banner_shrine_fire", Icon = "banner_u01", Text2 = "2 h", Tag = "Daily", Numbers = new float[] { 0, 0, 971, 234 } };
            var pieces = Parts.Build(banner, new Box(0, 0, 971, 234), look);
            Piece One(string id) => pieces.Single(p => p.Id == "X" + id);
            Assert.AreEqual((PieceKind.Word, "The Ember Shrine", "name_fire"), (One("/Title").Kind, One("/Title").Text, One("/Title").Role));
            Assert.That(look.Role("name_fire").Size, Is.GreaterThanOrEqualTo(60));
            Assert.AreEqual(5, new[] { "fire", "water", "earth", "light", "dark" }.Select(e => look.Color("name_" + e).Hex).Distinct().Count());
            Assert.AreEqual("banner_u01", One("/Hero").Picture);
            Assert.IsTrue(One("/Title").Box.Right <= One("/Hero").Box.X + 60, "only the light round the hero");
            Assert.IsFalse(pieces.Any(p => p.Id == "X/Dull"));
            banner.Tint = "off";
            Assert.IsTrue(Parts.Build(banner, new Box(0, 0, 971, 234), look).Any(p => p.Id == "X/Dull"), "what is closed is darker");
        }

        /// <summary>T-280: in a banner that a short list has made higher the hero grows with measure. He keeps his shape, stays in the right part, leaves the name its room and stands under the flag with the time.</summary>
        [Test]
        public void TheHeroOfAGrownBannerIsNotTooLarge([Values(234, 300, 400, 538, 720)] float high, [Values(971, 1040)] float wide, [Values(false, true)] bool flagged)
        {
            var banner = new Element { Id = "X", Part = "banner-card", Form = "place", Text = "The Ember Shrine", Role = "name_fire", Art = "banner_shrine_fire", Icon = "banner_u01", Text2 = flagged ? "2 h" : null, Numbers = new float[] { 0, 0, wide, 234 } };
            var pieces = Parts.Build(banner, new Box(0, 0, wide, high), KitFiles.Plain());
            Box Of(string id) => pieces.Single(p => p.Id == "X" + id).Box;
            var hero = Of("/Hero");
            Assert.AreEqual(1.1f, hero.Width / hero.Height, .01f, "his own shape");
            Assert.LessOrEqual(hero.Width, wide * .45f, "no more than his part of it");
            Assert.LessOrEqual(hero.Right, wide, "inside");
            Assert.That(hero.Bottom, Is.InRange(high - 20, high), "he stands at its foot");
            Assert.GreaterOrEqual(Of("/Title").Width, wide * .4f, "the name has its room");
            if (flagged && high > 234 * 1.25f) Assert.GreaterOrEqual(hero.Y, Of("/Left").Bottom - 14, "under the flag");
        }

        private sealed class OneBanner : MenuPage
        {
            public override float MostStretch => 2.3f;
            public override string Title => "One";
            public override System.Collections.Generic.IEnumerable<Element> Parts() => new[] { Make.Part("B", "banner-card", "list", 57, 512, 971, 234, e => (e.Form, e.Text, e.Text2, e.Text3, e.Tag, e.Role, e.Art, e.Icon) = ("place", "The Ember Shrine", "2 h", "Gives fire", "Daily", "name_fire", "banner_shrine_fire", "banner_u01")) };
        }

        /// <summary>T-280: the banner of a place gets higher with a short list, and nothing on it is pulled long: words, flags and signs are as large as drawn, and its picture covers it and keeps its shape.</summary>
        [Test]
        public void TheBannerOfAPlaceIsNotPulled([Values(0, 1, 2, 3)] int glass)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, new MenuPlace("One", () => new OneBanner()));
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("One"));
            menu.Pass(1000);
            Piece Of(string id) => menu.Pieces.Single(p => p.Id == "B" + id);
            var drawn = Parts.Build(menu.Part("B"), new Box(0, 0, 971, 234), KitFiles.Plain());
            Assert.Greater(Of("").Box.Height, 234 * 1.5f, "the list has made it higher");
            foreach (var id in new[] { "/Title", "/Line", "/Kind", "/Kind/Word", "/Left", "/Left/Time", "/Element" }) Assert.AreEqual(drawn.Single(p => p.Id == "B" + id).Box.Height, Of(id).Box.Height, .5f, id);
            Assert.AreEqual(1.1f, Of("/Hero").Box.Width / Of("/Hero").Box.Height, .01f);
            Assert.IsTrue(Of("/Art").Cover, "its picture is cut, and never pulled");
            Assert.AreEqual(Of("").Box.Height - 20, Of("/Art").Box.Height, 1);
        }
    }
}
