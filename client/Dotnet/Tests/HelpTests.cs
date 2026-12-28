using System;
using System.Linq;
using Game.BattleOverlay;
using Game.Config;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// Nothing in the help is wrong. Numbers are compared with those of the fight and the server, claims with what the config really has. What it says
    /// about fingers is held by GestureTests: AllActions (one, two, three swipes) and ItemTapDragHold (tap, rest).
    /// </summary>
    [NonParallelizable]
    public sealed class HelpTests
    {
        private static readonly GameConfig Config = PaperMenu.Config;

        private static string Says(string id) => HelpPage.Words(PaperMenu.Words, Config, id);

        [Test]
        public void EveryAnswerIsThereAndFits()
        {
            CollectionAssert.IsSubsetOf(new[] { "elements", "break", "arts", "grow", "rooms" }, HelpPage.Questions.Select(q => q.Id));
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, MenuPagesPlaces.All().ToArray());
                menu.Player.WithMenuPages();
                menu.Player.WithSocial();
                menu.Start();
                Assert.IsTrue(menu.Tap("Tabs/Menu"));
                menu.Pass(1000);
                Assert.IsTrue(menu.Tap("Column/Help"), "a button leads there");
                menu.Pass(1000);
                foreach (var (id, _) in HelpPage.Questions)
                {
                    StringAssert.EndsWith("?", menu.Part("Help/" + id).Text);
                    Assert.AreEqual(Says(id), menu.Part("Words/" + id).Text);
                    StringAssert.DoesNotContain("{", Says(id));
                    Assert.Less(Says(id).Length, 330, id + ": a short answer");
                    var words = menu.Pieces.Single(p => p.Id == "Words/" + id);
                    Assert.IsTrue(Letters.Fit(words, menu.Look), name + " " + id);
                    Assert.Less(words.Box.Bottom, menu.Pieces.First(p => p.Id == "Help/" + id).Box.Bottom - 20, id);
                }
            }
        }

        /// <summary>Every pair of the fight has its row, and no other.</summary>
        [Test]
        public void Elements()
        {
            using var menu = new PaperMenu(MenuPagesPlaces.All().ToArray());
            menu.Player.WithMenuPages();
            menu.Player.WithSocial();
            menu.Start();
            menu.Desk.Go(MenuPagesPlaces.Help);
            menu.Pass(1000);
            var said = menu.Ids.Where(i => i.StartsWith("Beats/", StringComparison.Ordinal) && i.EndsWith("/A", StringComparison.Ordinal)).Select(i => i[..^2])
                .Select(row => (menu.Part(row + "/A").Icon, menu.Part(row + "/B").Icon, menu.Part(row + "/NameA").Text + " " + menu.Part(row + "/Word").Text + " " + menu.Part(row + "/NameB").Text)).ToArray();
            CollectionAssert.AreEqual(new[] { ("fire", "earth", "Fire beats Earth"), ("earth", "water", "Earth beats Water"), ("water", "fire", "Water beats Fire"), ("light", "dark", "Light beats Dark"), ("dark", "light", "Dark beats Light") }, said);
            CollectionAssert.AreEqual(Config.Combat.Elements.Beats.Select(p => p.Attacker.ToString().ToLowerInvariant() + p.Target.ToString().ToLowerInvariant()), said.Select(s => s.Item1 + s.Item2), "what the fight reads");
            StringAssert.Contains("20% more damage", Says("elements"));
            StringAssert.Contains("20% less", Says("elements"));
            Assert.AreEqual((12_000, 8_000), (Config.Combat.Elements.AdvantageBp, Config.Combat.Elements.DisadvantageBp));
        }

        [Test]
        public void ArtsAndFight()
        {
            // Two swipes and three: what an awakened hero can hold.
            var actions = Config.Combat.Actions;
            Assert.IsTrue(Config.Combat.Gauge.MaxAwakened >= actions.SuperArts.GaugeCost && Config.Combat.Gauge.Max < actions.TrueArts.GaugeCost);
            Assert.Greater(Config.Combat.Ether.GaugePerOrb, 0, "hits fill them");
            Assert.IsTrue(Config.Tables.UnitTable.All.Any(u => u.Gauge != null), "some heroes help to fill them");
            StringAssert.Contains(PaperMenu.Words.Name("true_arts"), Says("arts"));
            StringAssert.Contains(PaperMenu.Words.Name("super_arts"), Says("arts"));
            Assert.AreEqual(3, Readiness.ArtsLevel(Full()));
            Assert.IsTrue(Config.Tables.UnitTable.All.All(u => u.Skill != null), "a tap on a card");

            static Sim.UnitState Full()
            {
                var unit = Impact.Tests.Fights.Start(1).State.Units[0];
                unit.Gauge.Milli = unit.Gauge.MaxMilli;
                return unit;
            }
        }

        [Test]
        public void Break()
        {
            StringAssert.Contains($"for {Config.Bosses.BrokenMs / 1000} seconds and takes {Config.Combat.Damage.BrokenBp / 100 - 100}% more", Says("break"));
            StringAssert.Contains($"with {Config.Bosses.OrbsToCast} of them", Says("break"));
            CollectionAssert.Contains(Config.Bosses.CastCancelledBy, CastCanceller.Broken);
            Assert.IsTrue(Config.Tables.BossTable.All.All(b => b.BreakBar > 0), "a boss has a second bar");
            var skills = Config.Tables.SkillTable.All;
            Assert.IsTrue(skills.Where(s => s.Kind == ActionKind.Basic).All(s => s.BreakValue == 0), "the help says Skills, Arts and some items");
            Assert.IsTrue(skills.Any(s => s.Kind == ActionKind.Equipment && s.BreakValue > 0) && skills.Any(s => s.Kind == ActionKind.Equipment && s.BreakValue == 0));
        }

        [Test]
        public void GrowRoomsEnergy()
        {
            StringAssert.Contains($"counts {Config.Growth!.Xp.SameElementBp / 100 - 100}% more", Says("grow"));
            StringAssert.Contains("or a Bond Stone", Says("grow"));
            var opens = Config.Story!.Unlocks.Single(u => u.Feature == UnlockFeature.Coop);
            Assert.IsTrue(opens.Chapter == null && opens.Rank == null && opens.Unit == null && opens.Closed == null, "nothing but the stage");
            StringAssert.EndsWith("won " + PaperMenu.Words.Name("stage." + opens.Stage) + ".", Says("rooms"));
            StringAssert.Contains($"Up to {Config.Combat.Battle.UnitsPerParty} players", Says("rooms"));
            Assert.AreEqual(180_000, Config.Energy.RegenMs);
            StringAssert.Contains("every 3 minutes", Says("energy"));
            StringAssert.Contains($"first {Config.Energy.FreeStoryDays} days", Says("energy"));
            var stages = Config.Tables.StageTable.All;
            Assert.Greater(stages.Count(s => s.Energy > 0), stages.Count * 2 / 3, "most stages cost energy");
        }
    }
}
