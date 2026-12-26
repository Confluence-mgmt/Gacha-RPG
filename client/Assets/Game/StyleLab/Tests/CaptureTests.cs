using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.StyleLab.Tests
{
    /// <summary>Needs Unity: play mode. What the capture writer says about the letters, against the letters themselves.</summary>
    public sealed class CaptureTests
    {
        [TearDown]
        public void RealPhoneAgain() => App.SafeArea.Phone = null;

        /// <summary>
        /// The box of a line is the ink of its glyphs: narrower than the pen's way, and where the glyph metrics of TextMeshPro put
        /// it. And no time passes between the two pictures, so that they differ in the letters only.
        /// </summary>
        [UnityTest]
        public IEnumerator LinesAreInk([ValueSource(typeof(ScreenshotTests), nameof(ScreenshotTests.Screens))] string screen)
        {
            var lab = new ScreenshotTests.Lab(ScreenshotTests.Glasses[0]);
            yield return lab.Start("a", screen);
            var view = lab.View;
            view.Frozen = true;
            view.Now = 750;
            var elements = JObject.Parse(view.Describe(null, null))["elements"]!.Where(e => (string)e["kind"]! == "text").ToArray();
            Assert.That(elements.Length, Is.GreaterThan(15));

            var tokens = StyleTokens.Parse(Resources.Load<TextAsset>("StyleLab/a.tokens").text);
            var roles = ScreenLayout.ParseRoles(Resources.Load<TextAsset>("StyleLab/roles").text);
            var placed = LabArt.Layout(screen).Elements.ToDictionary(e => e.Id);
            using (var art = new LabArt("a"))
                foreach (var e in elements)
                {
                    var role = roles[placed[(string)e["id"]!].Role!];
                    var font = art.Letters(role);
                    var text = (string)e["text"]!;
                    font.TryAddCharacters(text);
                    var scale = tokens.Size(role.Size) / font.faceInfo.pointSize * font.faceInfo.scale;
                    var glyphs = text.Select(c => font.characterLookupTable[c].glyph.metrics).ToArray();
                    var way = glyphs.Sum(g => g.horizontalAdvance) * scale;
                    var line = e["lines"]!.Single();
                    var first = glyphs.First().horizontalBearingX;
                    var last = glyphs.Last().horizontalAdvance - glyphs.Last().horizontalBearingX - glyphs.Last().width;
                    // Pairs of letters may move closer together, by a few hundredths of the size of the letters.
                    Assert.AreEqual(way - (first + last) * scale, (float)line[2]!, .05f * tokens.Size(role.Size) * text.Length / 4 + 1, text + ": wide");
                    var high = (glyphs.Where(g => g.height > 0).Max(g => g.horizontalBearingY) - glyphs.Where(g => g.height > 0).Min(g => g.horizontalBearingY - g.height)) * scale;
                    Assert.AreEqual(high, (float)line[3]!, 1f, text + ": high");
                }

            // Time: many frames go by, the view does not move.
            var before = Poses(lab);
            for (var i = 0; i < 5; i++) yield return null;
            view.ShowWords(false);
            yield return null;
            Assert.AreEqual(750f, view.Now);
            CollectionAssert.AreEqual(before, Poses(lab));
            view.Frozen = false;
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(view.Now, Is.GreaterThan(750f));
            lab.Close();
        }

        private static List<string> Poses(ScreenshotTests.Lab lab) => lab.Frame.Safe.GetComponentsInChildren<RectTransform>(true)
            .Select(t => t.name + t.localPosition + t.localScale + t.localEulerAngles).Append(lab.View.Now.ToString("R")).ToList();
    }
}
