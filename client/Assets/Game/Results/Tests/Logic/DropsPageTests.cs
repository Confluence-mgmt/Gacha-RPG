using System;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>T-266, 5: the first loot of a player was a dark page with "x0" twice, and half of its buttons stood beyond the glass.</summary>
    public sealed class DropsPageTests
    {
        private static DropThing Thing(string id, int count, DropKind kind = DropKind.Material) => new DropThing { Id = id, Count = count, Kind = kind };

        /// <summary>What the stage 1-1 gives to everybody the first time.</summary>
        private static DropThing[] First => new[] { Thing("xp_small", 4), Thing("gold", 120, DropKind.Currency), Thing("eq_worn_clapper_spear", 1, DropKind.Equipment), Thing("eq_worn_storm_glass", 1, DropKind.Equipment) };

        private static void EverythingIsOnTheGlass(PaperMenu menu, Glass glass, string when)
        {
            var layout = menu.Opened.Last();
            var stage = new Stage(new UiKit.Motion(menu.Look), layout.Elements, 0, menu.Desk.Page!.Way, glass.Width);
            foreach (var e in layout.Elements.Where(e => e.At != "fill" && e.Id != "Show" && !e.Id.StartsWith(EndPage.Anywhere, StringComparison.Ordinal)))
            {
                var box = menu.Place(e.Id);
                // The soft bands behind a heading may go on beyond it: they end in nothing.
                if (e.Id.EndsWith("/Band", StringComparison.Ordinal) && e.Part == "art") continue;
                for (var ms = 0f; ms <= 600; ms += 1000f / 60)
                {
                    var side = stage.PoseOf(e.Id, ms).Side;
                    Assert.IsTrue(box.X + side >= 0 && box.Right + side <= glass.Width, $"{e.Id} leaves the glass {when}, {ms:0} ms after the page began: {box.X + side} to {box.Right + side}");
                }
            }
        }

        [Test, TestCase(0), TestCase(1), TestCase(2)]
        public void TheFirstFindsAreLargeAndOnTheGlass(int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            using var at = new ChestTests.Stand(glass);
            at.Calls.Own = First;
            at.Calls.Luck = Array.Empty<DropThing>();
            foreach (var thing in new[] { "xp_small", "gold" }) at.Menu.Player.Wallet[thing] = 0;
            at.Fight();
            EverythingIsOnTheGlass(at.Menu, glass, "on the page before");
            at.Menu.Tap(AfterPage.Anywhere);
            at.Menu.Tap(AfterPage.Anywhere);
            for (var i = 0; i < 60 && !at.Menu.Has("Total/Band"); i++) at.Menu.Pass(PaperMenu.Picture);
            EverythingIsOnTheGlass(at.Menu, glass, "on " + name);
            void NothingMissingIsListed()
            {
                CollectionAssert.DoesNotContain(at.Menu.Pieces.Select(p => p.Text), "x0");
                Assert.IsFalse(at.Menu.Ids.Any(i => i.StartsWith("Luck", StringComparison.Ordinal)), "no heading over nothing");
            }
            NothingMissingIsListed();
            var page = (DropsPage)at.Menu.Desk.Page!;
            at.Menu.Pass(200);
            at.Menu.WritePieces("Results-first-start", name);
            var since = 200f;
            for (; page.Now!.Landed == 0; since += PaperMenu.Picture) at.Menu.Pass(PaperMenu.Picture);
            Assert.Less(since, 700, "the first chest is down before anybody thinks that there is nothing");
            while (page.Now != null)
            {
                at.Menu.Pass(PaperMenu.Picture);
                NothingMissingIsListed();
            }
            at.Menu.Pass(300);
            for (var i = 0; i < 4; i++)
            {
                var card = at.Menu.Place("Drop/" + i);
                Assert.GreaterOrEqual(card.Width, 250, "large");
                var words = at.Menu.Part("Name/" + i);
                Assert.AreEqual(Game.Menu.Things.Name(PaperMenu.Words, First[i].Id), words.Text);
                Assert.Less(at.Menu.Place("Name/" + i).Bottom, at.Menu.Place("Total/Band").Y, "over the foot on " + name);
            }
            EverythingIsOnTheGlass(at.Menu, glass, "at the end on " + name);
            at.Menu.WritePieces("Results-first-finds", name);
        }

        /// <summary>From one thing to fifteen, with and without Luck.</summary>
        [Test]
        public void HoweverMuchItIs([Values(0, 1, 2)] int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            for (var own = 0; own <= 15; own++)
                foreach (var luck in new[] { 0, 2 })
                {
                    using var at = new ChestTests.Stand(glass);
                    at.Calls.Own = Enumerable.Range(0, own).Select(i => First[i % 4]).ToArray();
                    at.Calls.Luck = Enumerable.Range(0, luck).Select(i => First[i % 2]).ToArray();
                    at.ToTheDrops();
                    at.Menu.Tap(EndPage.Anywhere + "/Up");
                    at.Menu.Pass(300);
                    EverythingIsOnTheGlass(at.Menu, glass, $"with {own} and {luck} on {name}");
                    Assert.AreEqual(luck > 0, at.Menu.Has("Luck"), $"{own} and {luck}");
                    for (var i = 0; i < own; i++)
                    {
                        var card = at.Menu.Place("Drop/" + i);
                        for (var k = 0; k < i; k++) Assert.IsNull(card.Within(at.Menu.Place("Drop/" + k)), $"{i} lies on {k} of {own}");
                        Assert.LessOrEqual(card.Bottom, at.Menu.Place("Total/Band").Y, $"{i} of {own}");
                    }
                }
        }
    }
}
