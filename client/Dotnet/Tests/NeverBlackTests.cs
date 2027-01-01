using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Impact.Tests;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using Element = Game.UiKit.Element;
using Glass = Game.UiKit.Glass;

namespace Game.Client.Tests
{
    /// <summary>T-266, 6: 2.2 s of black after "Send", and 2 s of black with a name on it before each fight. Never more than .3 s without anything that lives.</summary>
    public sealed class NeverBlackTests
    {
        private const float Longest = .3f;

        private static Dictionary<string, string> Pictures() => Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets"), "*.png", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/")).GroupBy(f => Path.GetFileNameWithoutExtension(f)).ToDictionary(g => g.Key, g => g.First());

        /// <summary>A large picture that moves so much that it is seen, in every stretch of .3 s from the very first picture on.</summary>
        private static void Lives(Func<float, Element[]> at, string what)
        {
            for (var t = 0f; t < 12; t += .1f)
            {
                var (now, then) = (at(t), at(t + Longest));
                CollectionAssert.AreEqual(now.Select(e => e.Id), then.Select(e => e.Id), what + ": the same parts, so that they can be changed and nothing is built anew");
                var moved = now.Zip(then, (a, b) => (A: a, B: b)).Any(p => p.A.Part == "art" && p.A.Numbers[2] > 200
                    && (Enumerable.Range(0, 4).Any(i => Math.Abs(p.A.Numbers[i] - p.B.Numbers[i]) > .5f) || Math.Abs(p.A.Turn - p.B.Turn) > .5f));
                Assert.IsTrue(moved, $"{what}: nothing moves from {t:0.0} to {t + Longest:0.0} s");
            }
        }

        private static void Covers(Element place, Glass glass, string what)
        {
            var layout = new ScreenLayout("one", new[] { place });
            var box = new Placing(glass, layout).Rect(place);
            Assert.IsTrue(box.X <= 0 && box.Y <= 0 && box.Right >= glass.Width && box.Bottom >= glass.Height, $"{what}: {box} leaves black on {glass.Width} x {glass.Height}");
        }

        [Test]
        public void TheCardBeforeAFightLives()
        {
            var (config, words, pictures) = (PaperMenu.Config, PaperMenu.Words, Pictures());
            var seen = new HashSet<string>();
            foreach (var stage in config.Tables.StageTable.All.Select(s => s.Id).Append(Game.Sim.FromConfig.ArenaSetup.StageId))
            {
                Element[] At(float t) => StageCard.All(config, words, stage, t, false).ToArray();
                Lives(At, stage);
                foreach (var (_, glass) in PaperMenu.Glasses)
                    for (var t = 0f; t < 22; t += .5f)
                        Covers(At(t).Single(e => e.Id == "Place"), glass, $"{stage} at {t} s");
                if (stage != Game.Sim.FromConfig.ArenaSetup.StageId) Assert.IsNotEmpty(StageCard.FoesOf(config, stage), stage + ": nobody waits there");
                foreach (var e in At(0).Where(e => e.Part == "art" && e.Art != "line")) seen.Add(e.Art!);
                // The words are there soon, whole and on the glass, and a finger anywhere goes on.
                var card = At(.8f);
                var name = card.Single(e => e.Id == "Name");
                Assert.AreEqual(60, name.Numbers[0], 1, stage);
                Assert.AreEqual(words.Text("battle.card_tap"), card.Single(e => e.Id == "Tap").Text);
                Assert.IsTrue(card.Where(e => e.Part == "star-row").All(e => e.Count == e.Max || e.Max > 7), stage);
                var hit = card.Single(e => e.Id == StageCard.Anywhere).HitNumbers!;
                Assert.IsTrue(hit[0] <= -180 && hit[1] <= 0 && hit[0] + hit[2] >= 1260 && hit[1] + hit[3] >= 2340, stage);
            }
            Assert.AreEqual(7, seen.Count, "two places and five who wait there: " + string.Join(", ", seen));
            foreach (var picture in seen) Assert.IsTrue(pictures.ContainsKey(picture), picture);
        }

        /// <summary>The sizes that the card knows are those of its pictures: nobody is stretched, and the giant is no dog.</summary>
        [Test]
        public void NobodyIsStretched()
        {
            var pictures = Pictures();
            foreach (var stage in new[] { "s1_1", "s1_3", "s1_10", "s2_1", "fire_giant_advanced" })
                foreach (var e in StageCard.All(PaperMenu.Config, PaperMenu.Words, stage, 0, true).Where(e => e.Art?.StartsWith("card_", StringComparison.Ordinal) == true))
                {
                    var image = PaintedGlass.Image.OfFile(pictures[e.Art!]);
                    Assert.AreEqual(image.Wide / (float)image.High, e.Numbers[2] / e.Numbers[3], .01f, e.Art);
                }
            CollectionAssert.AreEqual(new[] { "card_foe_giant" }, StageCard.FoesOf(PaperMenu.Config, "fire_giant_advanced"));
            CollectionAssert.AreEqual(new[] { "card_foe_hound", "card_foe_shield", "card_foe_mage" }, StageCard.FoesOf(PaperMenu.Config, "s1_1"));
        }

        [Test]
        public void TheWayToHomeLives([Values(false, true)] bool isStill)
        {
            Lives(t => BridgeLayout.Moving(t * 1000, isStill).ToArray(), "the bridge");
            var layout = BridgeLayout.Make();
            Assert.IsTrue(layout.Elements.All(e => e.Held), "there with the first picture, and not out of the black");
            CollectionAssert.IsSubsetOf(BridgeLayout.Moving(0, isStill).Select(e => e.Id), layout.Elements.Select(e => e.Id));
            var pictures = Pictures();
            foreach (var e in layout.Elements) Assert.IsTrue(pictures.ContainsKey(e.Art!), e.Art);
            var ground = layout.Elements[0];
            Assert.IsTrue(ground.At == "fill" && ground.Form == "cover");
        }

        /// <summary>What only Unity runs: each scene that waits for something has its bridge or its card up before it waits, and no black lies between the card and the field.</summary>
        [Test]
        public void TheScenesShowItBeforeTheyWait()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game", file));
            void InOrder(string file, params string[] words)
            {
                var (text, at) = (Read(file), 0);
                foreach (var word in words)
                {
                    var next = text.IndexOf(word, at, StringComparison.Ordinal);
                    Assert.GreaterOrEqual(next, 0, $"{file}: '{word}' does not come after what it has to follow");
                    at = next;
                }
            }
            InOrder("Boot/StartScreen.cs", "void Begin(", "Bridge.Open(", "await Words.LoadAsync()");
            InOrder("Menu/MenuRoot.cs", "void Begin(", "Bridge.Open(", "await config");
            InOrder("Menu/MenuFeature.cs", "SceneNames.Boot) _ = GameConfigText.LoadAsync()");
            InOrder("BattleView/BattleScreen.cs", "KitScreen.Open(frame, StageCard.Make(config, texts, stage, 0)", "_card.Tapped +=", "await Task.Run", "TakeTheCard()");
            StringAssert.Contains("new StageBlack(true)", Read("BattleView/PlacePainter.cs"));
            Assert.AreEqual(0, new StageBlack(true).At(0, false));
        }

        [Test]
        public void Pieces()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                var all = new List<(string, ScreenLayout)> { ("Bridge", BridgeLayout.Make()) };
                foreach (var stage in new[] { "fire_giant_advanced", "s1_1", "s1_3", "s2_1" })
                    foreach (var t in new[] { .2f, .5f, 1.5f }) all.Add(($"Card-{stage}-{t * 10:00}", StageCard.Make(PaperMenu.Config, PaperMenu.Words, stage, t)));
                foreach (var (page, layout) in all)
                    PreviewFile.Write(Path.Combine(PaperMenu.Repo, "client/Build"), page, name, Composer.Pieces(layout, new Placing(glass, layout), KitFiles.Plain()).ToArray(), KitFiles.Plain(), glass);
            }
        }
    }
}
