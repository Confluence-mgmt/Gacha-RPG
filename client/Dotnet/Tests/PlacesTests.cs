using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
        /// <summary>What is known: the screens, a part of the fault, and why. An entry that is not needed any more has to go. A new page never comes in here: its places are put right.</summary>
        private static readonly (string Screens, string Fault, string Why)[] Known =
        {
            // The preview lays two screens into one file, and Unity gives those of the upper one names of their own. So the preview cannot be measured there.
            ("^Arena-entrance$", "two elements have this id", "two screens in one file"),
            ("^Name-arena-entrance", "two elements have this id", "two screens in one file"),
            ("^First-(portal|wear|wear-done)$", "two elements have this id", "two screens in one file"),
            ("^Report-(ranking-near|results)(-wide)?$", "two elements have this id", "two screens in one file"),
            ("^Results-sum-early$", "two elements have this id", "two screens in one file"),
            ("^Rooms-units$", "two elements have this id", "two screens in one file"),
            ("^First-lesson-", "a scrim covers the whole canvas", "the dark sheet of a lesson has a hole"),
            // One moment of a show, or a sheet that opens over the page.
            ("^Banner-slides$", "  Before/", "one banner goes out of the glass while the next comes"),
            ("^Portal-", "  safe-area  Open", "the button waits beside the glass"),
            ("^Unit-word$", "Word \"LEVEL UP\" lies on", "the word flies over the values"),
            ("^Home-values$", " lies on ", "the sheet with the values opens over the buttons"),
            // As in SummonSceneTests, with its reason.
            ("^Summon$", "  Ends/", "the end stands on the edge of the smaller banners"),
            // Small ones that were there before this test. They wait for a ticket.
            ("^First-free-came$", "  Times/", "how many came stands on the edge of the card"),
            ("^MoneyShop-buy-starter(-full|-tokens)?$", "  safe-area  Unit/", "a pack with seven to choose from shows four: the others stand beside the glass"),
            ("^(Name-room-result|Report-results-page)(-wide)?$", "  tap  the tap areas of ", "the rows of whoever fought with you are lower than a finger"),
            ("^Rooms-alone$", "  tap  the tap areas of More/", "the three small figures are smaller than a finger"),
            ("^Rooms-(nobody-heals-countdown|words)$", "  overlap  ", "the tick of a button touches the news"),
            ("^Results-stop$", "  safe-area  Stop", "its tap area is ten higher than the safe area"),
        };

        public static IEnumerable<TestCaseData> Tests() => EveryPage.Tests();

        [TestCaseSource(nameof(Tests))]
        public async Task EverythingHasItsPlace(MethodInfo test)
        {
            // The look Tiny is one for tests, with other sizes.
            var pages = (await EveryPage.Of(test, false)).Values.Where(p => p.Look.Name == Look.Plain).ToArray();
            if (pages.Length == 0) return;
            var faults = Measure(pages);
            bool Fits((string Screens, string Fault, string Why) known, string fault) => Regex.IsMatch(fault.Split(' ')[0], known.Screens) && fault.Contains(known.Fault, StringComparison.Ordinal);
            CollectionAssert.IsEmpty(faults.Where(f => !Known.Any(k => Fits(k, f))));
            CollectionAssert.IsEmpty(Known.Where(k => pages.Any(p => Regex.IsMatch(p.Name.Split(' ')[0], k.Screens)) && !faults.Any(f => Fits(k, f))).Select(k => k.Screens), "not needed any more, take it out");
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
                    ["layout"] = JObject.Parse(CaptureFile.Write(page.Pieces, page.Look, page.Glass, p => Lines(p, page.Look), null, null)),
                };
            var (code, said) = ClientFolder.Python("places.py", asked.ToString(), null, System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "look.json"));
            var lines = said.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var faults = lines.Take(lines.Length - 1).ToArray();
            Assert.AreEqual($"places: {(code == 0 ? "ok" : "FAILED")}, {asked.Count} pages, {faults.Length} faults", lines.LastOrDefault(), said);
            return faults;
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
