using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Menu;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-215: no page of the app lends a hero the picture of somebody else. The pages are those that the tests of the features write down for the preview.</summary>
    public sealed class HeroPagesTests
    {
        /// <summary>The pictures that were lent by number. They still stand for "a fighter" where nobody in particular is meant.</summary>
        private static readonly Regex Lent = new(@"^(figure|face|head|bust|fighter)\d?$");

        // The samples of the kit itself, the two ways to play, the seats where nobody sits yet, and the ways to open a room.
        private static bool MeansNobody(string feature, string piece) => feature == "UiKit" || Regex.IsMatch(piece, @"^(Alone|Together)(/|$)|/Outline$|/Hero/\d$");

        public static IEnumerable<TestCaseData> Tests() => EveryPage.Tests();

        [TestCaseSource(nameof(Tests))]
        public async Task EveryHeroIsItself(MethodInfo test)
        {
            var feature = EveryPage.FeatureOf(test);
            var lent = (await EveryPage.Of(test, false)).Values.SelectMany(page => page.Pieces.Where(p => Lent.IsMatch(p.Picture) && !MeansNobody(feature, p.Id)).Select(p => page.Name + ": " + p.Id + " " + p.Picture)).Distinct().ToArray();
            CollectionAssert.IsEmpty(lent);
        }

        [Test]
        public async Task TheyAreReallySeen()
        {
            var seen = new HashSet<string>();
            foreach (var t in Tests())
                foreach (var page in (await EveryPage.Of((MethodInfo)t.Arguments[0]!, false)).Values)
                    foreach (var p in page.Pieces)
                        if (HeroArt.Painted.Any(u => p.Picture.EndsWith("_" + u, StringComparison.Ordinal))) seen.Add(EveryPage.FeatureOf((MethodInfo)t.Arguments[0]!));
            foreach (var feature in new[] { "Home", "Units", "Quests", "SummonScreens", "Results", "ArenaScreens", "RoomScreens" }) CollectionAssert.Contains(seen, feature);
        }
    }
}
