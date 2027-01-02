using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Units.Tests
{
    public sealed class UnitPageTests
    {
        private static PaperMenu Open(int card, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(UnitPlaces.All().ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go("Units_list");
            menu.Pass(1000);
            menu.Tap("Card/" + card);
            menu.Pass(1000);
            return menu;
        }

        /// <summary>T-245: on the page itself a single sentence does not wrap, so it stands in the middle of its plate; two do, each with its line.</summary>
        [Test]
        public void ASingleSentenceDoesNotWrap()
        {
            var (one, two) = (0, 0);
            foreach (var unit in HeroArt.Painted)
            {
                using var menu = Open(0, p => p.Units.Single(u => u.Id == 101).Unit = unit);
                menu.Desk.Go(new UnitPage(101));
                menu.Pass(1000);
                for (var i = 0; menu.Has("Passive/" + i + "/Words"); i++)
                {
                    var words = menu.Part("Passive/" + i + "/Words");
                    var lines = words.Text!.Split('\n').Length;
                    Assert.AreEqual(lines > 1, words.On, unit + ": " + words.Text);
                    if (lines > 1) two++;
                    else one++;
                }
            }
            Assert.IsTrue(one > 10 && two > 2, one + " and " + two);
        }

        /// <summary>T-245: every passive of every hero, measured by its letters: a sentence has one line, and no plate needs three.</summary>
        [Test]
        public void EachPassiveFitsItsPlate()
        {
            var role = KitFiles.Plain().Role("small");
            var all = PaperMenu.Config.Tables.UnitTable.All.SelectMany(u => u.Passives ?? Array.Empty<string>()).Distinct().ToArray();
            Assert.Greater(all.Length, 20);
            foreach (var passive in all)
            {
                var lines = KitWords.Lines(PaperMenu.Words, PaperMenu.Config, passive).ToArray();
                Assert.That(lines.Length, Is.InRange(1, 2), passive);
                foreach (var line in lines) Assert.LessOrEqual(Letters.Width(KitWords.Sentences(PaperMenu.Words, new[] { line }), role), UnitPage.PassiveWide, line);
            }
        }

        /// <summary>T-079, done when 4: art, values and kit.</summary>
        [Test]
        public void Kit()
        {
            using var menu = Open(0, p => p.Wears(101, 0, 301));
            Assert.AreEqual("figure_u01", menu.Part("Picture/101").Art);
            Assert.AreEqual("Kaeda Voss", menu.Part("Name").Text);
            Assert.AreEqual("fire", menu.Part("Element").Icon);
            Assert.AreEqual("Lv 88", menu.Part("Level").Text);
            Assert.AreEqual("Luck 20", menu.Part("Luck").Text);
            Assert.AreEqual("Ascended", menu.Part("Tier").Text);
            Assert.AreEqual("7,400", menu.Part("Value/0").Text, "the number of the server");
            Assert.AreEqual("+56", menu.Part("Value/1/Worn").Text, "what it wears comes on top: 75% of 75");
            Assert.IsNull(menu.Part("Value/0/Worn").Text);
            Assert.AreEqual("Breach Spear", menu.Part("Worn/0/Name").Text);
            StringAssert.StartsWith("Free, up to", menu.Part("Worn/1/Name").Text!);

            // Out of the numbers of the config, which the balance moves: 280,000 bp are 2,800%.
            Skill Of(string id) => PaperMenu.Config.Tables.SkillTable.FindById(id);
            string Power(string id) => (Of(id).PowerBp!.Value / 100).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "%";
            StringAssert.StartsWith(Power("u01_skill") + " Fire damage (Physical), all in an area.", menu.Part("Skill/Words").Text!);
            Assert.AreEqual(Of("u01_skill").CooldownMs / 1000 + "s   Boss Break bar -" + Of("u01_skill").BreakValue, menu.Part("Skill/Head").Text);
            Assert.AreEqual("Arts", menu.Part("Arts/Kind").Text);
            StringAssert.StartsWith(Power("u01_arts"), menu.Part("Arts/Words").Text!);
            StringAssert.Contains("Fire damage of this unit +", menu.Part("Passive/0/Words").Text!);
            menu.Tap("Turn");
            menu.Pass(300);
            Assert.AreEqual(PaperMenu.Words.Name("true_arts"), menu.Part("Arts/Kind").Text);
            menu.Tap("Turn");
            menu.Pass(300);
            Assert.AreEqual(PaperMenu.Words.Name("super_arts"), menu.Part("Arts/Kind").Text);
            Assert.Greater(Of("u01_super").PowerBp!.Value, 10_000_000);
            StringAssert.StartsWith(Power("u01_super") + " Fire damage", menu.Part("Arts/Words").Text!);
            menu.Tap("Turn");
            menu.Pass(300);
            Assert.AreEqual("Arts", menu.Part("Arts/Kind").Text);

            // A favourite: only after the server said so.
            menu.Hold = true;
            menu.Tap("Lock");
            menu.Pass(100);
            Assert.AreEqual("Favorite", menu.Part("Lock").Text);
            menu.Hold = false;
            menu.Pass(100);
            Assert.AreEqual("Unlock", menu.Part("Lock").Text);
            Assert.IsTrue(menu.Player.Units[0].Locked);

            // The next one of the list.
            menu.Swipe("Picture/101", 1);
            menu.Pass(1000);
            Assert.AreEqual("Maren Sol", menu.Part("Name").Text);
            Assert.AreEqual("Lv 74", menu.Part("Level").Text);
            menu.Tap("Before");
            menu.Tap("Before");
            menu.Pass(1000);
            Assert.AreEqual("Lv 40", menu.Part("Level").Text, "round the end");
            menu.Tap("Turn");
            menu.Pass(300);
            StringAssert.StartsWith("Opens with: Awakened.", menu.Part("Arts/Words").Text!, "it is not there yet");

            menu.Tap("Back");
            menu.Pass(1000);
            Assert.IsTrue(menu.Part("Card/0").On, "and the list knows it");
        }

        /// <summary>T-245: each ability is called by its name, beside the plate that says its kind. In one line, and clear of what stands at its right.</summary>
        [Test]
        public void EveryAbilityHasItsName()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, UnitPlaces.All().ToArray());
                menu.Player.WithUnits().WithGear();
                var heroes = HeroArt.Painted.ToArray(); // who is not painted yet has no names for what he can do, and the plates stand alone
                for (var i = 0; i < heroes.Length; i++) menu.Player.Units.Add(new UnitInfo { Id = 500 + i, Unit = heroes[i], Tier = 4, Level = 90, Luck = 20 });
                menu.Start();
                for (var i = 0; i < heroes.Length; i++)
                {
                    var unit = PaperMenu.Config.Tables.UnitTable.FindById(heroes[i]);
                    menu.Desk.Go(new UnitPage(500 + i));
                    menu.Pass(1000);
                    Assert.AreEqual(PaperMenu.Words.Name("skill." + unit.Skill), menu.Part("Skill/Name").Text);
                    foreach (var arts in new[] { unit.Arts, unit.TrueArts, unit.SuperArts }.Where(a => a != null))
                    {
                        Assert.AreEqual(PaperMenu.Words.Name("skill." + arts), menu.Part("Arts/Name").Text, name);
                        foreach (var box in new[] { "Arts", "Skill" })
                        {
                            Piece? Of(string part) => menu.Pieces.SingleOrDefault(p => p.Id == box + part);
                            var (called, head) = (Of("/Name")!, Of("/Head")); // one that neither waits nor breaks has nothing at its right
                            Assert.IsTrue(Letters.Fit(called, menu.Look), name + " " + called.Text);
                            Assert.GreaterOrEqual(called.Box.X, menu.Place(box + "/Kind").Right, name);
                            if (head != null) Assert.LessOrEqual(called.Box.X + Letters.Width(called.Text, menu.Look.Role(called)), head.Box.Right - Letters.Width(head.Text, menu.Look.Role(head)) - 12, name + " " + called.Text + " and " + head.Text);
                            Assert.LessOrEqual(called.Box.Bottom, Of("/Words")!.Box.Y + 4, name);
                        }
                        menu.Tap("Turn");
                        menu.Pass(300);
                    }
                }
            }
        }

        /// <summary>Who he is, at a glance: how far he is awakened on a plate, red for the last step, and what he does in a team.</summary>
        [Test]
        public void HowFarAndWhatFor()
        {
            foreach (var (tier, word, tint) in new[] { (4, "Ascended", "danger"), (3, "Awakened", "title"), (2, "5 stars", "title") })
            {
                using var menu = Open(0, p => p.Units[0].Tier = tier);
                var plate = menu.Part("Tier");
                Assert.AreEqual((word, tint, "name-plate"), (plate.Text, plate.Tint, plate.Part), word);
                Assert.AreEqual("Attacker", menu.Part("Role").Text);
            }
            foreach (var unit in PaperMenu.Config.Tables.UnitTable.All) Assert.IsTrue(PaperMenu.Words.HasText(UnitCards.RoleOf + KitWords.Key(unit.Role)), unit.Id);
        }

        /// <summary>Answers for a unit that is not on the screen any more do not come onto it.</summary>
        [Test]
        public void AnswersOutOfTurn()
        {
            using var menu = Open(0);
            menu.Hold = true;
            menu.Tap("Next");
            menu.Tap("Before");
            menu.Tap("Next");
            menu.Pass(300);
            Assert.AreEqual("Maren Sol", menu.Part("Name").Text);
            Assert.IsNull(menu.Part("Value/0").Text, "nobody guesses");
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("6,700", menu.Part("Value/0").Text);
        }

        /// <summary>A unit that is gone, such as used up on another phone, and no answer from the server.</summary>
        [Test]
        public void NobodyThere()
        {
            using var menu = Open(0);
            menu.Player.Units.Clear();
            menu.Server.Offline = true;
            menu.Tap("Next");
            menu.Pass(500);
            Assert.AreEqual("Maren Sol", menu.Part("Name").Text);
            Assert.IsTrue(menu.Tap("Close"));
            menu.Pass(300);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(1000);
            Assert.AreEqual("Unit list", menu.Part("Title").Text);
            menu.Server.Offline = false;
        }

        /// <summary>Every kind of effect that the config can name has its line, also those that no unit has yet, and every number stands in it.</summary>
        [Test]
        public void AWordForEveryEffect()
        {
            var words = PaperMenu.Words;
            foreach (var skill in PaperMenu.Config.Tables.SkillTable.All)
            {
                var lines = KitWords.Lines(words, PaperMenu.Config, skill.Id);
                Assert.AreEqual((skill.PowerBp > 0 && skill.Hits.Count > 0 ? 1 : 0) + skill.Effects.Count + (skill.InStance == null ? 0 : 1), lines.Count, skill.Id);
                foreach (var line in lines)
                {
                    StringAssert.DoesNotContain("{", line);
                    StringAssert.DoesNotContain("units.", line);
                    Assert.That(line, Does.Not.Contain(" 0%").And.Not.Contain("+0"), skill.Id);
                }
            }
            void All<T>(string prefix) where T : struct, Enum
            {
                foreach (T value in Enum.GetValues(typeof(T))) Assert.IsTrue(words.HasText(prefix + KitWords.Key(value)), prefix + KitWords.Key(value));
            }
            All<EffectKind>(TextIds.Effect);
            All<EffectTarget>(TextIds.Who);
            All<PassiveMoment>(TextIds.When);
            All<AreaType>(TextIds.Area);
            All<DamageType>(TextIds.DamageKind);
            All<Game.Config.Element>(TextIds.ElementName);
            All<StatusKind>(TextIds.Status);
            All<Race>(TextIds.Race);
            All<ItemType>(TextIds.Slot);
            All<TierCall>(TextIds.TierCall);
            for (var tier = 0; tier <= (int)Tier.Ascended; tier++) Assert.IsTrue(words.HasText(TextIds.Tier + tier));
        }

        /// <summary>What a reader could not know: Bleed adds up (R37), and a gift of a passive comes once.</summary>
        [Test]
        public void SaysWhatAReaderCannotKnow()
        {
            StringAssert.Contains("Inflicts Bleed on the target, which adds up", string.Join(" ", KitWords.Lines(PaperMenu.Words, PaperMenu.Config, "u10_arts")));
            Assert.AreEqual("Arts gauge of all allies +25 at the start", KitWords.Lines(PaperMenu.Words, PaperMenu.Config, "u14_p3").Single());
            StringAssert.DoesNotContain("at the start", string.Join(" ", KitWords.Lines(PaperMenu.Words, PaperMenu.Config, "u10_skill")), "a gift of a skill comes each time");
        }

        /// <summary>T-131 and what T-130 left: the page says when a passive comes, how often, and what the burning state changes.</summary>
        [Test]
        public void WhenItComes()
        {
            var files = ConfigFiles.FromFolder(Path.Combine(PaperMenu.Repo, "config"));
            // Before the end of the list: these tests know no JSON.
            string With(string file, string rows) => files.Text(file)!.Insert(files.Text(file)!.LastIndexOf(']'), "," + rows);
            var effects = With("effects", @"
                { ""id"": ""x_call"", ""kind"": ""revive"", ""stacks"": false, ""amountBp"": 5000 }, { ""id"": ""x_gift"", ""kind"": ""gauge_gift"", ""stacks"": false, ""gauge"": 20 },
                { ""id"": ""x_light"", ""kind"": ""stance"", ""stacks"": false, ""durationMs"": 180000 }, { ""id"": ""x_lift"", ""kind"": ""stance_up"", ""stacks"": false },
                { ""id"": ""x_atk"", ""kind"": ""atk_up"", ""stacks"": false, ""amountBp"": 2500 }, { ""id"": ""x_arts"", ""kind"": ""arts_damage_up"", ""stacks"": false, ""amountBp"": 3500 }");
            var skills = With("skills", @"
                { ""id"": ""x_tank"", ""kind"": ""passive"", ""when"": ""ally_fell"", ""oncePerFight"": true, ""effects"": [{ ""effect"": ""x_call"", ""chanceBp"": 10000, ""target"": ""ally"" }, { ""effect"": ""x_gift"", ""chanceBp"": 10000, ""target"": ""self"" }] },
                { ""id"": ""x_hit"", ""kind"": ""passive"", ""when"": ""was_hit"", ""effects"": [{ ""effect"": ""x_gift"", ""chanceBp"": 5000, ""target"": ""self"" }] },
                { ""id"": ""x_fire"", ""kind"": ""passive"", ""effects"": [{ ""effect"": ""x_atk"", ""chanceBp"": 10000, ""target"": ""self"", ""stage"": 1 }, { ""effect"": ""x_arts"", ""chanceBp"": 10000, ""target"": ""self"", ""stage"": 2 }] },
                { ""id"": ""x_true"", ""kind"": ""true_arts"", ""inStance"": ""x_blow"", ""effects"": [{ ""effect"": ""x_light"", ""chanceBp"": 10000, ""target"": ""self"" }] },
                { ""id"": ""x_blow"", ""kind"": ""true_arts"", ""element"": ""fire"", ""damageType"": ""physical"", ""powerBp"": 6000000, ""breakValue"": 2000, ""area"": { ""type"": ""all"" }, ""hits"": [{ ""atTick"": 1, ""shareBp"": 10000 }],
                  ""effects"": [{ ""effect"": ""x_lift"", ""chanceBp"": 10000, ""target"": ""self"" }] }");
            var config = ConfigLoader.Load(files.With("effects", effects).With("skills", skills));
            string[] Says(string id) => KitWords.Lines(PaperMenu.Words, config, id).ToArray();

            CollectionAssert.AreEqual(new[] { "When an ally falls, once a fight: Brings one ally back with 50% of max HP", "Arts gauge of this unit +20" }, Says("x_tank"));
            // One after the other they are sentences, on the page and on an item. No full stop twice.
            Assert.AreEqual("When an ally falls, once a fight: Brings one ally back with 50% of max HP. Arts gauge of this unit +20.", KitWords.Sentences(PaperMenu.Words, Says("x_tank")));
            Assert.AreEqual("All of it. Break 5.", KitWords.Sentences(PaperMenu.Words, new[] { "All of it.", "Break 5" }));
            CollectionAssert.AreEqual(new[] { "When this unit is hit: Arts gauge of this unit +20 (50% chance)" }, Says("x_hit"));
            CollectionAssert.AreEqual(new[] { "While ignited: ATK of this unit +25%", "While ignited to stage 2: Arts damage of this unit +35%" }, Says("x_fire"));
            CollectionAssert.AreEqual(new[]
            {
                "Ignites this unit for 180s",
                "While ignited, instead: 60,000% Fire damage (Physical), all enemies. If lit, raises the flame of this unit to stage 2. Boss Break bar -2,000.",
            }, Says("x_true"));
        }

        /// <summary>T-132: whose items, of which type, how much faster and for how long.</summary>
        [Test]
        public void FasterItemsAreSaid()
        {
            var files = ConfigFiles.FromFolder(Path.Combine(PaperMenu.Repo, "config"));
            string With(string file, string rows) => files.Text(file)!.Insert(files.Text(file)!.LastIndexOf(']'), "," + rows);
            var effects = With("effects", @"{ ""id"": ""x_fast"", ""kind"": ""equipment_speed_up"", ""stacks"": false, ""amountBp"": 3500, ""durationMs"": 30000 },
                { ""id"": ""x_heal"", ""kind"": ""equipment_speed_up"", ""stacks"": false, ""amountBp"": 2000, ""equipmentType"": ""heal"" }, { ""id"": ""x_ready"", ""kind"": ""equipment_ready"", ""stacks"": false }");
            var skills = With("skills", @"{ ""id"": ""x_true"", ""kind"": ""true_arts"", ""effects"": [{ ""effect"": ""x_fast"", ""chanceBp"": 10000, ""target"": ""allies"" },
                { ""effect"": ""x_heal"", ""chanceBp"": 10000, ""target"": ""self"" }, { ""effect"": ""x_ready"", ""chanceBp"": 10000, ""target"": ""self"" }] }");
            var config = ConfigLoader.Load(files.With("effects", effects).With("skills", skills));
            var team = PaperMenu.Words.Text(TextIds.Who + "allies");
            CollectionAssert.AreEqual(new[]
            {
                "Items of " + team + " cool down 35% faster for 30s", "Heal items of this unit cool down 20% faster", "All items of this unit are ready again, once in a fight",
            }, KitWords.Lines(PaperMenu.Words, config, "x_true").ToArray());
        }

        /// <summary>T-143: at the launch the app does not speak of the tier above Awakened, and an awakened hero has all its Arts.</summary>
        [Test]
        public void NothingSaysAscended()
        {
            using var menu = Open(0, p =>
            {
                foreach (var unit in p.Units) unit.Tier = Math.Min(unit.Tier, 3);
            });
            foreach (var kind in new[] { "true_arts", "super_arts" })
            {
                menu.Tap("Turn");
                menu.Pass(300);
                Assert.AreEqual(PaperMenu.Words.Name(kind), menu.Part("Arts/Kind").Text);
                Assert.AreNotEqual(State.Disabled, menu.Part("Arts/Kind").State);
            }
            Assert.AreEqual("Awakened", menu.Part("Tier").Text);
            GrowScreenTests.SaysNothingOf("ascend", menu);
            menu.Desk.Go("Units_list");
            menu.Pass(1000);
            GrowScreenTests.SaysNothingOf("ascend", menu);
            menu.Tap("Filter");
            menu.Pass(500);
            GrowScreenTests.SaysNothingOf("ascend", menu);
        }

        /// <summary>The stars of awakening on a card: never more than there are places, also for one that ascended before the launch ended at Awakened.</summary>
        [TestCase(2, 0, 1)]
        [TestCase(3, 1, 1)]
        [TestCase(4, 2, 2)]
        public void StarsHavePlaces(int tier, int count, int places)
        {
            using var menu = new PaperMenu(UnitPlaces.All().ToArray());
            var card = UnitCards.Small(menu.Desk, FakePlayer.Unit(110, "u01", tier, 60));
            Assert.AreEqual((count, places), (card.Count, card.Max));
        }

        /// <summary>Every text there is, and a sentence for every refusal of the server.</summary>
        [Test]
        public void EveryWordIsThere()
        {
            var words = PaperMenu.Words;
            foreach (var id in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).Where(id => !id.EndsWith(".", StringComparison.Ordinal)))
                Assert.IsTrue(words.HasText(id), id);
            foreach (var code in typeof(GrowthErrorCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!).Concat(new[] { BoxErrorCodes.UnitLocked, BoxErrorCodes.UnitEquipped, BoxErrorCodes.UnitInTeam, BoxErrorCodes.TeamSameUnit, WalletErrorCodes.NotEnough }))
            {
                Assert.IsTrue(words.HasText("refused." + code), code);
                if (code != BoxErrorCodes.TeamSameUnit) Assert.IsTrue(words.HasText(TextIds.Short + code), code);
            }
        }
    }
}
