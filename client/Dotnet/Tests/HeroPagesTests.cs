using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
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

        /// <summary>
        /// T-283: the sword and the helmet stand for a thing that has no picture. Each weapon and each hero has one, so wherever these two are seen they mean something else, and it is said here what. A page that
        /// shows a thing and is not in this list has forgotten to ask for its picture (Things.Show).
        /// </summary>
        private static readonly Regex MeansNoThing = new(
            @"^(Power|Go/\d|Units|Units_list|Change)/Icon$" + // how strong a team is, into the raid, to the heroes
            @"|^(Has/Units|Room/places_unit)/Icon$|^Ticket/Sign$" + // how many heroes, more room for them, a ticket for one of them
            @"|^(Before|Stage)/Element$" + // what is summoned of no element
            @"|^(Praise/\d/Sign|Phrase/\d/Picture)$" + // who struck hardest
            @"|^(Card|Slot|Pick|Drop)/[\w/]+/Kind$|^Type$" + // the kind of weapon, small beside itself
            @"|^Slot/\d/\d/Icon$|^Worn/\d/Icon$|^Equip\d/Icon$|^Empty \d/Sign$" + // what fits into an empty place
            @"|^Next blow/Icon$"); // the kind of a blow

        [TestCaseSource(nameof(Tests))]
        public async Task EveryThingIsItself(MethodInfo test)
        {
            if (EveryPage.FeatureOf(test) == "UiKit") return; // the samples of the kit
            var signs = (await EveryPage.Of(test, false)).Values.SelectMany(page => page.Pieces.Where(p => p.Picture is "icon_blade" or "icon_units" && !MeansNoThing.IsMatch(p.Id)).Select(p => page.Name + ": " + p.Id + " " + p.Picture)).Distinct().ToArray();
            CollectionAssert.IsEmpty(signs);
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

        /// <summary>Where a page says a name beside a picture, both are of the same hero: the reveal and what came, the banner, the numbers after a fight, a choice in the shop.</summary>
        [Test]
        public async Task ThePictureFitsTheName()
        {
            var units = PaperMenu.Config.Tables.UnitTable.All.Select(u => u.Id).ToDictionary(id => Things.Name(PaperMenu.Words, id));
            var seen = new HashSet<(string Page, string Piece)>();
            foreach (var t in Tests())
                foreach (var page in (await EveryPage.Of((MethodInfo)t.Arguments[0]!, false)).Values)
                {
                    var names = page.Pieces.Where(p => p.Kind == PieceKind.Word && units.ContainsKey(p.Text)).ToArray();
                    foreach (var p in page.Pieces.Where(p => p.Kind == PieceKind.Picture))
                    {
                        if (!Regex.Match(p.Picture, @"^(figure|face|bust|head|hero)_(\w+)$").Groups[2].Success) continue;
                        var row = p.Id.Contains('/') ? p.Id[..p.Id.LastIndexOf('/')] : "";
                        var name = names.FirstOrDefault(n => row == "" ? n.Id == "Name" : n.Id.StartsWith(row + "/", StringComparison.Ordinal) || row.StartsWith("Card/", StringComparison.Ordinal) && n.Id == "Name" + row[4..]);
                        if (name == null) continue; // the slide that goes, and pages that say no name
                        Assert.AreEqual(units[name.Text], p.Picture[(p.Picture.IndexOf('_') + 1)..].Replace("nobody", units[name.Text]), page.Name + ": " + p.Id + " beside " + name.Text);
                        seen.Add((page.Name.Split(' ')[0], p.Id));
                    }
                }
            foreach (var expected in new[] { ("Portal-art", "Whole"), ("Portal-lands", "Figure"), ("Portal-all", "Card/7/Face"), ("Results-details", "Unit 1/Face") }) CollectionAssert.Contains(seen, expected);
        }
    }
}
