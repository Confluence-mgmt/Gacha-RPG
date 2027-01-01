using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Menu;
using Game.Sim;
using Game.UiKit;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-230: the four cards, whose frame is the Arts gauge, and the twelve items under them. Which picture is where: pictures.json.</summary>
    public sealed class CardTests
    {
        private const string Folder = "client/Assets/Game/BattleOverlay/";
        private static readonly string[] Around = { "Foot left", "Foot right", "Left", "Right", "Top left", "Top right" };
        private static readonly JObject List = JObject.Parse(File.ReadAllText(Fights.InRepo(Folder + "pictures.json")));

        private static string FileOf(string picture) => Fights.InRepo(Folder + "Resources/Looks/Plain/Pictures/" + picture + ".png");

        /// <summary>The first lines of a PNG say how large it is.</summary>
        private static (int Width, int Height) SizeOf(string picture)
        {
            var head = new byte[24];
            using (var file = File.OpenRead(FileOf(picture))) Assert.AreEqual(24, file.Read(head, 0, 24));
            CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, head.Take(4), picture + " is no picture: git lfs pull");
            return (head[18] << 8 | head[19], head[22] << 8 | head[23]);
        }

        private static JToken Listed(string picture) => List["pictures"]!.Single(p => (string)p["name"]! == picture);

        private static Box Safe(string picture)
        {
            var s = Listed(picture)["safe"]!.Select(v => (float)v).ToArray();
            return new Box(s[0], s[1], s[2], s[3]);
        }

        /// <summary>The finger is still down: in the picture in which the flick counts his card jumps, and a moment later it lies as before (T-258).</summary>
        [Test]
        public void AFlickIsSeenOnTheCardAtOnce()
        {
            var (desk, unit, _, g) = First();
            unit.Gauge.Milli = 300_000;
            desk.Overlay.Draw(.02f);
            Assert.AreEqual(1, g.Scale);
            desk.Overlay.Hands.Flicked(0);
            desk.Overlay.Draw(.016f);
            Assert.Greater(g.Scale, 1.05f);
            for (var i = 0; i < 15; i++) desk.Overlay.Draw(.016f);
            Assert.AreEqual(1, g.Scale);
        }

        private static (Desk Desk, UnitState Unit, CardPanel Card, Group G) First()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            return (desk, desk.Fight.State.Units[0], desk.Overlay.Cards[0], desk.Overlay.Cards[0].Group);
        }

        /// <summary>The rule, the same for all: from right over the hair, as high that the eyes are just over the middle, and never closer than two fifths of the portrait, or it would be too coarse.</summary>
        private static Box Cut(float hair, float middle, float eyes, float shape)
        {
            var top = hair - .01f;
            var high = Math.Max(.4f, (eyes - top) * 2.04f);
            return new Box(Math.Min(1 - high * shape, Math.Max(0, middle - high * shape / 2)), top, high * shape, high);
        }

        [Test]
        public void FacesFillTheCard()
        {
            Assert.AreEqual(10, HeroArt.Painted.Count);
            var place = First().G["/Face"];
            foreach (var hero in HeroArt.Painted)
            {
                var picture = CardPanel.FaceOf(hero);
                Assert.AreEqual("card_" + hero, picture, "his own");
                var (wide, high) = SizeOf(picture);
                Assert.AreEqual(place.Box.Width / place.Box.Height, (float)wide / high, .01f, "it fits its place, so nothing stretches it");
                Assert.GreaterOrEqual(wide, place.Box.Width * 2, "sharp on a large phone");
                // One point for each hero, in shares of his portrait. The cut follows from it: from the top of the hair, the eyes in the upper half, the chin and at most the collar.
                var at = List["heroes"]![hero]!;
                float hair = (float)at["hair"]!, eyes = (float)at["eyes"]![1]!, chin = (float)at["chin"]!;
                var cut = Cut(hair, (float)at["eyes"]![0]!, eyes, (float)wide / high);
                Assert.IsTrue(cut.Y <= hair && cut.Y > hair - .03f, hero + ": from the top of the hair");
                Assert.LessOrEqual((eyes - cut.Y) / cut.Height, .5f, hero + ": the eyes are in the upper half");
                Assert.IsTrue(cut.Bottom >= chin && cut.Bottom < chin + .17f, hero + ": to the chin or the collar, was " + (cut.Bottom - chin));
                Assert.GreaterOrEqual((chin - hair) / cut.Height, .6f, hero + ": the head fills the picture");
                Assert.IsTrue(cut.X >= 0 && cut.Right <= 1.0001f && cut.Y >= 0 && cut.Bottom <= 1, hero + ": all of it is painted");
                CollectionAssert.AreEqual(new[] { cut.X, cut.Y, cut.Width, cut.Height }.Select(v => Math.Round(v, 3)), at["cut"]!.Select(v => Math.Round((double)v, 3)), "Preview~/cards.mjs cuts by the same rule");
            }
            foreach (var other in new[] { "u06", "u11" }) Assert.IsTrue(File.Exists(FileOf(CardPanel.FaceOf(other))), "who is not painted yet has a shadow that fits");
            // And it is all of the card down to the health: nothing but the frame lies round it.
            var card = First().G;
            Assert.IsTrue(place.Box.X - card.Box.X <= 14 && card.Box.Right - place.Box.Right <= 14 && place.Box.Y - card.Box.Y <= 14);
            Assert.GreaterOrEqual(place.Box.Height, card.Box.Height * .55f);
        }

        /// <summary>How much of the way round the frame is laid, in the six pieces of it.</summary>
        private static float Laid(Group g) => Around.Select(n => g["/Gauge/" + n]).Where(m => m.On).Sum(m => Math.Max(m.Box.Width, m.Box.Height));

        [Test]
        public void TheGaugeHasThreeStates()
        {
            var (desk, unit, card, g) = First();
            var all = Around.Select(n => g["/Gauge/" + n]).ToArray();
            void At(float level)
            {
                unit.Gauge.Milli = (int)(level * 100_000);
                desk.Overlay.Draw(0);
            }

            // It is the frame of the card itself, and no bar.
            At(.99f);
            foreach (var m in all)
                Assert.IsTrue(m.Box.X - g.Box.X < 14 && m.Box.Right <= g.Box.X + 14 || g.Box.Right - m.Box.Right < 14 && m.Box.X >= g.Box.Right - 14 || m.Box.Bottom <= g.Box.Y + 14 || m.Box.Y >= g.Box.Bottom - 14, m.Id + " is on the edge");
            Assert.IsFalse(g.Marks.Any(m => m.Id.EndsWith("/Gauge/Fill", StringComparison.Ordinal)));

            // First metal grows round the card from the middle of its foot, and then gold over it.
            var kinds = new List<string>();
            float before = 0;
            for (var i = 0; i < 100; i++)
            {
                At(i / 100f);
                var kind = card.Gauge.Metal;
                if (kinds.Count == 0 || kinds[^1] != kind)
                {
                    kinds.Add(kind);
                    before = 0;
                }
                Assert.GreaterOrEqual(Laid(g), before - 1, "it only grows, " + i);
                before = Laid(g);
                foreach (var m in all.Where(m => m.On)) StringAssert.StartsWith("gauge_" + kind + "_", m.Picture);
                Assert.AreEqual((0, false, false), (card.Level, g["/Word"].On, g["/Gauge/Glow"].On));
                Assert.AreEqual(Laid(g) / 2, all.Where(m => m.On && !m.Id.EndsWith("right", StringComparison.OrdinalIgnoreCase)).Sum(m => Math.Max(m.Box.Width, m.Box.Height)), .1f, "both sides alike");
            }
            CollectionAssert.AreEqual(new[] { "metal", "gold" }, kinds);
            At(.49f);
            var round = Laid(g);
            At(.25f);
            Assert.AreEqual(.5f, Laid(g) / round, .03f, "half of the metal at a quarter");
            Assert.IsFalse(g["/Gauge/Frame"].On);
            At(.6f);
            Assert.AreEqual((true, "gauge_metal"), (g["/Gauge/Frame"].On, g["/Gauge/Frame"].Picture), "the metal stays under the gold");

            // Then it flares: three times another form, another movement and another word.
            var looks = new HashSet<string>();
            var words = new HashSet<string>();
            var moves = new List<float[]>();
            for (var level = 1; level <= 3; level++)
            {
                At(level);
                Assert.AreEqual((level, true, "gauge_" + level), (card.Level, g["/Gauge/Frame"].On, g["/Gauge/Frame"].Picture));
                Assert.AreEqual(desk.Words.Arts[level - 1], g["/Word/Text"].Text);
                Assert.IsTrue(g["/Gauge/Glow"].On);
                Assert.AreEqual(0, Laid(g), "all of it is paid for now");
                looks.Add(g["/Gauge/Frame"].Picture);
                words.Add(g["/Word/Text"].Text);
                var lights = g.Marks.Where(m => m.Id.Contains("/Gauge/Light")).ToArray();
                moves.Add(Enumerable.Range(0, 180).SelectMany(_ =>
                {
                    desk.Overlay.Draw(1f / 30);
                    return lights.Select(l => l.On ? l.Alpha : 0).Append(g["/Gauge/Glow"].Alpha);
                }).ToArray());
                if (level == 3) break;
                At(level + .5f);
                Assert.AreEqual((level, "gauge_" + level), (card.Level, g["/Gauge/Frame"].Picture), "what can be paid stays");
                Assert.AreEqual(.5f, card.Gauge.Share, .01f);
                Assert.Greater(Laid(g), 200, "and the next one grows over it");
                Assert.AreEqual(level == 1 ? "ember" : "crystal", card.Gauge.Metal);
            }
            Assert.AreEqual((3, 3), (looks.Count, words.Count));
            for (var i = 0; i < 3; i++)
            {
                Assert.Greater(moves[i].Max() - moves[i].Min(), .3f, "it moves");
                for (var k = 0; k < i; k++) Assert.Greater(moves[i].Zip(moves[k], (a, b) => Math.Abs(a - b)).Max(), .3f, "another movement");
            }

            // The skill has a bar of its own, small, with its word before it.
            var skill = g["/SkillBar"];
            Assert.IsTrue(skill.Box.Height <= 18 && skill.Box.Right <= g.Box.Right - 12);
            Assert.AreEqual("Skill", g["/Skill"].Text);
            Assert.LessOrEqual(g["/Skill"].Box.X + Desk.Width("Skill", g["/Skill"].Role), skill.Box.X, "beside each other");
            Assert.AreEqual(skill.Box.MiddleY, g["/Skill"].Box.MiddleY, 2);

            // When it can be used a tick says so, and not only the bar.
            Assert.AreEqual((true, true), (card.IsReady, g["/Skill/Ready"].On));
            Assert.AreEqual("progress", g["/SkillBar/Fill"].Tint);
            desk.Fight.Press(new BattleInput(0, 0, 0, InputAction.Skill));
            desk.Rest(1);
            Assert.AreEqual((false, false), (card.IsReady, g["/Skill/Ready"].On));
            for (var level = 0; level < 3; level++) Assert.LessOrEqual(Desk.Width(desk.Words.Arts[level], g["/Word/Text"].Role), g["/Word"].Box.Width - 40, "the word stands on its plate");

            // Who fell burns no more.
            (unit.Health, unit.Alive) = (0, false);
            desk.Overlay.Draw(0);
            Assert.IsFalse(g["/Gauge/Glow"].On || g["/Gauge/Frame"].On || g.Marks.Any(m => m.On && m.Id.Contains("/Gauge/Light")));
        }

        /// <summary>The light on the frame burns as long as the player waits: no place gets brighter twice in a second, and for who wants no flashes it stands still. No mark moves either: that would build the canvas anew.</summary>
        [Test]
        public void TheFrameNeverFlashes([Values(1, 2, 3)] int level, [Values(false, true)] bool isCalm)
        {
            var (desk, unit, _, g) = First();
            if (isCalm) desk.Overlay.Calm = .25f;
            unit.Gauge.Milli = level * 100_000;
            for (var i = 0; i < 120; i++) desk.Overlay.Draw(1f / 60); // the flare of the first moment asked for itself
            var lights = g.Marks.Where(m => m.On && (m.Id.Contains("/Gauge/Light") || m.Id.EndsWith("/Gauge/Glow", StringComparison.Ordinal))).ToArray();
            Assert.Greater(lights.Length, 0);
            var at = lights.Select(m => m.Box).ToArray();
            var last = lights.Select(m => m.Alpha).ToArray();
            var isRising = new bool[lights.Length];
            var rises = new int[lights.Length];
            for (var i = 0; i < 600; i++)
            {
                desk.Overlay.Draw(1f / 60);
                CollectionAssert.AreEqual(at, lights.Select(m => m.Box));
                for (var k = 0; k < lights.Length; k++)
                {
                    var rising = lights[k].Alpha > last[k];
                    if (rising && !isRising[k]) rises[k]++;
                    (isRising[k], last[k]) = (rising || isRising[k] && lights[k].Alpha == last[k], lights[k].Alpha);
                }
            }
            Assert.LessOrEqual(rises.Max(), isCalm ? 0 : 10);
            if (!isCalm) Assert.Greater(rises.Max(), 1);
        }

        /// <summary>When a level is full it flares once, and never when the fight has flashed enough already.</summary>
        [Test]
        public void AFullLevelFlaresOnce()
        {
            var (desk, unit, _, g) = First();
            var seen = 0;
            void For(float seconds)
            {
                for (var t = 0f; t < seconds; t += 1f / 30)
                {
                    desk.Overlay.Draw(1f / 30);
                    if (g["/Flare"].On) seen++;
                }
            }
            unit.Gauge.Milli = 99_000;
            For(1);
            Assert.AreEqual(0, seen);
            unit.Gauge.Milli = 100_000;
            For(2);
            Assert.That(seen, Is.InRange(8, 24));
            seen = 0;
            For(3);
            Assert.AreEqual(0, seen);
            while (desk.Fight.Flashes.Ask()) { }
            unit.Gauge.Milli = 200_000;
            For(.2f);
            Assert.AreEqual(0, seen, "the light of the fight comes first");
        }

        [Test]
        public void ItemButtonsShowTheItem()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var seen = new HashSet<string>();
            for (var i = 0; i < desk.Overlay.Items.Count; i++)
            {
                if (desk.Overlay.Items[i] is not { } item) continue;
                Group ready = desk.Group("Item " + (i + 1)), waits = desk.Group("Item " + (i + 1) + " waits");
                seen.Add(item.Facts.Picture);
                foreach (var g in new[] { ready, waits })
                {
                    Mark picture = g["/Item"], name = g["/Name"], target = g["/Target"];
                    Assert.AreEqual(item.Facts.Picture + "_cut", picture.Picture, "itself, and no sign of its kind");
                    // Large at the right, and cut there by the edge of the plate.
                    Assert.IsTrue(picture.Box.Right >= g.Box.Right - 8 && picture.Box.Y <= g.Box.Y + 8 && picture.Box.Bottom >= g.Box.Bottom - 8);
                    var safe = Safe(picture.Picture);
                    var (wide, high) = SizeOf(picture.Picture);
                    Assert.AreEqual(picture.Box.Width / picture.Box.Height, (float)wide / high, .01f);
                    Assert.Greater(safe.X, wide * .3f, "at the right");
                    Assert.Greater(safe.Height, high * .8f, "large");
                    // Its name lies over it, whole, and its target at the top left.
                    var order = g.Marks.ToList();
                    Assert.Less(order.IndexOf(picture), order.IndexOf(name));
                    Assert.IsTrue(name.Box.Y > g.Box.MiddleY && name.Box.X >= g.Box.X && name.Box.Right <= g.Box.Right);
                    Assert.LessOrEqual(Desk.Width(name.Text, name.Role), name.Box.Width);
                    Assert.IsTrue(target.Box.X - g.Box.X < 14 && target.Box.Y - g.Box.Y < 14, "the target at the top left");
                    Assert.AreEqual("icon_target_" + item.Facts.Reach, target.Picture);
                }
                Assert.AreEqual(("item-" + item.Facts.Kind, ""), (ready[""].Picture, ready["/Item"].Tint), "in color when it can be used");
                Assert.AreEqual("card-waiting", waits[""].Picture, "dark when not");
                Assert.AreEqual("off", waits["/Item"].Tint);
                Assert.IsTrue(waits["/Wait"].Box.Width > 150 && waits["/Seconds"].Box.Bottom <= waits["/Name"].Box.Y + 8);
                Assert.IsFalse(ready.Marks.Any(m => m.Id.Contains("/Wait")));
            }
            Assert.GreaterOrEqual(seen.Count, 4);
        }

        /// <summary>Whoever comes with a full gauge, as in a fight that goes on, has it from the first picture on: nothing flares for it.</summary>
        [Test]
        public void NothingFlaresAtTheStart([Values(1, 2, 3)] int level)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto), isFitted: false);
            foreach (var unit in desk.Fight.State.Units.Take(4)) unit.Gauge.Milli = level * 100_000;
            desk.Fit();
            for (var i = 0; i < 30; i++)
            {
                desk.Overlay.Draw(1f / 30);
                foreach (var card in desk.Overlay.Cards) Assert.AreEqual((level, false), (card.Level, card.Group["/Flare"].On));
            }
        }

        /// <summary>Whoever fell has nothing that grows, whatever his gauge says.</summary>
        [Test]
        public void NothingGrowsOnWhoFell([Values(20_000, 70_000, 150_000, 300_000)] int milli)
        {
            var (desk, unit, _, g) = First();
            (unit.Health, unit.Alive, unit.Gauge.Milli) = (0, false, milli);
            desk.Overlay.Draw(0);
            Assert.AreEqual(0, Laid(g));
            Assert.IsFalse(g.Marks.Any(m => m.On && m.Id.Contains("/Gauge/")), "only the empty frame is left");
        }

        /// <summary>The gems stand at both ends of what grows, each as far from the middle as the other, and nowhere else.</summary>
        [Test]
        public void TheGemsStandAtTheEnds()
        {
            var (desk, unit, _, g) = First();
            Mark left = g["/Gauge/Tip left"], right = g["/Gauge/Tip right"];
            for (var i = 1; i < 100; i++)
            {
                unit.Gauge.Milli = i * 1_000;
                desk.Overlay.Draw(0);
                if (i % 50 < 2) continue; // it has hardly begun
                Assert.IsTrue(left.On && right.On, "at " + i);
                Assert.AreEqual(2 * g.Box.MiddleX, left.Box.MiddleX + right.Box.MiddleX, .01f, "at " + i);
                Assert.AreEqual(left.Box.MiddleY, right.Box.MiddleY, .01f, "at " + i);
                foreach (var (gem, side) in new[] { (left, "left"), (right, "right") })
                {
                    // The last piece that is laid on this side: the gem is at the end of it that is further on.
                    var last = new[] { "Top " + side, side == "left" ? "Left" : "Right", "Foot " + side }.Select(n => g["/Gauge/" + n]).First(m => m.On);
                    var isSide = last.Id.EndsWith("/Left", StringComparison.Ordinal) || last.Id.EndsWith("/Right", StringComparison.Ordinal);
                    var isLeftEnd = side == "left" == last.Id.Contains("Foot");
                    var end = isSide ? (X: last.Box.MiddleX, last.Box.Y) : (X: isLeftEnd ? last.Box.X : last.Box.Right, Y: last.Box.MiddleY);
                    Assert.AreEqual(end.X, gem.Box.MiddleX, .6f, side + " at " + i);
                    Assert.AreEqual(end.Y, gem.Box.MiddleY, .6f, side + " at " + i);
                }
            }
        }

        /// <summary>What an ailment forbids looks forbidden: no tick on a sealed skill, and an item that is ready but cursed is dark.</summary>
        [Test]
        public void WhatIsForbiddenLooksSo()
        {
            var (desk, unit, card, g) = First();
            void Ails(StatusKind kind) => desk.Give(unit, unit, new EffectConfig { Kind = EffectKind.Ailment, StatusKind = kind, Level = 1, DurationTicks = 600 });
            desk.Overlay.Draw(0);
            Assert.AreEqual((true, true, 0f), (g["/Skill/Ready"].On, desk.Overlay.Items[0]!.IsReady, desk.Group("Item 1").Dark));
            Ails(StatusKind.Seal);
            desk.Overlay.Draw(0);
            Assert.AreEqual((false, false), (card.IsReady, g["/Skill/Ready"].On));
            Assert.AreEqual((true, 1f), (g["/SkillBar/Fill"].On, g["/SkillBar/Fill"].Box.Width / g["/SkillBar/Fill"].Drawn.Width), "it is charged all the same");
            Ails(StatusKind.Curse);
            desk.Overlay.Draw(0);
            Assert.IsFalse(desk.Overlay.Items[0]!.IsReady);
            Assert.IsTrue(desk.Group("Item 1").On && !desk.Group("Item 1 waits").On, "it waits for nothing");
            Assert.Greater(desk.Group("Item 1").Dark, .4f);
            Assert.AreEqual(0, desk.Group("Item 2").Dark, "his only");
        }

        /// <summary>Each level glows in a color of its own, around the frame, behind its word and in what flares.</summary>
        [Test]
        public void EachLevelGlowsInItsOwnColor()
        {
            var (desk, unit, _, g) = First();
            var colors = new List<string[]>();
            for (var level = 1; level <= 3; level++)
            {
                unit.Gauge.Milli = level * 100_000 - 1_000;
                desk.Overlay.Draw(2);
                unit.Gauge.Milli = level * 100_000;
                for (var i = 0; i < 90; i++) desk.Overlay.Draw(1f / 30); // the flash guard counts in the time of the fight, but a tint is set all the same
                colors.Add(new[] { "/Gauge/Glow", "/Blaze", "/Flare" }.Select(n => Desk.Look.Color(g[n].Tint).Hex).ToArray());
            }
            for (var i = 0; i < 3; i++) Assert.AreEqual(3, colors.Select(c => c[i]).Distinct().Count(), "glow, blaze, flare: " + i);
        }

        /// <summary>What a finger carries is the thing that it took, whole.</summary>
        [Test]
        public void TheFingerCarriesTheThingItself()
        {
            var seen = new HashSet<string>();
            for (var i = 0; i < 12; i++)
            {
                var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
                var from = desk.BoxOf("Item " + (i + 1));
                desk.Overlay.Gestures.Down(1, from.MiddleX, from.MiddleY);
                desk.Overlay.Gestures.Move(1, from.MiddleX + 60, from.MiddleY - 200);
                desk.Overlay.Draw(.1f);
                if (!desk.Group("Hand").On) continue; // it is for himself or for everybody
                var picture = desk.Group("Hand")[""].Picture;
                Assert.AreEqual(desk.Overlay.Items[i]!.Facts.Picture, picture);
                Assert.IsTrue(File.Exists(FileOf(picture)));
                seen.Add(picture);
            }
            Assert.Greater(seen.Count, 1, "one alone would not show whose it is");
        }

        /// <summary>
        /// What only Unity does and nobody sees here. That the letters lean and the pieces lie together is also asked in play mode: OverlaySceneTests.
        /// </summary>
        [Test]
        public void UnityLeansTheLettersAndPacksThePictures()
        {
            string Source(string file) => File.ReadAllText(Fights.InRepo("client/Assets/Game/" + file));
            StringAssert.Contains("if (role.Slant) text.fontStyle = FontStyles.Italic;", Source("UiKit/KitArt.cs"));
            StringAssert.Contains("_art.Together(GaugeFrame.Pieces);", Source("BattleOverlay/OverlayScreen.cs"));
            StringAssert.Contains("else _art?.Returned();", Source("BattleOverlay/OverlayScreen.cs"));
            StringAssert.Contains("_art!.Pass();", Source("BattleOverlay/OverlayScreen.cs"));
            var read = System.Text.RegularExpressions.Regex.Match(Source("UiKit/Editor/LookPictures.cs"), "isReadable = [^;]*IsMatch\\(assetPath, \"([^\"]+)\"\\);");
            Assert.IsTrue(read.Success);
            var readable = new System.Text.RegularExpressions.Regex(read.Groups[1].Value.Replace("\\\\", "\\"));
            // Nobody draws a hundred kilobytes for nothing: what is large is packed on phones, six pixels by six in 16 bytes. The rest has to stay as it is, or it cannot be copied.
            var rule = System.Text.RegularExpressions.Regex.Match(Source("UiKit/Editor/LookPictures.cs"), "IsMatch\\(assetPath, \"([^\"]+)\"\\)\\) Pack\\(importer\\);");
            Assert.IsTrue(rule.Success);
            var packed = new System.Text.RegularExpressions.Regex(rule.Groups[1].Value.Replace("\\\\", "\\"));
            long bytes = 0, plain = 0;
            foreach (var picture in List["pictures"]!)
            {
                var (name, wide, high) = ((string)picture["name"]!, (int)picture["size"]![0]!, (int)picture["size"]![1]!);
                // Of T-221: no rule of the kit packs them, so they are small.
                if (name.StartsWith("ball_", StringComparison.Ordinal) || name.StartsWith("victory_", StringComparison.Ordinal)) plain += wide * high * 4L;
                if (new[] { "chain_", "ball_", "victory_" }.Any(n => name.StartsWith(n, StringComparison.Ordinal))) continue;
                var isPacked = packed.IsMatch("Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/" + name + ".png");
                Assert.AreEqual(!GaugeFrame.Pieces.Contains(name), isPacked, name);
                Assert.AreEqual(!isPacked, readable.IsMatch("Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/" + name + ".png"), name + " is copied, so it has to be read, and nothing else: that takes its memory twice");
                bytes += isPacked ? (wide + 5) / 6 * ((high + 5) / 6) * 16L : wide * high * 4L;
            }
            Assert.Less(bytes, 3_000_000);
            Assert.IsTrue(plain > 0 && plain < 1_300_000, plain.ToString());
            Assert.IsFalse(packed.IsMatch("Assets/Art/UiKit/Resources/Looks/Plain/Pictures/card_ready.png"), "those of the kit are sharp");
            CollectionAssert.IsSubsetOf(GaugeFrame.Pieces, List["pictures"]!.Select(p => (string)p["name"]!));
            Assert.IsFalse(GaugeFrame.Pieces.Any(p => Desk.Look.Slice(p) > 0), "a sheet knows no slices");
        }

        /// <summary>Whatever the config lets somebody wear has a picture. A worn or polished one is the same thing.</summary>
        [Test]
        public void EveryItemHasItsPicture()
        {
            var words = new FightWords(Fights.Texts(), Fights.Config);
            var pictures = new HashSet<string>();
            foreach (var item in Fights.Config.Tables.EquipmentTable.All)
            {
                var picture = FightWords.PictureOf(item.Id);
                Assert.IsTrue(File.Exists(FileOf(picture)) && File.Exists(FileOf(picture + "_cut")), item.Id + " needs " + picture);
                pictures.Add(picture);
            }
            Assert.AreEqual(Fights.Config.Tables.EquipmentTable.All.Count(e => !e.Id.Contains("worn_") && !e.Id.Contains("polished_")), pictures.Count, "each thing its own");
        }

        /// <summary>Whoever looks for the small pieces right after the start finds none, in Unity too: OverlaySceneTests waits for this moment.</summary>
        [Test]
        public void TheFightBeginsWithoutAPieceOfTheGauge()
        {
            var desk = new Desk(OverlayPictures.Order(Fights.Config).Start(Fights.Config));
            desk.Overlay.Draw(0);
            CollectionAssert.IsEmpty(OverlayPictures.Lit(desk.Overlay).Select(m => m.Id));
            var seconds = 0f;
            for (; OverlayPictures.Lit(desk.Overlay).Length == 0 && seconds < 60; seconds += 1f / 30)
            {
                desk.Fight.Pass(1f / 30);
                desk.Overlay.Draw(1f / 30);
            }
            TestContext.Out.WriteLine($"the first piece after {seconds:F1} s, tick {desk.Fight.State.Tick}: {string.Join(", ", OverlayPictures.Lit(desk.Overlay).Select(m => m.Id + " " + m.Picture))}");
            Assert.That(seconds, Is.GreaterThan(1f).And.LessThan(60f));
        }

        [Test]
        public void HealthLeansAndTheSignsStandOverTheFoot()
        {
            var (_, _, _, g) = First();
            var health = g["/Health"];
            Assert.IsTrue(Desk.Look.Role(health.Role).Slant, "in italics");
            Assert.IsFalse(Desk.Look.Role(g["/Skill"].Role).Slant);
            Assert.LessOrEqual(Desk.Width("99,999", health.Role), health.Box.Width);
            Assert.IsTrue(health.Box.Y >= g["/Face"].Box.Bottom - 6 && health.Box.Bottom <= g["/HealthBar"].Box.Y + 8 && g["/HealthBar"].Box.Bottom <= g["/SkillBar"].Box.Y);
            for (var i = 1; i <= 5; i++) Assert.Greater(g["/Sign " + i].Box.MiddleY, g["/Face"].Box.MiddleY, "over the foot of the picture");
        }

        /// <summary>For the person who will draw them: each picture is a file of its own, and one list says its name, its size and where what matters may lie (T-233).</summary>
        [Test]
        public void EveryPictureHasANameASizeAndASafeArea()
        {
            var listed = List["pictures"]!.Select(p => (string)p["name"]!).ToArray();
            var files = Directory.GetFiles(Path.GetDirectoryName(FileOf("x"))!, "*.png").Select(f => Path.GetFileNameWithoutExtension(f)!).ToArray();
            CollectionAssert.AreEquivalent(files, listed);
            foreach (var name in listed)
            {
                var size = Listed(name)["size"]!.Select(v => (int)v).ToArray();
                Assert.AreEqual((size[0], size[1]), SizeOf(name), name);
                Assert.IsTrue(new Box(0, 0, size[0], size[1]).Holds(Safe(name).X, Safe(name).Y) && Safe(name).Right <= size[0] && Safe(name).Bottom <= size[1] && Safe(name).Width > 0 && Safe(name).Height > 0, name);
                Assert.IsNotEmpty((string)Listed(name)["what"]!, name);
            }
        }
    }
}
