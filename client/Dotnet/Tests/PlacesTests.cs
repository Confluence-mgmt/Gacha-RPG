using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Menu;
using Game.UiKit;
using Game.UiKit.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// What tools/ui measures in the pictures of Unity, as far as it is about places: words larger than their box, things on each other, tap areas, the safe area. By the same code (client/ci/places.py),
    /// before Unity runs and without a picture. Colors, and how wide Unity really sets a word, only the run with Unity can say.
    /// </summary>
    [NonParallelizable]
    public sealed class PlacesTests
    {
        /// <summary>What is known: the screens, the fault, and why. Both are patterns. An entry that is not needed any more has to go. A new page never comes in here: its places are put right.</summary>
        private static readonly (string Screens, string Fault, string Why)[] Known =
        {
            // One moment of a show, or a sheet that opens over the page.
            ("^Banner-slides$", "  Before/", "one banner goes out of the glass while the next comes"),
            ("^Portal-", "  safe-area  Open", "the button waits beside the glass"),
            ("^First-portal$", "  safe-area  Screen 2: Open", "the button waits beside the glass"),
            ("^Results-sum-early$", "  overlap  Screen 2: .* lies on (?!Screen 2)", "the sum comes while the page before goes"),
            ("^Results-sum-early$", "  tap  the tap areas of (?!Screen 2).* and Screen 2: ", "the sum comes while the page before goes"),
            ("^Results-sum-early$", "  safe-area  Screen 2: Thing/", "what was won flies in from the side"),
            // Over a fight. Its cards and items lie under the dark sheet of the lesson.
            ("^First-lesson-", "  overlap  Say.* lies on Item ", "the words of a lesson cover the items that cannot be used now"),
            ("^First-lesson-", "  overlap  Tap lies on Card ", "the word over the card that is to be tapped"),
            ("^First-lesson-", "  overlap  Tap/Name .* lies on Card ./Word/Text ", "it covers the word of the card, because the tap is what counts"),
            ("^First-lesson-", "  cut-off  Hits/./(Big|Small) ", "a number of the fight that flies up and has no box to stay in"),
            ("^First-lesson-", "  overlap  Card ./Skill/Ready lies on Card ./SkillBar", "the sign stands at the end of its own bar"),
            ("^Home-values$", " lies on Continue", "the sheet with the values opens over the buttons"),
            ("^Home-values$", " lies on Pass", "the sheet with the values opens over the buttons"),
            // As in SummonSceneTests, with its reason.
            ("^Summon$", "  Ends/", "the end stands on the edge of the smaller banners"),
        };

        public static IEnumerable<TestCaseData> Tests() => EveryPage.Tests();

        [TestCaseSource(nameof(Tests))]
        public async Task EverythingHasItsPlace(MethodInfo test)
        {
            // The look Tiny is one for tests, with other sizes.
            var pages = (await EveryPage.Of(test, false)).Values.Where(p => p.Look.Name == Look.Plain).ToArray();
            if (pages.Length == 0) return;
            var faults = Measure(pages);
            bool Fits((string Screens, string Fault, string Why) known, string fault) => Regex.IsMatch(fault.Split(' ')[0], known.Screens) && Regex.IsMatch(fault, known.Fault);
            CollectionAssert.IsEmpty(faults.Where(f => !Known.Any(k => Fits(k, f))));
            CollectionAssert.IsEmpty(Known.Where(k => pages.Any(p => Regex.IsMatch(p.Name.Split(' ')[0], k.Screens)) && !faults.Any(f => Fits(k, f))).Select(k => k.Screens), "not needed any more, take it out");
        }

        /// <summary>The pages after a fight bring their ground themselves, so QuietGroundTests cannot ask them for it. It was the quiet one until T-274: 70 and 84 % of these pages were flat and dark, and nobody saw
        /// where he had won. Now it is the place of the stage, dimmed, over all of the glass; that it is dark enough to read on is held by PaintedTests, and that it is not flat by FilledPagesTests.</summary>
        [Test]
        public async Task ResultsLieOnTheGroundThatWasWon()
        {
            var seen = 0;
            foreach (var test in EveryPage.Tests().Select(t => (MethodInfo)t.Arguments[0]!).Where(t => EveryPage.FeatureOf(t) == "Results"))
                foreach (var page in (await EveryPage.Of(test, false)).Values.Where(p => p.Name.StartsWith("Results-", StringComparison.Ordinal) && !p.Name.StartsWith("Results-stop ", StringComparison.Ordinal)))
                {
                    var grounds = page.Pieces.Where(p => p.Kind == PieceKind.Picture && p.Cover && p.Box.Width >= page.Glass.Width && p.Box.Height >= page.Glass.Height).Select(p => p.Picture).Distinct().ToArray();
                    Assert.AreEqual(1, grounds.Length, page.Name);
                    // While nothing is decided yet, and for the sum of many fights, there is no one place: these stay on the quiet ground.
                    if (Regex.IsMatch(page.Name, "^Results-(waiting|between|sum|sum-early) ")) Assert.AreEqual(MenuPage.QuietGround, grounds[0], page.Name);
                    else Assert.That(grounds[0], Does.StartWith("ground_"), page.Name);
                    seen++;
                }
            Assert.GreaterOrEqual(seen, 30);
        }

        /// <summary>
        /// Everything above measures a page that has come to rest. The pages after a fight were on the glass then, and walked in from the side before: whoever taps on quickly, as the robot of T-254, saw
        /// them with half of their buttons beyond it, and no test did. So each of them comes and goes in its place.
        /// </summary>
        [Test]
        public void ThePagesAfterAFightStayOnTheGlassOnTheirWay()
        {
            var pages = typeof(Results.EndPage).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(Results.EndPage))).ToArray();
            Assert.GreaterOrEqual(pages.Length, 2);
            foreach (var type in pages)
            {
                var page = (MenuPage)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
                var stage = new Stage(new UiKit.Motion(KitFiles.Plain()), new[] { new Element { Id = "A", Part = "second-button" } }, 0, page.Way, 1080);
                for (var ms = 0; ms < 600; ms += 16) Assert.AreEqual(0, stage.PoseOf("A", ms).Side, type.Name + " comes");
                stage.Close(600);
                for (var ms = 600; ms < 1200; ms += 16) Assert.AreEqual(0, stage.PoseOf("A", ms).Side, type.Name + " goes");
            }
        }

        /// <summary>As the four heroes were before: each wider than his place.</summary>
        [Test]
        public void ItSeesWhatLiesOnAnother()
        {
            var look = KitFiles.Plain();
            var (name, glass) = KitFiles.Glasses.First();
            IReadOnlyList<Piece> Two(float wide) => new[] { 0, 1 }.SelectMany(i => Parts.Build(new Element { Id = "Card/" + i, Part = "second-button", Text = "One" }, new Box(100 + 271 * i, 900, wide, 130), look)).ToArray();
            CollectionAssert.IsEmpty(Measure(new[] { new EveryPage.Page("Two " + name, Two(257), look, glass) }));
            CollectionAssert.AreEquivalent(new[] { $"Two {name}  overlap  Card/1 lies on Card/0, 29 x 130 at 371, 900", $"Two {name}  tap  the tap areas of Card/0 and Card/1 share 29 x 130" },
                Measure(new[] { new EveryPage.Page("Two " + name, Two(300), look, glass) }));
        }

        private static string[] Measure(IEnumerable<EveryPage.Page> pages)
        {
            var asked = new JObject();
            foreach (var page in pages)
                asked[page.Name] = new JObject
                {
                    ["glass"] = page.Name.Split(' ')[1],
                    ["layout"] = Whole(page),
                };
            var (code, said) = ClientFolder.Python("places.py", asked.ToString(), null, System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "look.json"));
            var lines = said.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var faults = lines.Take(lines.Length - 1).ToArray();
            Assert.AreEqual($"places: {(code == 0 ? "ok" : "FAILED")} (no colors, no pictures), {asked.Count} pages, {faults.Length} faults", lines.LastOrDefault(), said);
            return faults;
        }

        /// <summary>
        /// Some tests lay two screens into one file, as Unity does with what lies on each other. There everything of the upper one gets a name in front (CaptureFolder.Join), and here too: from the first
        /// name that was there already. And a lesson leaves a hole in its dark sheet. The meter knows only whole ones, so the parts of such a sheet are pictures, and all below them is measured as well.
        /// </summary>
        private static JObject Whole(EveryPage.Page page)
        {
            var layout = JObject.Parse(CaptureFile.Write(page.Pieces, page.Look, page.Glass, p => Lines(p, page.Look), null, null));
            var (names, front, screen) = (new HashSet<string>(), "", 1);
            foreach (var e in layout["elements"]!)
            {
                var name = (string)e["id"]!;
                if (names.Contains(front + name)) front = "Screen " + ++screen + ": ";
                e["id"] = front + name;
                names.Add(front + name);
                if ((string)e["kind"]! != "scrim" || !name.StartsWith("Dark/", StringComparison.Ordinal) || e["rect"]!.Select(v => (float)v).ToArray() is var r && r[0] <= 2 && r[1] <= 2 && r[0] + r[2] >= page.Glass.Width - 2 && r[1] + r[3] >= page.Glass.Height - 2) continue;
                e["kind"] = "art";
                ((JObject)e).Remove("hit");
            }
            return layout;
        }

        /// <summary>Where the letters of each line are: from the top of the capitals to the line they stand on.</summary>
        private static IReadOnlyList<Box> Lines(Piece p, Look look)
        {
            var role = look.Role(p);
            var lines = p.Lines ? Wrap.Lines(p.Text, p.Box.Width, s => Letters.Width(s, role)) : new[] { p.Text };
            var high = role.Size * .7f;
            var top = p.Lines ? p.Box.Y + role.Size * .25f : p.Box.MiddleY - high / 2;
            return lines.Select((line, i) => (Wide: Letters.Width(line, role), Y: top + i * role.Size * Wrap.Lead)).Where(l => l.Wide > 0)
                .Select(l => new Box(p.Align == "left" ? p.Box.X : p.Align == "right" ? p.Box.Right - l.Wide : p.Box.MiddleX - l.Wide / 2, l.Y, l.Wide, high)).ToArray();
        }
    }
}
