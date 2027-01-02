using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>The cut-ins of all ten heroes (T-217): each from the hero's own painting, in the color of the element, with three clear steps.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class HeroCutInTests
    {
        private static readonly ActionSlot[] Levels = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };

        /// <summary>All ten have all three. Kaeda's are three paintings of her own (T-263).</summary>
        [Test]
        public void EveryHeroHasACutIn([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit)
        {
            var book = Paintings.Of(unit);
            foreach (var level in Levels) Assert.IsNotNull(book.Of(level), $"{unit} {level}");
            var record = JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, $"client/Assets/Art/Units/{unit}/asset.json")));
            Assert.IsNotNull(record["showcases"], "law 8: where it comes from");
            foreach (var file in book.Files) StringAssert.Contains(file, record["showcases"]!["where"]!.ToString());
            if (unit == "u01") return;
            // From the very picture that the menus show, so that nobody wears another one's.
            var heroes = JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Heroes/asset.json")))["heroes"]!;
            StringAssert.Contains((string)heroes[unit]!["from"]!, record["showcases"]!["sources"]!.ToString());
        }

        /// <summary>A unit of the config without a painting is known here by name, so that a new hero is not forgotten.</summary>
        [Test]
        public void WhoHasNone() => CollectionAssert.AreEquivalent(new[] { "u06" }, Fights.Config.Tables.UnitTable.All.Select(u => u.Id).Except(Paintings.Heroes));

        // ---- What one sees

        private static Element ElementOf(string unit) => (Element)Enum.Parse(typeof(Element), Fights.Config.Tables.UnitTable.All.First(u => u.Id == unit).Element.ToString());

        private static CutInReel Reel(string unit, ActionSlot level, FieldLayout layout) => new CutInReel(Paintings.Of(unit), ElementOf(unit), level, Fights.Config.Impact!, Fights.Config.Combat.CutIn, layout);

        private static FieldLayout LayoutOf(int phone) => Layouts.Value[phone];
        private static readonly Lazy<FieldLayout[]> Layouts = new Lazy<FieldLayout[]>(() => Enumerable.Range(0, 3).Select(phone => new SheetStage("u01", phone).Layout).ToArray());

        /// <summary>When the hero stands there in the own colors: after the entry, before the exit.</summary>
        private static IEnumerable<float> Standing(ActionSlot level)
        {
            var steps = Fights.Config.Impact!.CutIns.Of(level);
            for (float ms = Math.Max(steps.ColorMs, steps.NameMs) + 110; ms < Fights.Config.Combat.CutIn.Of(level) - steps.ExitMs; ms += 1000f / 60) yield return ms;
        }

        private static LightBox BoxOf(Piece p) => LightBox.Around(p.X, p.Y, p.Width, p.Height);
        private static bool Meet(LightBox a, LightBox b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

        /// <summary>No band, no word, no line lies over a face, no face leaves the glass, and where a body is cut, the picture or the band is cut too: nobody floats.</summary>
        [Test]
        public void TheFaceIsNeverCovered([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit, [Values(0, 1, 2)] int phone)
        {
            var layout = LayoutOf(phone);
            foreach (var level in Levels)
            {
                if (Paintings.Of(unit).Of(level) is not { } painting) continue;
                var reel = Reel(unit, level, layout);
                foreach (var ms in Standing(level))
                {
                    reel.At(ms);
                    var hero = reel.Over[CutInShow.PaintAt];
                    var what = $"{level} at {ms:0}";
                    Assert.Greater(hero.Alpha, .99f, what);
                    Assert.IsTrue(hero.Shows(out var seen, out _), what);
                    // From the brow to the chin, for these eleven paintings at most a seventh of the painting.
                    float x = hero.X + ((painting.FaceX - .5f) * hero.Width), y = hero.Y + ((painting.FaceY - .5f) * hero.Height), half = hero.Width * .07f;
                    var face = new LightBox(x - half, y - half, x + half, y + half);
                    Assert.IsTrue(face.Left > seen.Left && face.Right < seen.Right && face.Top > seen.Top && face.Bottom < seen.Bottom, what + ": the whole face is in the picture");
                    for (var i = CutInShow.FrameAt; i < CutInShow.Pieces; i++)
                    {
                        // The frame lies round the picture, and the thin line of the band at its foot.
                        if (reel.Over[i].Alpha > 0 && reel.Over[i].Picture != ImpactPicture.Glow) Assert.IsFalse(Meet(BoxOf(reel.Over[i]), face), $"{what}: piece {i}");
                    }
                    Assert.Greater(reel.LevelWord.Y - 20, face.Bottom, what + ": the small word");
                    // One over the whole field ends behind the bar of the name, as somebody behind a parapet: with the legs going on below, the bar cut her (T-264, both judges).
                    var bar = reel.Over[CutInShow.BandAt];
                    if (level != ActionSlot.Arts) Assert.IsTrue(bar.Alpha > .99f && bar.X - (bar.Width / 2) <= seen.Left + 1 && bar.X + (bar.Width / 2) >= seen.Right - 1, what + ": the bar hides the cut");
                    var foot = level == ActionSlot.Arts ? layout.FieldHeight - CutInShow.PanelFoot : bar.Y;
                    Assert.AreEqual(foot, seen.Bottom, 1, what + ": nobody floats");
                    Assert.Greater(hero.Y + (hero.Height / 2), foot - .5f, what);
                    Assert.AreEqual(hero.Width, hero.Height, .01f, "no stretched picture");
                }
            }
        }

        /// <summary>What the hero fights with is in the picture with the face: on the glass, over the bar of the name and over the foot of the band, in every step.</summary>
        [Test]
        public void TheWeaponIsOnTheGlass([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit, [Values(0, 1, 2)] int phone)
        {
            if (unit == "u01") return; // her blade lies on her shoulder, and her picture stays as it was bought
            var layout = LayoutOf(phone);
            var wrong = new List<string>();
            foreach (var level in Levels)
            {
                var sign = Paintings.Of(unit).Of(level)!.Sign!.Value;
                var reel = Reel(unit, level, layout);
                foreach (var ms in Standing(level))
                {
                    reel.At(ms);
                    var hero = reel.Over[CutInShow.PaintAt];
                    float x = hero.X + ((sign.X - .5f) * hero.Width), y = hero.Y + ((sign.Y - .5f) * hero.Height), half = hero.Width * .06f, above = hero.Width * .09f, below = hero.Width * .03f;
                    var foot = level == ActionSlot.Arts ? layout.FieldHeight - CutInShow.PanelFoot : reel.Over[CutInShow.PlateAt].Y - (reel.Over[CutInShow.PlateAt].Height / 2);
                    if (x - half >= 0 && x + half <= layout.Width && y - above >= 0 && y + below <= foot) continue;
                    wrong.Add($"{level} at {ms:0}: {x:0} {y:0} of {layout.Width:0} {foot:0}");
                    break;
                }
            }
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        /// <summary>Kaeda's trueArts and superArts have clear room below her, so that her sword is seen over the bar of the name (T-263). Where she ends, the bar is before it, on every glass and in every moment.</summary>
        [Test]
        public void KaedaEndsBehindTheBar([Values(0, 1, 2)] int phone, [Values("true", "super")] string step)
        {
            var foot = (float)JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/asset.json")))["showcases"]![step]!["foot"]!;
            var reel = Reel("u01", step == "true" ? ActionSlot.TrueArts : ActionSlot.SuperArts, LayoutOf(phone));
            for (float ms = 0; ms < reel.LengthMs; ms += 1000f / 60)
            {
                reel.At(ms);
                var (hero, bar) = (reel.Over[CutInShow.PaintAt], reel.Over[CutInShow.BandAt]);
                if (hero.Alpha <= 0) continue;
                Assert.Greater(hero.Y + ((foot - .5f) * hero.Height), bar.Y - (bar.Height / 2), $"at {ms:0}");
            }
        }

        /// <summary>
        /// The whole sword of Kaeda is on every glass while she stands there (T-263): pommel, both ends of the guard, and the point, all above the plate of the name. Of the one that points
        /// down the blade goes on behind the bar, so there half of what is painted of it is asked for. Where they are in the picture stands in the record, by bought.py.
        /// </summary>
        [Test]
        public void KaedasWholeSwordIsOnTheGlass([Values(0, 1, 2)] int phone, [Values("true", "super")] string step)
        {
            var sword = JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/asset.json")))["showcases"]![step]!["sword"]!.Select(p => ((float)p[0]!, (float)p[1]!)).ToArray();
            Assert.AreEqual(step == "true" ? 5 : 4, sword.Length);
            var (layout, level) = (LayoutOf(phone), step == "true" ? ActionSlot.TrueArts : ActionSlot.SuperArts);
            var reel = Reel("u01", level, layout);
            var wrong = new List<string>();
            foreach (var ms in Standing(level))
            {
                reel.At(ms);
                var (hero, plate) = (reel.Over[CutInShow.PaintAt], reel.Over[CutInShow.PlateAt]);
                Assert.IsTrue(hero.Shows(out var seen, out _), $"at {ms:0}");
                foreach (var (u, v) in sword)
                {
                    float x = hero.X + ((u - .5f) * hero.Width), y = hero.Y + ((v - .5f) * hero.Height);
                    if (x < Math.Max(0, seen.Left) || x > Math.Min(layout.Width, seen.Right) || y < Math.Max(0, seen.Top) || y > plate.Y - (plate.Height / 2)) wrong.Add($"at {ms:0}: {u} {v} lies at {x:0} {y:0} of {layout.Width:0} {plate.Y - (plate.Height / 2):0}");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(8)));
        }

        /// <summary>Each file is the very one that the record of this hero names, so nobody wears another one's painting and none is lost. Without Git LFS the file is a note with the same sum in it.</summary>
        [Test]
        public void EachPaintingIsItsOwn([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit)
        {
            var sums = JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, $"client/Assets/Art/Units/{unit}/asset.json")))["showcases"]!["sha256"]!;
            foreach (var name in Paintings.Of(unit).Files)
            {
                var file = Path.Combine(Paintings.FolderOf(unit), name + ".png");
                Assert.IsTrue(File.Exists(file), file);
                var bytes = File.ReadAllBytes(file);
                using var sha = System.Security.Cryptography.SHA256.Create();
                var sum = bytes[0] == 0x89 ? BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() : System.Text.Encoding.ASCII.GetString(bytes).Split(new[] { "sha256:" }, StringSplitOptions.None)[1].Split('\n')[0].Trim();
                Assert.AreEqual((string)(sums is JObject all ? all[name]! : sums)!, sum, $"{unit}: {name} is not the painting of the record");
            }
        }

        /// <summary>Of one hero the three differ in how near one is, in the field and in the light: the trueArts shows most of the figure, and nobody is as large as in the superArts.</summary>
        [Test]
        public void TheThreeStepsDiffer([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit)
        {
            if (unit == "u01") return;
            var layout = LayoutOf(0);
            var at = Levels.ToDictionary(level => level, level =>
            {
                var reel = Reel(unit, level, layout);
                reel.At(Standing(level).First());
                return reel.Over.ToArray();
            });
            float Size(ActionSlot level) => at[level][CutInShow.PaintAt].Width;
            Assert.Greater(Size(ActionSlot.SuperArts) / Size(ActionSlot.TrueArts), 1.15f);
            Assert.AreEqual(ImpactPicture.Panel, at[ActionSlot.Arts][CutInShow.PanelAt].Picture, "a band");
            Assert.AreEqual(0, at[ActionSlot.Arts].Count(p => p.Alpha > 0 && p.Picture == ImpactPicture.Rays && p.Layer == null));
            Assert.AreEqual(1, at[ActionSlot.TrueArts].Count(p => p.Alpha > 0 && p.Picture == ImpactPicture.Rays && p.Layer == null));
            Assert.Greater(at[ActionSlot.SuperArts][CutInShow.BorderAt].Alpha, .7f, "all else is night");
            Assert.AreEqual(0, at[ActionSlot.TrueArts][CutInShow.BorderAt].Alpha);
            Assert.AreEqual(2, Enumerable.Range(CutInShow.BackAt + 3, 6).Count(i => at[ActionSlot.SuperArts][i].Alpha > 0 && at[ActionSlot.SuperArts][i].Picture == ImpactPicture.Glow), "a frame that burns, behind the hero who breaks out of it");
        }

        /// <summary>Two elements never have the same field, and behind each hero it is darker than the element itself.</summary>
        [Test]
        public void EachElementHasItsField()
        {
            var fields = new Dictionary<Element, int>();
            foreach (var unit in Paintings.Heroes)
            {
                var reel = Reel(unit, ActionSlot.Arts, LayoutOf(0));
                reel.At(400);
                var shade = reel.Over[CutInShow.PanelAt].Shade;
                if (fields.TryGetValue(ElementOf(unit), out var known)) Assert.AreEqual(known, shade, unit);
                fields[ElementOf(unit)] = shade;
                Assert.Less(ImpactRows.LightOf(shade), ImpactRows.LightOf(ImpactRows.TintOf(ElementOf(unit))), unit);
            }
            Assert.AreEqual(5, fields.Values.Distinct().Count());
        }

        /// <summary>It falls, goes a little too far, and lies still: a word with weight. And each step says it louder.</summary>
        [Test]
        public void TheNameLandsWithWeight()
        {
            var rests = new List<float>();
            foreach (var level in Levels)
            {
                var steps = Fights.Config.Impact!.CutIns.Of(level);
                var reel = Reel("u03", level, LayoutOf(0));
                float At(float ms)
                {
                    reel.At(ms);
                    return reel.Name.Scale;
                }
                var rest = At(steps.NameMs + 1);
                Assert.AreEqual(rest, At(steps.NameMs + 150), .001f, "it lies still");
                var all = Enumerable.Range(steps.StrikeMs, steps.NameMs - steps.StrikeMs).Select(ms => At(ms)).ToArray();
                Assert.Greater(all[0] / rest, 1.38f);
                Assert.That(all.Min() / rest, Is.InRange(.9f, .96f));
                rests.Add(rest);
            }
            Assert.IsTrue(rests[0] < rests[1] && rests[1] < rests[2]);
        }

        // ---- What the band says

        [Test]
        public void TheBandSaysTheAbility()
        {
            var table = Game.BattleOverlay.Tests.Fights.Texts();
            foreach (var unit in Fights.Config.Tables.UnitTable.All.Where(u => Paintings.Heroes.Contains(u.Id)))
                foreach (var (level, skill) in new[] { (ActionSlot.Arts, unit.Arts), (ActionSlot.TrueArts, unit.TrueArts), (ActionSlot.SuperArts, unit.SuperArts) })
                {
                    var name = CutInNames.Of(skill, level, table);
                    Assert.AreEqual(table.Name("skill." + skill), name);
                    Assert.AreNotEqual(table.Name("unit." + unit.Id), name);
                    // In the band of the narrowest glass, in the frame of the superArts, and over the heads in a fight together.
                    var wide = Game.BattleOverlay.Tests.Desk.Width(name, "title");
                    Assert.Less(wide * 1.45f, 1080 - 100 - 40, name);
                    Assert.Less(wide * 1.45f * 1.42f, 1080 * 1.02f, name + " when it falls");
                    Assert.Less(wide * .85f, 1080 * .64f, name);
                }
            Assert.AreEqual(table.Name("arts"), CutInNames.Of("u06_arts", ActionSlot.Arts, table), "she has no names yet");
            Assert.AreEqual(table.Name("true_arts"), CutInNames.Of(null, ActionSlot.TrueArts, table));
            Assert.AreEqual(table.Name("super_arts"), CutInNames.Of("nobody_knows", ActionSlot.SuperArts, table));

            // And in a fight the figure finds the same one.
            var fight = Fights.Start(1);
            foreach (var figure in fight.Figures.Where(f => !f.IsEnemy))
                Assert.AreEqual(table.Name("skill." + Fights.Config.Tables.UnitTable.All.First(u => u.Id == figure.Id).TrueArts), CutInNames.Of(figure, ActionSlot.TrueArts, Fights.Config, table));
        }

        // ---- What must stay, and what a wrong file says

        /// <summary>The picture that the person bought and approved (R96), to the byte, as large as it was and with nothing new round it.</summary>
        [Test]
        public void KaedasPictureStays()
        {
            var hers = Paintings.Of("u01").Of(ActionSlot.Arts)!;
            Assert.AreEqual((1f, .485f, .19f), (hers.Near, hers.FaceX, hers.FaceY));
            Assert.IsTrue(hers.Sign == null && hers.Aura == null);
            CollectionAssert.AreEqual(new[] { "showcase_arts_figure" }, hers.All.Select(l => l.File));
        }

        [TestCase("\"near\":9", "from 0.5 to 2.5")]
        [TestCase("\"sign\":[1]", "'sign' must be two numbers")]
        [TestCase("\"aura\":{\"from\":\"x\"}", "aura: 'file' must be a text")]
        public void AWrongLineSaysWhatIsWrong(string part, string what)
        {
            var json = Paintings.Json.Replace("\"arts\": {", "\"arts\": {" + part + ", ");
            StringAssert.Contains(what, Assert.Throws<FormatException>(() => ShowcaseBook.Read(json, "u01"))!.Message);
        }

        [Test]
        public void WithoutItsLightAStepIsGone()
        {
            var book = Paintings.Of("u02");
            CollectionAssert.AreEquivalent(new[] { "showcase_figure", "showcase_aura" }, book.Files);
            book.Without("showcase_aura");
            Assert.IsTrue(Levels.All(level => book.Of(level) == null), "then the cut-in of everybody comes, and never half of one");
        }

#if !UNITY_5_3_OR_NEWER // they take long there and need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        // ---- R85 and R87, for each hero in the own colors

        [Test]
        public void TheGateLetsEachOfThemThrough([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit, [Values(0, 1, 2)] int phone) => GoThrough(unit, phone, false);

        [Test]
        public void TheGateLetsThemThroughTogether([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit, [Values(0, 1, 2)] int phone) => GoThrough(unit, phone, true);

        /// <summary>Nothing of it is held back, whole or short, with fewer flashes too, and it is never a white screen.</summary>
        private static void GoThrough(string unit, int phone, bool isTogether)
        {
            var wrong = new List<string>();
            foreach (var level in Levels)
                foreach (var mode in new[] { CutInMode.Full, CutInMode.Short })
                    foreach (var isCalm in new[] { false, true })
                    {
                        if (Paintings.Of(unit).Of(level) == null) continue;
                        var stage = new SheetStage(isTogether ? "u01 u02" : "u01", phone, isTogether, mode, element: ElementOf(unit));
                        stage.Show.Hang("u01", Paintings.Of(unit));
                        stage.Rest(1.2f);
                        stage.Show.ReducedFlashes = isCalm;
                        stage.Show.Call(0, level);
                        var (held, seen, before, brightest) = ("", 0, 0, 0f);
                        for (var i = 0; i < 60 * 6; i++)
                        {
                            stage.Next();
                            if (!stage.Show.CutIn.IsOn) break;
                            if (stage.Show.HeldBack[(int)LightSheet.CutIn] is var now && now > before) held += $" {stage.Show.CutIn.Time * 1000:0}";
                            before = now;
                            if (stage.Show.Over[CutInShow.PaintAt].Alpha > 0) seen++;
                            var map = new LightMap();
                            map.Fit(stage.Layout.Width, stage.Layout.FieldHeight);
                            foreach (var piece in stage.Show.Over) LightPainter.Lay(map, piece);
                            brightest = Math.Max(brightest, map.Adds.Count(a => a > LightLimits.NearlyWhite) / (float)LightGate.Places);
                        }
                        if (held != "" || seen < 12 || brightest >= .05f) wrong.Add($"{level} {mode} calm {isCalm}: held at{held}, seen {seen}, white {brightest:0.00}");
                    }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>A page without a gate shows them one after the other with a rest between: the gate would have let all of it through.</summary>
        [Test]
        public void AReelIsSafeByItself([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit, [Values(0, 1, 2)] int phone)
        {
            var gate = new LightGate();
            gate.Fit(LayoutOf(phone));
            foreach (var level in Levels.Concat(Levels))
            {
                var reel = Reel(unit, level, LayoutOf(phone));
                for (var ms = 0f; ms < reel.LengthMs + CutInReel.RestMs; ms += 1000f / 60)
                {
                    reel.At(ms);
                    var map = gate.Paint(LightSheet.CutIn);
                    foreach (var piece in reel.Over) LightPainter.Lay(map, piece);
                    Assert.IsTrue(gate.Shows(ms >= reel.LengthMs - Fights.Config.Impact!.CutIns.Of(level).ExitMs), $"{level} at {ms:0}");
                    gate.Pass(1 / 60f);
                }
                Assert.IsFalse(reel.Over.Any(p => p.Alpha > 0), "nothing stays");
            }
        }
#endif
    }
}
