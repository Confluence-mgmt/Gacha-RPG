using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// What each piece of a page calls itself, by the rule of tools/ui. That one measures the pictures of Unity, an hour after a merge: the houses of the town
    /// called themselves icon-button and were art, and main was red. Here every page of the app is asked before.
    /// </summary>
    public sealed class PartNamesTests
    {
        private static readonly string Rule = File.ReadAllText(Path.Combine(ClientFolder.Path, "../tools/ui/uicheck/layout.py"));

        public static IEnumerable<TestCaseData> Tests() => EveryPage.Tests();

        [TestCaseSource(nameof(Tests))]
        public async Task EachPartIsWhatItSays(MethodInfo test) =>
            CollectionAssert.IsEmpty((await EveryPage.Of(test, false)).Values.SelectMany(page => page.Pieces.SelectMany(p => Faults(p).Select(f => page.Name + " " + p.Id + ": " + f))).Distinct().ToArray());

        /// <summary>The rule finds what it is for, and still stands there as it is written here.</summary>
        [Test]
        public void TheRuleIsThatOfTheTool()
        {
            StringAssert.Contains("if (part in PRESSED or \"button\" in part) and \"hit\" not in e: bad.append(f\"a {part} without a hit area\")", Rule);
            StringAssert.Contains("if kind in (\"art\", \"scrim\") and part not in MAY_BE_ART: bad.append(f\"a {part} is never {kind}\")", Rule);
            var box = new Box(0, 0, 100, 100);
            Piece Of(string counts, string? part, bool hit) => new Piece("X", PieceKind.Picture, box) { Counts = counts, Part = part, Hit = hit ? box : (Box?)null };
            CollectionAssert.AreEqual(new[] { "a icon-button is never art" }, Faults(Of("art", "icon-button", true)));
            CollectionAssert.AreEqual(new[] { "a tab without a hit area" }, Faults(Of("box", "tab", false)));
            foreach (var good in new[] { Of("art", null, true), Of("art", "top-bar", false), Of("box", "icon-button", true), Of("box", "unit-card", false) }) CollectionAssert.IsEmpty(Faults(good));
        }

        private static IEnumerable<string> Faults(Piece p)
        {
            if (p.Part == null || p.Box.Width <= 0) yield break; // CaptureFile leaves out what takes no room
            if ((Names("PRESSED").Contains(p.Part) || p.Part.Contains("button", StringComparison.Ordinal)) && p.Hit == null) yield return "a " + p.Part + " without a hit area";
            if (p.Counts is "art" or "scrim" && !Names("MAY_BE_ART").Contains(p.Part)) yield return "a " + p.Part + " is never " + p.Counts;
        }

        private static readonly Dictionary<string, HashSet<string>> Known = new[] { "PRESSED", "MAY_BE_ART" }.ToDictionary(n => n, n =>
        {
            var set = Regex.Match(Rule, "^" + n + @" = \{([^}]+)\}", RegexOptions.Multiline);
            Assert.IsTrue(set.Success, "tools/ui says in another way what " + n + " is");
            return Regex.Matches(set.Groups[1].Value, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        });

        private static HashSet<string> Names(string list) => Known[list];
    }
}
