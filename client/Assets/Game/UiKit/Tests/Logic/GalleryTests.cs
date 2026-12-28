using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>Every part exists once, in every state, and nobody needs the colors to tell the states apart.</summary>
    public sealed class GalleryTests
    {
        private static readonly string[] Wanted =
        {
            "main-button", "second-button", "danger-button", "icon-button", "tab", "panel", "pop-up", "bottom-bar", "top-bar", "unit-card", "item-card",
            "currency-chip", "progress-ring", "progress-bar", "star-row", "element-badge", "timer-flag", "banner-card", "list-row", "slider", "switch",
            "toast", "empty-state", "speech-box", "sticker", "number-roller",
        };

        private static IReadOnlyList<Element> Shown() => KitFiles.GalleryPages().SelectMany(p => p.Elements).Where(e => e.Id.EndsWith(" " + e.State, StringComparison.Ordinal)).ToArray();

        [Test]
        public void EveryPartEveryState()
        {
            CollectionAssert.IsSubsetOf(Wanted, Parts.Names, "design add-on 4.4");
            var look = KitFiles.Plain();
            var shown = Shown();
            foreach (var part in Parts.Names)
                foreach (State state in Enum.GetValues(typeof(State)))
                    Assert.IsTrue(shown.Any(e => e.Part == part && e.State == state), part + " " + state + " is not in the gallery");
            foreach (var form in new[] { "small", "list", "medium", "battle" }) Assert.IsTrue(shown.Any(e => e.Part == "unit-card" && e.Form == form), form);

            // Without any color the six states of a part are still six different drawings.
            foreach (var sample in shown.GroupBy(e => e.Part + e.Form))
            {
                var drawings = sample.ToDictionary(e => e.State, e => string.Join("|", Parts.Build(e, new Box(0, 0, e.Rect.Width, e.Rect.Height), look)
                    .Select(p => p.Kind + p.Picture + p.Text + p.Box + p.Share)));
                Assert.AreEqual(6, drawings.Count, sample.Key);
                foreach (var a in drawings)
                    foreach (var b in drawings)
                        if (a.Key < b.Key) Assert.AreNotEqual(a.Value, b.Value, sample.Key + ": only a color tells " + a.Key + " from " + b.Key);
            }
        }

        [Test]
        public void OnlyWhatIsThereAnswersAFinger()
        {
            foreach (var e in Shown())
                Assert.AreEqual(Parts.CanBeTouched(e) && e.State != State.Disabled && e.State != State.Loading, Parts.Answers(e), e.Id);
            Assert.IsTrue(Parts.CanBeTouched(new Element { Part = "main-button" }));
            Assert.IsFalse(Parts.CanBeTouched(new Element { Part = "panel" }));
            Assert.IsTrue(Parts.CanBeTouched(new Element { Part = "unit-card", Form = "team" }));
            Assert.IsFalse(Parts.CanBeTouched(new Element { Part = "unit-card", Form = "still" }), "a hero who only shows");
            Assert.IsFalse(Parts.CanBeTouched(new Element { Part = "currency-chip" }), "a chip without a plus only shows");
        }

        /// <summary>What cannot be done now looks like it, and a tap still says why: no button stays bright because of the color of its kind.</summary>
        [Test]
        public void ADullButtonLooksDullAndAnswers()
        {
            foreach (var part in new[] { "main-button", "second-button", "icon-button" })
            {
                var dull = new Element { Id = "X", Part = part, Text = "Go", Tint = "off" };
                var pieces = Parts.Build(dull, new Box(0, 0, 300, 130), KitFiles.Plain()).ToArray();
                Assert.AreEqual("off", pieces[0].Tint, part);
                Assert.AreEqual("offText", pieces.Single(p => p.Text == "Go").WordColor, part);
                Assert.IsTrue(Parts.Answers(dull), part);
            }
        }

        /// <summary>A row whose right end holds a button of its own, such as Use, takes no taps itself. Every other row does.</summary>
        [Test]
        public void ARowWithItsOwnButtonLeavesTheTapsToIt()
        {
            Assert.IsTrue(Parts.CanBeTouched(new Element { Id = "Row", Part = "list-row" }));
            Assert.IsFalse(Parts.CanBeTouched(new Element { Id = "Row", Part = "list-row", Form = "button" }));
            Assert.IsFalse(Parts.CanBeTouched(new Element { Id = "Row", Part = "list-row", Form = "still" }));
        }

        /// <summary>Tap 124 x 124, two never share a place, nothing leaves the safe area: tools/ui measures the same on pictures.</summary>
        [Test]
        public void EveryTapHasRoom()
        {
            var look = KitFiles.Plain();
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
                foreach (var (name, glass) in KitFiles.Glasses)
                {
                    var hits = Composer.Pieces(layout, new Placing(glass, layout), look).Where(p => p.Hit != null)
                        .Select(p => (p.Id, Full: p.Hit!.Value, Box: p.Window == null ? p.Hit : p.Hit.Value.Within(p.Window.Value))).Where(p => p.Box != null).ToArray();
                    Assert.IsNotEmpty(hits, layout.Name);
                    for (var i = 0; i < hits.Length; i++)
                    {
                        var a = hits[i].Box!.Value;
                        var where = layout.Name + " " + name + " " + hits[i].Id + " " + a;
                        Assert.That(Math.Min(hits[i].Full.Width, hits[i].Full.Height), Is.GreaterThanOrEqualTo(124f), where);
                        Assert.IsTrue(a.X >= 0 && a.Right <= glass.Width && a.Y >= glass.Above && a.Bottom <= glass.Height - glass.Below, where);
                        for (var j = 0; j < i; j++)
                        {
                            var b = hits[j].Box!.Value;
                            Assert.IsFalse(a.X < b.Right - .5f && b.X < a.Right - .5f && a.Y < b.Bottom - .5f && b.Y < a.Bottom - .5f, where + " shares a place with " + hits[j].Id + " " + b);
                        }
                    }
                }
        }

        [Test]
        public void EveryPictureIsThere()
        {
            var look = KitFiles.Plain();
            var missing = KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages())
                .SelectMany(l => Composer.Pieces(l, new Placing(KitFiles.Glasses[0].Glass, l), look)).Where(p => p.Kind != PieceKind.Word)
                .Select(p => p.Picture).Append("tap_ring").Append("edge_down").Distinct().Where(n => !File.Exists(Path.Combine(KitFiles.LookFile(Look.Plain), "Pictures", n + ".png"))).ToArray();
            Assert.IsEmpty(missing, string.Join("\n", missing));

            // 130 bytes of text in the place of each picture: Unity would show nothing at all and say little.
            var pointers = Directory.GetFiles(Path.Combine(KitFiles.Assets, "Art/UiKit"), "*.png", SearchOption.AllDirectories).Where(f => !KitFiles.IsPicture(File.ReadAllBytes(f))).ToArray();
#if !UNITY_5_3_OR_NEWER
            // GitHub's check for every push looks at no picture and does not fetch them. The Unity job does: UnityJobTests.FetchesThePictures.
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") return;
#endif
            Assert.IsEmpty(pointers, "Git LFS did not bring these: git lfs pull\n" + string.Join("\n", pointers));
        }

        [Test]
        public void APointerIsNoPicture()
        {
            Assert.IsFalse(KitFiles.IsPicture(System.Text.Encoding.ASCII.GetBytes("version https://git-lfs.github.com/spec/v1\noid sha256:4d7a\nsize 12345\n")));
            Assert.IsTrue(KitFiles.IsPicture(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }));
        }

        /// <summary>The parts can build the screens of docs/REFERENCE_TOUR.md: some of its measures, give or take 8.</summary>
        [Test]
        public void TheOrderOfTheReference()
        {
            var home = KitFiles.Layout("home").Elements.ToDictionary(e => e.Id, e => e.Rect);
            Assert.AreEqual(531f, home["Quests"].MiddleX, 8f, "the big button stands in the middle");
            Assert.That(home["Arena"].Right, Is.LessThanOrEqualTo(home["Quests"].X));
            Assert.That(home["Exploring"].X, Is.GreaterThanOrEqualTo(home["Quests"].Right));
            Assert.That(home["Figure"].Height, Is.GreaterThan(2100 / 3f), "one figure fills more than a third");
            CollectionAssert.AreEqual(new[] { "Home", "Units", "Equip", "Shop", "Summon", "Menu" }, KitFiles.Layout("home").Elements.Where(e => e.Part == "tab").Select(e => e.Text));
            var battle = KitFiles.Layout("battle").Elements.ToDictionary(e => e.Id, e => e.Rect);
            for (var i = 0; i < 12; i++)
            {
                var card = battle["Card " + (i % 4 + 1)];
                Assert.AreEqual(card.MiddleX, battle["Item " + (i + 1)].MiddleX, 8f, "three items under each card");
                Assert.That(battle["Item " + (i + 1)].Y, Is.GreaterThanOrEqualTo(card.Bottom));
            }
            // The tour is 1871 high, the canvas has 2100 between its safe areas: what stands at the bottom is 229 lower, after the 140 above.
            Assert.AreEqual(1085f + 140 + 229, battle["Strip"].Y, 8f, "where the field ends");
            for (var i = 0; i < 4; i++) Assert.AreEqual(3f + i * 271, battle["Card " + (i + 1)].X, 8f);
            var banners = KitFiles.Layout("exploring").Elements.Where(e => e.Part == "banner-card").Select(e => e.Rect).ToArray();
            Assert.AreEqual(new Box(57, banners[0].Y, 971, 234), banners[0]);
            Assert.AreEqual(273f, banners[1].Y - banners[0].Y);
        }

        /// <summary>
        /// The numbers of the tables in docs/REFERENCE_TOUR.md: left, right, top, bottom, give or take 8. It counts from the safe areas of a
        /// screen that is 1871 high, ours has 2100 between them. So what hangs at the top is 140 lower here, what stands at the bottom 369.
        /// </summary>
        [TestCase("home", "Top/Name", 30, 425, 38, 88)]
        [TestCase("home", "Top/Gold", 625, 895, 38, 88)]
        [TestCase("home", "Top/Crystals", 905, 1065, 38, 88)]
        [TestCase("home", "Top/Rank", 5, 415, 120, 200)]
        [TestCase("home", "Top/Emblem", 415, 660, 10, 230)]
        [TestCase("home", "Top/Energy", 650, 1065, 120, 200)]
        [TestCase("home", "Banner", 0, 538, 244, 404)]
        [TestCase("home", "Starter", 21, 241, 460, 680)]
        [TestCase("home", "Event missions", 857, 1056, 524, 730)]
        [TestCase("home", "Pass", 35, 198, 907, 1056)]
        [TestCase("home", "Missions", 0, 290, 1098, 1222)]
        [TestCase("home", "Event", 772, 1049, 978, 1261)]
        [TestCase("home", "Raid", 305, 751, 1105, 1254)]
        [TestCase("home", "Quests", 354, 708, 1240, 1594)]
        [TestCase("home", "Arena", 0, 361, 1275, 1434)]
        [TestCase("home", "Exploring", 695, 1063, 1275, 1434)]
        [TestCase("home", "Town", 0, 361, 1474, 1637)]
        [TestCase("home", "Join", 695, 1063, 1474, 1637)]
        [TestCase("home", "Tabs/Home", 0, 180, 1680, 1871)]
        [TestCase("stages", "Title", 0, 640, 255, 337)]
        [TestCase("stages", "Exchange", 680, 1075, 230, 340)]
        [TestCase("stages", "Back", 17, 220, 1548, 1648)]
        [TestCase("prepare", "Member 1", 0, 266, 361, 836)]
        [TestCase("prepare", "Equipment", 390, 687, 836, 1127)]
        [TestCase("prepare", "Band", 10, 1070, 1176, 1396)]
        [TestCase("prepare", "Battle", 300, 780, 1523, 1655)]
        [TestCase("battle", "Menu", 883, 1077, 16, 116)]
        [TestCase("battle", "Next blow", 485, 595, 170, 280)]
        [TestCase("battle", "Auto", 907, 1066, 921, 985)]
        [TestCase("battle", "Boss life/Element", 35, 128, 960, 1060)]
        [TestCase("battle", "Boss life", 135, 1035, 995, 1023)]
        [TestCase("battle", "Boss life/Orbs", 135, 360, 1030, 1072)]
        [TestCase("battle", "Card 1", 3, 258, 1104, 1372)]
        [TestCase("battle", "Card 4", 816, 1077, 1104, 1372)]
        [TestCase("battle", "Item 1", 10, 248, 1382, 1514)]
        [TestCase("battle", "Item 12", 832, 1070, 1689, 1821)]
        public void TheMeasuresOfTheReference(string screen, string id, int left, int right, int top, int bottom)
        {
            var e = KitFiles.Layout(screen).Elements.Single(x => x.Id == id);
            var lower = e.At == "top" ? 140 : 369;
            var said = string.Format("{0} to {1}, {2} to {3}", e.Rect.X, e.Rect.Right, e.Rect.Y - lower, e.Rect.Bottom - lower);
            foreach (var (is_, wanted) in new[] { (e.Rect.X, left), (e.Rect.Right, right), (e.Rect.Y - lower, top), (e.Rect.Bottom - lower, bottom) })
                Assert.AreEqual(wanted, is_, 8.01f, said);
        }

        /// <summary>Six stages and their banner do not fit: the list moves, and its last row can be brought into its window.</summary>
        [Test]
        public void ALongListMoves()
        {
            var layout = KitFiles.Layout("stages");
            foreach (var (name, glass) in KitFiles.Glasses)
            {
                var placing = new Placing(glass, layout);
                var rows = layout.Elements.Where(e => e.At == Placing.List).Select(placing.Rect).ToArray();
                Assert.That(rows[0].Y, Is.GreaterThanOrEqualTo(placing.Window.Y), name);
                Assert.That(rows[^1].Moved(0, -placing.ListWay).Bottom, Is.LessThanOrEqualTo(placing.Window.Bottom), name);
                Assert.That(placing.Window.Bottom, Is.LessThan(placing.Rect(layout.Elements.Single(e => e.Id == "Back")).Y));
            }
            Assert.AreEqual(0f, new Placing(KitFiles.Glasses[0].Glass, KitFiles.Layout("home")).ListWay);
            Assert.That(new Placing(KitFiles.Glasses[1].Glass, layout).ListWay, Is.GreaterThan(100f));
        }

        [Test]
        public void ThingsStayWhereTheThumbIs()
        {
            var layout = KitFiles.Layout("home");
            Box At(string id, Glass glass) => new Placing(glass, layout).Rect(layout.Elements.Single(e => e.Id == id));
            Glass tall = KitFiles.Glasses[0].Glass, small = KitFiles.Glasses[1].Glass, tablet = KitFiles.Glasses[2].Glass;
            Assert.AreEqual(At("Quests", tall).Moved(0, -344), At("Quests", small));
            Assert.AreEqual(At("Quests", tall).Moved(180, -344), At("Quests", tablet));
            Assert.AreEqual(At("Top/Name", tall).Moved(0, -92), At("Top/Name", small));
            Assert.AreEqual(small.Height, At("Bottom", small).Bottom, "the bar reaches the edge of the glass");
            Assert.AreEqual(tablet.Width, At("Bottom", tablet).Width);
            Assert.AreEqual(0f, At("Top", small).Y);
            Assert.That(At("Figure", small).Bottom, Is.EqualTo(At("Figure", tall).Bottom - 344).Within(.01f), "its feet stay behind the buttons");
            var deep = new Glass(1080, 2340, 162, 100);
            Assert.AreEqual(At("Top/Name", tall).Moved(0, 22), At("Top/Name", deep), "a deep notch pushes only the top down");
            Assert.AreEqual(At("Quests", tall), At("Quests", deep));
        }
    }
}
