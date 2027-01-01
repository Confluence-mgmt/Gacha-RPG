using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.FramePlayer.Tests
{
    /// <summary>The same with a real import and real textures, in Unity: Assets/Editor/ArtImport/Tests.</summary>
    public sealed class ArtImportTests
    {
        private string _root = "";

        [SetUp]
        public void NewFolder() => Directory.CreateDirectory(_root = Path.Combine(Path.GetTempPath(), "units-" + Guid.NewGuid().ToString("N")));

        [TearDown]
        public void GoneAgain() => Directory.Delete(_root, true);

        [Test]
        public void NoCodeChange()
        {
            Assert.IsEmpty(UnitFolder.All(_root));
            Assert.IsEmpty(UnitFolder.All(Path.Combine(_root, "nowhere")));

            // Somebody lays a packed unit there under a name that no code knows, and later a boss.
            var name = "x" + Guid.NewGuid().ToString("N").Substring(0, 6);
            DrawnUnits.CopyTo(DrawnUnits.Unit, Path.Combine(_root, name));
            Assert.AreEqual(new[] { name }, new LabState(Names(), Read).Units);
            DrawnUnits.CopyTo(DrawnUnits.Boss, Path.Combine(_root, "boss_new"));
            // These are not units: nothing packed yet, and what Unity passes over.
            Directory.CreateDirectory(Path.Combine(_root, "empty"));
            DrawnUnits.CopyTo(DrawnUnits.Unit, Path.Combine(_root, "old~"));
            DrawnUnits.CopyTo(DrawnUnits.Unit, Path.Combine(_root, ".hidden"));

            var lab = new LabState(Names(), Read);
            Assert.AreEqual(new[] { "boss_new", name }, lab.Units);
            foreach (var (unit, actions) in new[] { ("boss_new", 2), (name, 13) })
            {
                lab.PickUnit(unit);
                Assert.IsNull(lab.Fault);
                Assert.AreEqual(actions, lab.Actions.Count);
                foreach (var action in lab.Actions)
                {
                    lab.PickAction(action);
                    lab.Advance(2 / 24.0);
                    Assert.Greater(lab.Player!.Frame, 1, action);
                }
            }
        }

        [Test]
        public void ABrokenUnitDoesNotHideTheOthers()
        {
            DrawnUnits.CopyTo(DrawnUnits.Boss, Path.Combine(_root, "a_broken"));
            File.Delete(Path.Combine(_root, "a_broken/boss_drawn_arm/animation.json"));
            DrawnUnits.CopyTo(DrawnUnits.Unit, Path.Combine(_root, "good"));
            var lab = new LabState(Names(), Read);
            Assert.AreEqual(new[] { "a_broken", "good" }, lab.Units);
            StringAssert.Contains("boss_drawn_arm/animation.json is missing", lab.Fault);
            StringAssert.Contains("is missing", lab.Words());
            lab.Advance(1);
            lab.Step(1);
            lab.PickUnit("good");
            Assert.IsNull(lab.Fault);
            Assert.AreEqual(1, lab.Player!.Frame);
        }

        [TestCase("Assets/Art/Units/u01/atlas_0.png", true, "u01")]
        [TestCase("Assets/Art/Units/boss_fire/boss_fire_arm/atlas_12.png", true, "boss_fire")]
        [TestCase("Assets/Art/Units/u01/animation.json", false, "u01")]
        [TestCase("Assets/Art/Units/boss_fire/parts.json", false, "boss_fire")]
        [TestCase("Assets/Art/Units/u01/contact_sheet.png", false, null)]
        [TestCase("Assets/Art/Units/u01/smear_skill.png", false, null)]
        [TestCase("Assets/Art/Units/atlas_0.png", false, null)]
        [TestCase("Assets/Art/Stills/u01/atlas_0.png", false, null)]
        public void WhichFilesAreMeant(string path, bool atlas, string? unit)
        {
            Assert.AreEqual(atlas, UnitFolder.IsAtlas(path));
            Assert.AreEqual(unit, UnitFolder.UnitOf(path));
            Assert.IsFalse(UnitFolder.IsDrawings(path));
        }

        /// <summary>True pixels are packed without loss, and belong to no animation.json.</summary>
        [Test]
        public void TheDrawingsOfAHeroAreMeantToo()
        {
            const string path = "Assets/Art/Units/u01/Resources/Motion/u01/motion_drawings_0.png";
            Assert.IsTrue(File.Exists(Path.Combine(DrawnUnits.Project, path)));
            Assert.IsTrue(UnitFolder.IsDrawings(path));
            Assert.IsFalse(UnitFolder.IsAtlas(path));
            Assert.IsNull(UnitFolder.UnitOf(path));
            Assert.IsFalse(UnitFolder.IsDrawings(path.Replace("drawings", "effects")));
        }

        /// <summary>
        /// A picture in Resources that no rule takes in is a cube map for Unity, because our .meta files hold only a guid, and Resources.Load finds no
        /// picture there. That each rule says "flat" is held by UnityCodeTests.EveryRuleForPicturesSaysThatTheyAreFlat.
        /// </summary>
        [Test]
        public void EveryPictureHasARule()
        {
            var assets = Path.Combine(DrawnUnits.Project, "Assets");
            var all = Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories).Select(f => "Assets/" + f.Substring(assets.Length + 1).Replace('\\', '/')).ToArray();
            Assert.Greater(all.Count(IsInTheApp), 200, "it looks at the wrong place");
            CollectionAssert.IsEmpty(WithoutARule(all), "nothing says that they are flat: put them where UnitTextures or LookPictures takes them in, or write a rule");

            // Somebody makes a new folder.
            const string made = "Assets/Game/Raids/Resources/Bosses/giant.png", old = "Assets/Art/Units/u01/Resources/Motion/u01/motion_drawings_7.png";
            Assert.AreEqual(new[] { made, "Assets/Resources/Upper.PNG" }, WithoutARule(new[] { made, old, "Assets/Resources/Upper.PNG", "Assets/Game/Raids/Resources/Looks/Plain/Pictures/giant.png",
                "Assets/Game/Raids/Preview~/Resources/giant.png", "Assets/Game/Raids/Pictures/giant.png", "Assets/Game/Raids/Resources/giant.json" }));
        }

        private static string[] WithoutARule(string[] files)
        {
            // What the five rules of the editor themselves say.
            var units = Source("Assets/Editor/ArtImport/UnitTextures.cs");
            StringAssert.Contains("var isTrue = UnitFolder.IsDrawings(assetPath) || UnitFolder.IsPixels(assetPath);", units);
            StringAssert.Contains("if (!isTrue && !UnitFolder.IsAtlas(assetPath) && !UnitFolder.IsShowcase(assetPath)) return;", units);
            var look = Regex.Match(Source("Assets/Game/UiKit/Editor/LookPictures.cs"), "if \\(!assetPath\\.Contains\\(\"([^\"]+)\"\\)\\) return;");
            Assert.IsTrue(look.Success, "LookPictures says in another way which pictures it takes");
            var painted = Regex.Match(Source("Assets/Game/Effects/Editor/PaintedTextures.cs"), "Folder = \"([^\"]+)\";");
            Assert.IsTrue(painted.Success, "PaintedTextures says in another way which pictures it takes");
            StringAssert.Contains("if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal)) return;", Source("Assets/Game/Effects/Editor/PaintedTextures.cs"));
            var places = Regex.Match(Source("Assets/Game/BattleView/Editor/PlacePictures.cs"), "Folder = \"([^\"]+)\";.+?if \\(!assetPath\\.StartsWith\\(Folder, System\\.StringComparison\\.Ordinal\\)\\) return;", RegexOptions.Singleline);
            Assert.IsTrue(places.Success, "PlacePictures says in another way which pictures it takes");
            var enemies = Regex.Match(Source("Assets/Game/BattleView/Editor/EnemyPictures.cs"), "Folder = \"([^\"]+)\";.+?if \\(!assetPath\\.StartsWith\\(Folder, System\\.StringComparison\\.Ordinal\\)\\) return;", RegexOptions.Singleline);
            Assert.IsTrue(enemies.Success, "EnemyPictures says in another way which pictures it takes");
            return files.Where(f => IsInTheApp(f) && !f.StartsWith(places.Groups[1].Value, StringComparison.Ordinal) && !f.StartsWith(enemies.Groups[1].Value, StringComparison.Ordinal) && !f.StartsWith(painted.Groups[1].Value, StringComparison.Ordinal) && !UnitFolder.IsDrawings(f) && !UnitFolder.IsAtlas(f) && !UnitFolder.IsShowcase(f) && !f.Contains(look.Groups[1].Value)).ToArray();

            static string Source(string file) => File.ReadAllText(Path.Combine(DrawnUnits.Project, file));
        }

        /// <summary>A PNG that every build takes along. Unity passes over folders with a dot in front or a ~ at the end.</summary>
        private static bool IsInTheApp(string file) => file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && file.Contains("/Resources/")
            && !file.Split('/').Any(part => part[0] == '.' || part.EndsWith("~", StringComparison.Ordinal));

        /// <summary>A painting is packed as an atlas is, or it would take 9 MB and not 1.</summary>
        [Test]
        public void ThePaintingsOfAHeroAreMeantToo()
        {
            const string path = "Assets/Art/Units/u01/Resources/Showcase/u01/showcase_arts_figure.png";
            Assert.IsTrue(File.Exists(Path.Combine(DrawnUnits.Project, path)));
            Assert.IsTrue(UnitFolder.IsShowcase(path));
            Assert.IsFalse(UnitFolder.IsAtlas(path) || UnitFolder.IsDrawings(path));
            Assert.IsNull(UnitFolder.UnitOf(path));
            Assert.IsFalse(UnitFolder.IsShowcase(path.Replace("Resources/", "")));
        }

        [Test]
        public void MemoryBudget()
        {
            // 16 bytes for each block of 6 x 6, and a part of a block counts whole.
            Assert.AreEqual(340L * 340 * 16, ArtMemory.Astc6x6(2040, 2040));
            Assert.AreEqual(2L * 2 * 16, ArtMemory.Astc6x6(7, 12));
            Assert.AreEqual(2L * 2 * 16, ArtMemory.Astc6x6(12, 7));

            // The table of 15.6 untrimmed, 216 frames of 384 x 384, is "about 14 MB": it just fits.
            Assert.AreEqual("14.0 MB", ArtMemory.Text(ArtMemory.UnitLimit));
            Assert.That(ArtMemory.UnitLimit, Is.InRange(216 * ArtMemory.Astc6x6(384, 384), 1.05 * 216 * ArtMemory.Astc6x6(384, 384)));

            var unit = DrawnUnits.Read(DrawnUnits.Unit);
            Assert.AreEqual(ArtMemory.Astc6x6(2028, 1956) + ArtMemory.Astc6x6(2040, 1896) + ArtMemory.Astc6x6(2028, 780), ArtMemory.Bytes(unit));
            Assert.IsNull(ArtMemory.Warning(unit));
            Assert.AreEqual(2 * ArtMemory.Astc6x6(2040, 1620), ArtMemory.Bytes(DrawnUnits.Read(DrawnUnits.Boss)), "all parts together");

            // Seven full atlases are 12.3 MB, eight are 14.1.
            Assert.IsNull(ArtMemory.Warning(WithAtlases(7)));
            Assert.AreEqual("big takes 14.1 MB in ASTC 6x6. The plan is about 14.0 MB for each unit, and 200 MB for a whole battle (15.6)", ArtMemory.Warning(WithAtlases(8)));
            StringAssert.Contains("14.1 MB, TOO MUCH", new LabState(new[] { "big" }, _ => WithAtlases(8)).Words());
        }

        [Test]
        public void AnAtlasOfAnotherSizeIsAFault()
        {
            var atlas = DrawnUnits.Read(DrawnUnits.Boss).Parts[0].Set.Atlases[0];
            Assert.IsNull(atlas.Fault(2040, 1620));
            StringAssert.Contains("atlas_0.png is 1024 x 1620, animation.json says 2040 x 1620", atlas.Fault(1024, 1620));
            StringAssert.Contains("is 2040 x 1024", atlas.Fault(2040, 1024));
        }

        private static Figure WithAtlases(int count) => Figure.Read("big", null, _ => "{\"fps\":24,\"pivot\":[1,1],\"frame_size\":[2,2],\"atlases\":["
            + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"file\":\"atlas_" + i + ".png\",\"size\":[2040,2040]}"))
            + "],\"actions\":{\"idle\":{\"frames\":1,\"loop\":true,\"hits\":[],\"effects\":[],\"sprites\":[{\"atlas\":0,\"rect\":[0,0,1,1],\"offset\":[0,0]}]}}}");

        private string[] Names() => UnitFolder.All(_root).Select(u => u.Name).ToArray();

        private Figure Read(string name) => UnitFolder.All(_root).Single(u => u.Name == name).Read();
    }
}
