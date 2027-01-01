using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Comfort;
using Game.Effects;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>Nothing of a fight is compiled or loaded for the first time in the middle of it (T-243). Read from the files, for only a phone shows the stutter itself.</summary>
    public sealed class WarmUpTests
    {
        private static readonly string Assets = Path.Combine(ClientFolder.Path, "Assets");

        /// <summary>The assemblies that draw in the Battle scene. A new one that brings a shader is found by TheFoldersAreAll.</summary>
        private static readonly string[] Fight = { "BattleView", "BattleOverlay", "Impact", "Effects", "Motion", "FramePlayer" };

        [Test]
        public void NothingIsMissing()
        {
            var asked = Fight.SelectMany(f => Code(Path.Combine(Assets, "Game", f))).SelectMany(f => Shaders(File.ReadAllText(f))).Distinct().ToArray();
            Assert.Greater(asked.Length, 4, "it reads the code");
            var listed = WarmUpList.All.Select(w => w.Shader).ToArray();
            Assert.IsEmpty(asked.Except(listed), "a fight draws with these, and Comfort/Logic/WarmUpList.cs does not warm them up");
            // Those that come without a line of code: what uGUI draws with, and the letters.
            CollectionAssert.IsSubsetOf(new[] { "UI/Default", WarmUpList.Letters }, listed);

            // And each way in which one is made ready: a shader that turns a word on has another program.
            foreach (var one in WarmUpList.All)
            {
                var file = FileOf(one.Shader);
                if (file == null) continue; // Unity's own
                var words = Regex.Matches(File.ReadAllText(file), @"#pragma\s+(?:multi_compile|shader_feature)\w*[ \t]+([^\r\n]*)").SelectMany(m => m.Groups[1].Value.Split(' ', '\t')).Where(w => w.Trim('_') != "").ToArray();
                CollectionAssert.IsSubsetOf(one.Words, words, one.Shader + " does not know these words");
            }
            var turnedOn = Code(Path.Combine(Assets, "Game")).SelectMany(f => Regex.Matches(File.ReadAllText(f), @"EnableKeyword\(""(\w+)""\)").Select(m => m.Groups[1].Value)).Distinct().ToArray();
            Assert.IsNotEmpty(turnedOn);
            CollectionAssert.IsSubsetOf(turnedOn, WarmUpList.All.SelectMany(w => w.Words), "somebody turns these on, and no entry has them");
        }

        [TestCase("new Material(Resources.Load<Shader>(\"Ice\"))", "Ice")]
        [TestCase("Shader.Find(\"Game/Ice\")", "Game/Ice")]
        [TestCase("Resources.Load<Texture2D>(\"Ice\")", null)]
        public void ANewShaderIsSeen(string code, string? name)
        {
            Assert.AreEqual(name == null ? Array.Empty<string>() : new[] { name }, Shaders(code));
            if (name != null) CollectionAssert.DoesNotContain(WarmUpList.All.Select(w => w.Shader), name);
        }

        /// <summary>A name that is put together, or kept elsewhere, would pass NothingIsMissing without a word.</summary>
        [Test]
        public void EveryShaderIsAskedForByItsName()
        {
            foreach (var file in Fight.SelectMany(f => Code(Path.Combine(Assets, "Game", f))))
            {
                var code = File.ReadAllText(file);
                Assert.AreEqual(Regex.Matches(code, @"Shader\.Find\(|<Shader>\(").Count, Shaders(code).Length, file + ": write the name of the shader into the call");
            }
        }

        /// <summary>Each shader file of ours is warmed up or belongs to no fight.</summary>
        [Test]
        public void TheFoldersAreAll()
        {
            var files = Directory.GetFiles(Assets, "*.shader", SearchOption.AllDirectories).Where(f => !f.Contains("/Plugins/")).ToArray();
            Assert.Greater(files.Length, 4);
            foreach (var file in files) Assert.IsTrue(WarmUpList.All.Any(w => FileOf(w.Shader) == file), file + " is in no entry of WarmUpList");
            Assert.IsEmpty(Directory.GetFiles(Assets, "*.shadergraph", SearchOption.AllDirectories), "this test cannot read them");
        }

        /// <summary>The graphics card makes its program for one layout of corners. Another one here would warm up something that nobody draws.</summary>
        [Test]
        public void TheCornersAreThoseOfTheEffects()
        {
            static string[] Of(string file) => Regex.Matches(ClientFolder.Read(file), @"new VertexAttributeDescriptor\([^)]*\)").Select(m => m.Value).ToArray();
            var real = Of("Assets/Game/Effects/EffectPainter.cs");
            Assert.AreEqual(4, real.Length);
            Assert.AreEqual(real, Of("Assets/Game/Comfort/InFight/WarmUp.cs"));
        }

        /// <summary>The painted pictures are the largest thing that a fight would load in its first moment.</summary>
        [Test]
        public void ThePaintedEffectsAreLoadedBefore()
        {
            var folder = Path.Combine(Assets, "Art/Effects/Resources");
            var pictures = Directory.GetFiles(Path.Combine(folder, "PaintedEffects"), "*.png", SearchOption.AllDirectories)
                .Select(f => Path.ChangeExtension(Path.GetRelativePath(folder, f), null)!.Replace('\\', '/')).ToArray();
            Assert.IsNotEmpty(pictures);
            Assert.That(WarmUpList.Pictures, Is.EquivalentTo(pictures));
            Assert.That(WarmUpList.Pictures, Has.All.StartsWith(PaintedBook.Folder + PaintedBook.FileName));
        }

        /// <summary>
        /// Nothing of it may be seen, also in a raid, where the card goes early: clear, and far under a pixel. And it has to be drawn all the same: uGUI leaves out what is clear
        /// unless it is told not to. In Unity: ComfortInUnityTests.TheWarmUpIsDrawnAndNotSeen.
        /// </summary>
        [Test]
        public void ItIsDrawnAndNotSeen()
        {
            var code = ClientFolder.Read("Assets/Game/Comfort/InFight/WarmUp.cs");
            var tiny = float.Parse(Regex.Match(code, @"const float Tiny = ([.\d]+)f;").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(tiny, Is.GreaterThan(0).And.LessThanOrEqualTo(.001f), "a unit of the camera is 100 of the canvas");
            string Of(string method) => Regex.Match(code, @"\n        private (?:static )?\w+ " + method + @"\(.*?\n        }\n", RegexOptions.Singleline).Value;
            StringAssert.Contains("child.transform.localScale = Vector3.one * Tiny;", Of("Child"));
            StringAssert.Contains("Child(\"Sprite\")", Of("PutSprite"));
            StringAssert.Contains("drawn.color = Color.clear;", Of("PutSprite"));
            StringAssert.Contains("Child(\"Effect\")", Of("PutEffect"));
            Assert.IsEmpty(Regex.Matches(Of("PutEffect"), @"\.(Tint|Where|Painted)\b"), "no light, no cover");
            StringAssert.Contains("image.rectTransform.sizeDelta = Vector2.one * Tiny;", Of("PutImage"));
            StringAssert.Contains("image.color = Color.clear;", Of("PutImage"));
            StringAssert.Contains("image.canvasRenderer.cullTransparentMesh = false;", Of("PutImage"));
            Assert.AreEqual(1, Regex.Matches(code, "cullTransparentMesh").Count);
            Assert.AreEqual(2, Regex.Matches(code, @"\.color = ").Count);
            Assert.AreEqual(1, Regex.Matches(code, "localScale").Count);
        }

        private static string[] Shaders(string code) =>
            Regex.Matches(code, @"(?:Shader\.Find|Resources\.Load<Shader>)\(""([^""]+)""\)").Select(m => m.Groups[1].Value).ToArray();

        private static string[] Code(string folder) => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Where(f => !f.Split('/').Any(p => p is "Tests" or "Editor" or "ArtLab" or "InFight")).ToArray();

        /// <summary>By its place under Resources. Null: it comes with Unity.</summary>
        private static string? FileOf(string shader) => Directory.GetFiles(Assets, "*.shader", SearchOption.AllDirectories).SingleOrDefault(f => f.EndsWith("/Resources/" + shader + ".shader", StringComparison.Ordinal));
    }
}
