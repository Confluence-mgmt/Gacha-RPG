using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.UiKit;
using Game.UiKit.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;
using static Game.AutoSettings.Tests.FakeAutos;
using ActionSlot = Game.Sim.ActionSlot;
using AutoArts = Game.Sim.AutoArts;
using AutoCondition = Game.Sim.AutoCondition;

namespace Game.AutoSettings.Tests
{
    /// <summary>T-192: the player says when Auto uses what.</summary>
    public sealed class AutoPageTests
    {
        private static readonly string[] Rows = { "Skill", "Arts", "Equip1", "Equip2", "Equip3" };
        private static readonly string TrueArts = PaperMenu.Words.Name("true_arts"), SuperArts = PaperMenu.Words.Name("super_arts");
        private Dictionary<long, BattleAuto> _saved = new Dictionary<long, BattleAuto>();

        [SetUp]
        public void Nothing() => _saved = new Dictionary<long, BattleAuto>();

        private PaperMenu Make(Glass? glass = null, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, UnitPlaces.All().Append(UnitAutos.Place()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems().WithAutos(_saved);
            menu.Player.Wears(101, 0, 301);
            menu.Player.Wears(101, 1, 305);
            with?.Invoke(menu.Player);
            menu.Start();
            return menu;
        }

        private PaperMenu Open(long unit = 101, Action<FakePlayer>? with = null)
        {
            var menu = Make(null, with);
            menu.Desk.Go(UnitPlaces.Auto, unit);
            menu.Pass(1000);
            return menu;
        }

        private static void Tap(PaperMenu menu, params string[] ids)
        {
            foreach (var id in ids)
            {
                Assert.IsTrue(menu.Tap(id), id);
                menu.Pass(400);
            }
        }

        /// <summary>What stands in the row of a place: the name, the choice that is on, and the sentence.</summary>
        private static string Row(PaperMenu menu, string row) => menu.Part(row + "/Name").Text + " | " +
            string.Join("+", new[] { "On", "Boss", "Off" }.Where(c => menu.Has(row + "/" + c) && (menu.Part(row + "/" + c).State == State.Selected || menu.Part(row + "/" + c).Part == "name-plate")).Select(c => menu.Part(row + "/" + c).Text)) + " | " + menu.Part(row + "/Says").Text;

        /// <summary>A rule as a player reads it, from the left to the right.</summary>
        private static string Sentence(PaperMenu menu, int rule) => string.Join(" ", new[] { "When", "If", "Value", "Level", "Use", "Do" }.Select(p => "Rule/" + rule + "/" + p).Where(menu.Has).Select(id => menu.Part(menu.Has(id + "/Word") ? id + "/Word" : id).Text));

        private static string[] Choices(PaperMenu menu) => menu.Ids.Where(id => id.StartsWith("Choice/", StringComparison.Ordinal)).Select(id => menu.Part(id).Text!).ToArray();

        /// <summary>Done when 2: from the page of the hero, every setting with a sentence, and a beginning that nobody has to touch.</summary>
        [Test]
        public void FromTheHeroWithASensibleBeginning()
        {
            using var menu = Make();
            menu.Desk.Go(new UnitPage(101));
            menu.Pass(1000);
            Tap(menu, UnitPlaces.Auto);
            menu.Pass(1000);
            Assert.AreEqual("Kaeda Voss", menu.Part("Speech").Text);
            Assert.AreEqual("I know what to do. Change only what you like.", menu.Part("Speech").Text2);
            CollectionAssert.AreEqual(new[]
            {
                "Skill | On | As soon as it is ready.", "Arts | On | As soon as it is ready.", "Breach Spear | On | As soon as it is ready.", "Powder Horn | On | As soon as it is ready.",
                "Item 3: empty |  | Give this hero an item, then Auto can use it.",
            }, Rows.Select(r => Row(menu, r)).ToArray());
            Assert.AreEqual((State.Normal, State.Selected, State.Normal), (menu.Part("Kind/0").State, menu.Part("Kind/1").State, menu.Part("Kind/2").State), TrueArts + ", as the config says");
            Assert.IsFalse(menu.Has("Rule/0/If"));
            StringAssert.StartsWith("None is needed.", menu.Part("Rules/Says").Text!);
            Assert.IsFalse(menu.Has("Reset"), "there is nothing to take back");
            Assert.IsEmpty(_saved, "looking changes nothing");
            // What the page says is what a fight does with a hero of whom the server has nothing.
            var modes = AutoFromConfig.NewUnitModes(PaperMenu.Config.Combat.Auto);
            CollectionAssert.AreEqual(modes, AutoPlan.Beginning(PaperMenu.Config).Modes);

            Tap(menu, "Back");
            menu.Pass(1000);
            Assert.AreEqual("Kaeda Voss", menu.Part("Name").Text);
        }

        /// <summary>One tap, one request, and the page shows what the server took. Another visit and another phone show the same.</summary>
        [Test]
        public void EachTapIsKept()
        {
            using (var menu = Open())
            {
                menu.Hold = true;
                menu.Tap("Skill/Off");
                menu.Pass(100);
                Assert.AreEqual("Skill | On | As soon as it is ready.", Row(menu, "Skill"), "only when the server said so");
                menu.Hold = false;
                menu.Pass(300);
                Assert.AreEqual("Skill | Off | Only when you tap it.", Row(menu, "Skill"));
                Tap(menu, "Arts/Boss", "Kind/2", "Equip2/Boss");
                StringAssert.Contains("your way", menu.Part("Speech").Text2!);
                CollectionAssert.AreEqual(new[] { (int)AutoMode.Off, (int)AutoMode.BossOnly, (int)AutoMode.On, (int)AutoMode.BossOnly, (int)AutoMode.On }, _saved[101].Modes);
                Assert.AreEqual((int)AutoArts.SuperArts, _saved[101].Arts);
                var calls = menu.Server.Calls.Count(c => c == "SaveAutoSettings");
                Assert.AreEqual(4, calls);
                Tap(menu, "Arts/Boss", "Kind/2");
                Assert.AreEqual(calls, menu.Server.Calls.Count(c => c == "SaveAutoSettings"), "it is so already");
            }
            using var again = Open();
            Assert.AreEqual("Skill | Off | Only when you tap it.", Row(again, "Skill"));
            Assert.AreEqual(State.Selected, again.Part("Kind/2").State);
            Assert.AreEqual(1, _saved.Count, "nobody else was changed");

            // Changed one after the other until all is as in the beginning: then the server has nothing any more.
            Tap(again, "Skill/On", "Arts/On", "Kind/1", "Equip2/On");
            Assert.IsEmpty(_saved);
            Assert.IsFalse(again.Has("Reset"));
        }

        /// <summary>Done when 3: each rule reads as a sentence, and each of its words is a choice to tap.</summary>
        [Test]
        public void Sentences()
        {
            using var menu = Open();
            Tap(menu, "Add");
            CollectionAssert.AreEqual(new[]
            {
                "an enemy is Broken", "the boss has many orbs", "this hero is low on health", "anyone is low on health", "this hero has enough gauge", "a certain wave is there", "there are many enemies", "this hero is healthy",
                "an enemy has an ailment",
            }, Choices(menu));
            Tap(menu, "Choice/3");
            CollectionAssert.AreEqual(new[] { "Skill", "Arts", TrueArts, SuperArts, "Breach Spear", "Powder Horn" }, Choices(menu), "only what the hero has now");
            Assert.IsEmpty(_saved, "half a rule is none");
            Tap(menu, "Choice/5");
            Assert.AreEqual("When anyone is under 50% health then use Powder Horn", Sentence(menu, 0));
            Assert.AreEqual("Powder Horn | By rule 1 | It waits for its rule.", Row(menu, "Equip2"));
            Assert.AreEqual(("1 of 5", "Rule 1"), (menu.Part("Rules/Count").Text, menu.Part("Rule/0/Number").Text));
            StringAssert.StartsWith("Your rules come first.", menu.Part("Speech").Text2!);

            // Each word for itself.
            Tap(menu, "Rule/0/Value");
            CollectionAssert.AreEqual(Enumerable.Range(1, 9).Select(i => i * 10 + "% health").ToArray(), Choices(menu));
            Tap(menu, "Choice/2", "Rule/0/Do", "Choice/0");
            Assert.AreEqual("When anyone is under 30% health then use Skill", Sentence(menu, 0));
            Tap(menu, "Rule/0/If", "Choice/2");
            Assert.AreEqual("When this hero is under 30% health then use Skill", Sentence(menu, 0), "the same kind of number stays");

            // Every condition there is, as the sim gets it and as the player reads it.
            foreach (var (choice, text, value) in new[]
            {
                (0, "When an enemy is Broken then use Skill", 0L), (1, "When the boss has 5+ orbs then use Skill", 5), (4, "When this hero has 100+ gauge then use Skill", 100_000), (5, "When the fight is at wave 3 then use Skill", 3),
                (6, "When there are 2+ enemies then use Skill", 2), (7, "When this hero has 80%+ health then use Skill", 8000), (8, "When an enemy has Burn then use Skill", Game.Sim.AutoRule.StatusValue(Game.Sim.StatusKind.Burn, 1)),
            })
            {
                Tap(menu, "Rule/0/If", "Choice/" + choice);
                Assert.AreEqual(text, Sentence(menu, 0));
                Assert.AreEqual(((int)Conditions()[choice], value, (int)ActionSlot.Skill), (_saved[101].Rules[0].Condition, _saved[101].Rules[0].Value, _saved[101].Rules[0].Action));
            }
            Tap(menu, "Rule/0/If", "Choice/1", "Rule/0/Value", "Choice/0");
            Assert.AreEqual("When the boss has 1+ orbs then use Skill", Sentence(menu, 0));
            Tap(menu, "Rule/0/If", "Choice/0");
            Assert.IsFalse(menu.Has("Rule/0/Value"), "there is nothing to choose");

            // Closing a window leaves everything as it was.
            var before = Said(_saved[101]);
            Tap(menu, "Rule/0/If", "Close", "Rule/0/Do", "Close", "Add", "Close", "Add", "Choice/1", "Close");
            Assert.AreEqual(before, Said(_saved[101]));
        }

        private static AutoCondition[] Conditions() => PaperMenu.Config.Combat.Auto.Conditions.Select(AutoFromConfig.ConditionOf).ToArray();

        private static string Said(BattleAuto auto) => string.Join(",", auto.Modes) + " " + auto.Arts + " " + string.Join(";", auto.Rules.Select(r => r.Condition + ":" + r.Value + ":" + r.Action));

        /// <summary>With a rule, On and Boss only are the same in the fight. So one button stands for both, and it keeps what was set before.</summary>
        [Test]
        public void ARuleBeatsTheSwitch()
        {
            using var menu = Open();
            Tap(menu, "Arts/Boss", "Add", "Choice/0", "Choice/3");
            Assert.AreEqual("Arts | By rule 1 | It waits for its rule.", Row(menu, "Arts"));
            Assert.IsFalse(menu.Has("Arts/Boss") || menu.Has("Kind/0"));
            Assert.IsFalse(menu.Tap("Arts/On"), "it says how it is and is no button");
            Assert.AreEqual((int)AutoMode.BossOnly, _saved[101].Modes[1], "for the day the rule goes");
            Tap(menu, "Arts/Off");
            Assert.AreEqual("Arts | Off | Its rule rests too.", Row(menu, "Arts"));
            Assert.AreEqual("It rests: this is Off above.", menu.Part("Rule/0/Rests").Text);
            Tap(menu, "Arts/On", "Rule/0/Drop");
            Assert.AreEqual("Arts | On | As soon as it is ready.", Row(menu, "Arts"));

            Tap(menu, "Skill/Off", "Arts/Off", "Equip1/Off", "Equip2/Off");
            Assert.AreEqual("Then I wait for your taps.", menu.Part("Speech").Text2);
        }

        /// <summary>The top rule wins, so the order is the player's. Five is the end, and the page says so.</summary>
        [Test]
        public void TheOrderIsMine()
        {
            using var menu = Open();
            foreach (var (condition, action) in new[] { (0, 3), (3, 0), (4, 2), (2, 5), (5, 4) }) Tap(menu, "Add", "Choice/" + condition, "Choice/" + action);
            var rules = new[]
            {
                "When an enemy is Broken then use " + SuperArts, "When anyone is under 50% health then use Skill", "When this hero has 100+ gauge then use " + TrueArts,
                "When this hero is under 50% health then use Powder Horn", "When the fight is at wave 3 then use Breach Spear",
            };
            CollectionAssert.AreEqual(rules, Enumerable.Range(0, 5).Select(i => Sentence(menu, i)).ToArray());
            Assert.AreEqual(("5 of 5", "off"), (menu.Part("Rules/Count").Text, menu.Part("Add").Tint));
            Tap(menu, "Add");
            StringAssert.Contains("5 rules", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Tap(menu, "Close");

            Assert.AreEqual("off", menu.Part("Rule/0/Up").Tint, "it is at the top");
            Tap(menu, "Rule/4/Up", "Rule/3/Up", "Rule/1/Drop");
            CollectionAssert.AreEqual(new[] { rules[0], rules[4], rules[2], rules[3] }, Enumerable.Range(0, 4).Select(i => Sentence(menu, i)).ToArray());
            Assert.IsFalse(menu.Has("Rule/4/If"));
            CollectionAssert.AreEqual(new[] { ActionSlot.SuperArts, ActionSlot.Equip1, ActionSlot.TrueArts, ActionSlot.Equip2 }.Select(a => (int)a).ToArray(), _saved[101].Rules.Select(r => r.Action).ToArray());
            Assert.AreEqual("Skill | On | As soon as it is ready.", Row(menu, "Skill"), "its rule is gone");

            // All of it back, after a question.
            Tap(menu, "Reset", "Close");
            Assert.AreEqual(4, _saved[101].Rules.Length);
            Tap(menu, "Reset", "Yes");
            Assert.IsEmpty(_saved);
            Assert.IsFalse(menu.Has("Rule/0/If"));
        }

        /// <summary>A rule that cannot do anything now says why, and the place it is for goes on as it is set. So it is in the fight.</summary>
        [Test]
        public void ARuleThatRests()
        {
            _saved[105] = new BattleAuto
            {
                Modes = new[] { (int)AutoMode.Off, (int)AutoMode.On, (int)AutoMode.On, (int)AutoMode.On, (int)AutoMode.On },
                Arts = (int)AutoArts.SuperArts,
                Rules = new[] { Rule(AutoCondition.EnemyBroken, 0, ActionSlot.Skill), Rule(AutoCondition.OwnHealthUnder, 3700, ActionSlot.SuperArts), Rule(AutoCondition.WaveIs, 1, ActionSlot.Equip2), Rule(AutoCondition.EnemyHasStatus, Game.Sim.AutoRule.StatusValue(Game.Sim.StatusKind.Bleed, 2), ActionSlot.Arts) },
            };
            using var menu = Open(105); // no star of awakening yet, and nothing worn
            Assert.AreEqual("It rests: this is Off above.", menu.Part("Rule/0/Rests").Text);
            Assert.AreEqual("Skill | Off | Its rule rests too.", Row(menu, "Skill"));
            Assert.AreEqual("It rests: this hero does not have these Arts yet.", menu.Part("Rule/1/Rests").Text);
            Assert.AreEqual("When this hero is under 37% health then use " + SuperArts, Sentence(menu, 1), "also a number that is not in our list");
            Assert.AreEqual("It rests: no item is there.", menu.Part("Rule/2/Rests").Text);
            Assert.AreEqual("When an enemy has Bleed 2+ then use Arts", Sentence(menu, 3));
            Assert.IsFalse(menu.Has("Rule/3/Rests"));
            Assert.AreEqual("Arts | By rule 4 | It waits for its rule.", Row(menu, "Arts"));
            Assert.IsFalse(menu.Has("Kind/0"), "it has one kind of Arts, so there is no choice");
            Tap(menu, "Rule/1/Value");
            Assert.IsTrue(Enumerable.Range(0, 9).All(i => menu.Part("Choice/" + i).State != State.Selected));
            Tap(menu, "Close", "Rule/0/Do");
            CollectionAssert.AreEqual(new[] { "Skill", "Arts" }, Choices(menu));
            Tap(menu, "Close", "Rule/3/Drop");
            Assert.AreEqual("Arts | On | As soon as it is ready.", Row(menu, "Arts"), "a rule that rests holds nothing back");
        }

        /// <summary>Other heroes have less to choose from, and what is chosen for them follows the rule of the fight.</summary>
        [Test]
        public void WhatAHeroCannotDo()
        {
            var config = PaperMenu.Config;
            var unit = config.Tables.UnitTable.FindById("u01");
            var young = new AutoBook(config, unit, (int)Game.Config.Tier.Star5, new string?[3]);
            CollectionAssert.AreEqual(new[] { AutoArts.Arts }, young.Arts);
            Assert.AreEqual(AutoArts.Arts, young.ArtsNow(AutoArts.SuperArts));
            CollectionAssert.AreEqual(new long[] { 25_000, 50_000, 75_000, 100_000 }, young.Values(AutoCondition.OwnGaugeAtLeast));
            var grown = new AutoBook(config, unit, (int)Game.Config.Tier.Awakened, new string?[] { "eq_clapper_spear", null, null });
            CollectionAssert.AreEqual(new[] { ActionSlot.Skill, ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts, ActionSlot.Equip1 }, grown.Actions);
            Assert.AreEqual(300_000, grown.Values(AutoCondition.OwnGaugeAtLeast).Last());
            CollectionAssert.AreEqual(new[] { Game.Sim.StatusKind.Burn, Game.Sim.StatusKind.Bleed, Game.Sim.StatusKind.Paralysis, Game.Sim.StatusKind.Freeze }.Select(kind => Game.Sim.AutoRule.StatusValue(kind, 1)).OrderBy(value => value),
                grown.Values(AutoCondition.EnemyHasStatus), "what the ten bring; Poison is only what enemies do");

            // Whatever can be chosen, the server takes, and it begins with a number that can be chosen.
            var limits = RulesFromConfig.Make(config).Auto;
            foreach (var condition in grown.Conditions)
            {
                CollectionAssert.Contains(grown.Values(condition), grown.FirstValue(condition));
                foreach (var value in grown.Values(condition))
                    Assert.AreEqual(AutoProblem.None, AutoCheck.Find(limits, new AutoSetup { Rules = new[] { new Game.Sim.AutoRule { Condition = condition, Value = value, Action = ActionSlot.Skill } } }), condition + " " + value);
            }
        }

        /// <summary>What goes wrong is said, and the page shows how it really is.</summary>
        [Test]
        public void WhenSomethingFails()
        {
            using (var menu = Open(999))
            {
                Assert.IsTrue(menu.Has("Gone"));
                Assert.IsFalse(menu.Has("Skill/On"));
                Tap(menu, "Back");
            }
            using (var menu = Open())
            {
                menu.Player.Units.RemoveAll(u => u.Id == 101); // used up on another phone
                Tap(menu, "Skill/Off");
                Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
                Tap(menu, "Close");
                Assert.IsTrue(menu.Has("Gone"));
                Assert.IsEmpty(_saved);
            }
            using (var menu = Open())
            {
                menu.Server.Offline = true;
                Tap(menu, "Skill/Off");
                Assert.AreEqual("Skill | On | As soon as it is ready.", Row(menu, "Skill"));
                menu.Server.Offline = false;
                Tap(menu, "Yes");
                Assert.AreEqual("Skill | Off | Only when you tap it.", Row(menu, "Skill"));
            }
            // Before the answer is there, nothing can be changed.
            using (var menu = Make())
            {
                menu.Hold = true;
                menu.Desk.Go(UnitPlaces.Auto, 101L);
                menu.Pass(1000);
                Assert.IsFalse(menu.Has("Skill/On"));
                Assert.AreEqual(State.Loading, menu.Part("Skill").State);
                menu.Hold = false;
                menu.Pass(1000);
                Assert.IsTrue(menu.Has("Skill/On"));
            }
        }

        /// <summary>Another phone was faster. The tap changes nothing, the player reads why and sees how it is, and the next tap counts.</summary>
        [Test]
        public void AnotherPhoneWasFaster()
        {
            using var menu = Open();
            _saved[101] = new BattleAuto { Modes = new[] { 1, 1, 1, 1, 1 }, Rules = new[] { Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill) } };
            Tap(menu, "Equip1/Off");
            StringAssert.Contains("another phone", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Assert.AreEqual(1, _saved[101].Rules.Length, "their rule is still there");
            Tap(menu, "Close");
            Assert.AreEqual("When the fight is at wave 2 then use Skill", Sentence(menu, 0));
            Tap(menu, "Equip1/Off");
            Assert.AreEqual((1, (int)AutoMode.Off), (_saved[101].Rules.Length, _saved[101].Modes[2]));

            // A rule that goes, or gives way to another, while the window for it is open.
            foreach (var part in new[] { "If", "Value", "Do" })
                foreach (var after in new[] { new BattleAutoRule[0], new[] { Rule(AutoCondition.EnemyBroken, 0, ActionSlot.Arts) } })
                {
                    _saved[101] = new BattleAuto { Modes = new[] { 1, 1, 1, 1, 1 }, Rules = new[] { Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill) } };
                    menu.Desk.Refresh();
                    menu.Pass(300);
                    Tap(menu, "Rule/0/" + part);
                    _saved[101] = new BattleAuto { Modes = new[] { 1, 1, 1, 1, 1 }, Rules = after };
                    menu.Desk.Refresh(); // the app came back to the front
                    menu.Pass(300);
                    Tap(menu, "Choice/0");
                    Assert.IsNull(menu.Desk.PopUp, part);
                    CollectionAssert.AreEqual(after, _saved[101].Rules);
                    Assert.IsEmpty(menu.Faults);
                }
        }

        /// <summary>
        /// A newer config allows less than what was saved. The server takes no plan with such a rule in it, whatever was changed: so with two of them the player could change nothing
        /// any more, not even drop one. Each says that it is out, can be replaced, and goes with the next change.
        /// </summary>
        [TestCase("Rule/0/Value")]
        [TestCase("Rule/1/Drop")]
        [TestCase("Equip2/Off")]
        public void WhatTheConfigForbidsLocksNothing(string tap)
        {
            var good = Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill);
            _saved[101] = new BattleAuto { Modes = new[] { 1, 1, 1, 1, 1 }, Rules = new[] { Rule(AutoCondition.OwnHealthUnder, 20_000, ActionSlot.Arts), Rule(AutoCondition.OwnHealthUnder, 30_000, ActionSlot.Equip1), good } };
            using var menu = Open();
            Assert.AreEqual(menu.Part("Rule/0/Rests").Text, menu.Part("Rule/1/Rests").Text);
            StringAssert.StartsWith("It rests:", menu.Part("Rule/0/Rests").Text);
            Assert.IsFalse(menu.Has("Rule/2/Rests"));
            Tap(menu, tap);
            if (tap.EndsWith("Value")) Tap(menu, "Choice/0");
            Assert.IsNull(menu.Desk.PopUp, "nothing was refused");
            var rules = _saved[101].Rules;
            Assert.AreEqual((good.Condition, good.Value, good.Action), (rules.Last().Condition, rules.Last().Value, rules.Last().Action), "the good one stays");
            Assert.AreEqual(tap.EndsWith("Value") ? 2 : 1, rules.Length);
            Assert.IsFalse(menu.Has("Rule/0/Rests"));
        }

        /// <summary>The player is choosing the fifth rule while another phone brings it: he hears that all places are taken.</summary>
        [Test]
        public void TheFifthPlaceIsTakenMeanwhile()
        {
            var rules = Enumerable.Range(1, 4).Select(i => Rule(AutoCondition.OwnHealthUnder, 1000 * i, ActionSlot.Skill)).ToArray();
            _saved[101] = new BattleAuto { Modes = new[] { 1, 1, 1, 1, 1 }, Rules = rules };
            using var menu = Open();
            Tap(menu, "Add", "Choice/0");
            _saved[101] = new BattleAuto { Modes = new[] { 1, 1, 1, 1, 1 }, Rules = rules.Append(Rule(AutoCondition.EnemyBroken, 0, ActionSlot.Arts)).ToArray() };
            menu.Desk.Refresh();
            menu.Pass(300);
            Tap(menu, "Choice/0");
            Assert.AreEqual(5, _saved[101].Rules.Length);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.AddFullSays, ("most", 5)), (menu.Desk.PopUp as MessagePopUp)?.Says);
        }

        /// <summary>The defense in the Arena keeps what it had until it is saved again, also after everything was put back: just then the player has to know it.</summary>
        [Test]
        public void AfterResetTheDefenseIsStillSpokenOf()
        {
            using var menu = Open();
            Assert.IsFalse(menu.Has("Defense"), "nothing was ever changed");
            Tap(menu, "Skill/Off");
            Assert.IsTrue(menu.Has("Defense"));
            Tap(menu, "Reset", "Yes");
            Assert.IsEmpty(_saved);
            Assert.IsFalse(menu.Has("Reset"));
            Assert.IsTrue(menu.Has("Defense"));
        }

        /// <summary>Done when 5, all the way: what is set on the page of the hero goes to the server with the next stage, and the fight here has it.</summary>
        [Test]
        public void TheNextStageHasIt()
        {
            var (settings, open) = (QuestFight.Settings, QuestFight.Open);
            var fights = new List<Game.BattleView.FightOrder>();
            try
            {
                QuestFight.Settings = new KeptAutos();
                QuestFight.Open = order =>
                {
                    fights.Add(order);
                    return true;
                };
                using var menu = new PaperMenu(Quests.Tests.ScreenshotTests.Everything().Where(p => p.Id != UnitPlaces.Tab).Concat(UnitPlaces.All()).Append(UnitAutos.Place()).ToArray());
                var calls = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Player.WithUnits().WithGear().WithItems().WithAutos(_saved);
                menu.Player.Energy.Points = 100;
                menu.Start();
                menu.Desk.Go(UnitPlaces.Auto, 101L);
                menu.Pass(1000);
                Tap(menu, "Add", "Choice/0", "Choice/0", "Arts/Off");
                menu.Desk.Go(QuestPlaces.Quests);
                menu.Pass(1000);
                Tap(menu, "Stage/" + QuestCalls.Next);
                menu.Pass(1000);
                Tap(menu, MenuFrame.Main);
                var sent = calls.Started.Single();
                var at = Array.IndexOf(sent.Units, 101L);
                Assert.AreEqual(Said(_saved[101]), Said(sent.Auto[at]!));
                Assert.IsTrue(sent.Auto.Where((_, i) => i != at).All(a => a == null), "nobody else has anything");
                var hero = fights.Single().Party[at].Auto;
                Assert.AreEqual((AutoMode.Off, ActionSlot.Skill), (hero.Modes[1], hero.Rules.Single().Action));
            }
            finally
            {
                (QuestFight.Settings, QuestFight.Open) = (settings, open);
            }
        }

        /// <summary>
        /// The question that every page with Battle asks gets no answer. A server from before it knows no settings, so nobody has any: no word and no wait.
        /// A lost line is told, and the next taps ask once more and begin the fight: none begins with other settings than the player chose.
        /// </summary>
        [TestCase(FakeServer.Accident.UnknownCall)]
        [TestCase(FakeServer.Accident.LostOnTheWay)]
        public void NoAnswerLocksNoFight(FakeServer.Accident accident)
        {
            var (settings, open) = (QuestFight.Settings, QuestFight.Open);
            try
            {
                QuestFight.Settings = new KeptAutos();
                QuestFight.Open = _ => true;
                using var menu = new PaperMenu(Quests.Tests.ScreenshotTests.Everything());
                var calls = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Player.Energy.Points = 100;
                menu.Start();
                menu.Desk.Go(QuestPlaces.Quests);
                menu.Pass(1000);
                menu.Server.Accidents.Enqueue(FakeServer.Accident.None); // the config
                for (var i = 0; i < 10; i++) menu.Server.Accidents.Enqueue(accident); // a lost line is tried again a few times, quietly
                Tap(menu, "Stage/" + QuestCalls.Next);
                menu.Pass(1000);
                Assert.Less(menu.Server.Accidents.Count, 10, "it asked");
                menu.Server.Accidents.Clear(); // the line is back
                Assert.AreEqual(accident == FakeServer.Accident.UnknownCall, menu.Desk.PopUp == null);
                if (menu.Desk.PopUp != null)
                {
                    Tap(menu, MenuFrame.Close, MenuFrame.Main);
                    Assert.IsEmpty(calls.Started, "this tap asks once more");
                }
                Tap(menu, MenuFrame.Main);
                Assert.IsTrue(calls.Started.Single().Auto.All(a => a == null));
            }
            finally
            {
                (QuestFight.Settings, QuestFight.Open) = (settings, open);
            }
        }

        /// <summary>The button on the page of the hero: dull and with a word while it is switched off, and not there when nobody brings the page.</summary>
        [Test]
        public void TheButtonOfTheHero()
        {
            using (var menu = Make(null, p => p.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "AutoSettings", Text = "Back soon." })))
            {
                menu.Desk.Go(new UnitPage(101));
                menu.Pass(1000);
                Assert.AreEqual("off", menu.Part(UnitPlaces.Auto).Tint);
                Tap(menu, UnitPlaces.Auto);
                StringAssert.Contains("Back soon.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            }
            using var alone = new PaperMenu(UnitPlaces.All().ToArray());
            alone.Player.WithUnits().WithGear();
            alone.Start();
            alone.Desk.Go(new UnitPage(101));
            alone.Pass(1000);
            Assert.IsFalse(alone.Has(UnitPlaces.Auto));
        }

        /// <summary>
        /// Done when 5, on the phone: what a start sends for each hero. It is loaded before, for the whole box, because the team can still change on
        /// that page. What was there before stays until the new answer has come, and a question that fails is told by whoever asked.
        /// </summary>
        [Test]
        public void ForAStart()
        {
            var auto = new BattleAuto { Modes = new[] { 2, 2, 2, 2, 2 }, Rules = new[] { Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill) } };
            _saved[104] = auto;
            using var menu = Make();
            var kept = new KeptAutos();
            Assert.IsNull(kept.Of(104));
            Assert.IsTrue(kept.LoadAsync(menu.Desk).IsCompleted);
            Assert.AreEqual((Said(auto), true), (Said(kept.Of(104)!), kept.Of(101) == null));

            _saved.Remove(104); // on another phone
            _saved[101] = auto;
            menu.Server.Offline = true;
            Assert.IsTrue(kept.LoadAsync(menu.Desk).IsFaulted);
            Assert.IsNotNull(kept.Of(104));
            menu.Server.Offline = false;
            Assert.IsTrue(kept.LoadAsync(menu.Desk).IsCompleted);
            Assert.AreEqual((true, Said(auto)), (kept.Of(104) == null, Said(kept.Of(101)!)));
        }

        /// <summary>No word runs out of its place: each fits in its lines on the narrow page, also the longest names.</summary>
        [Test]
        public void EveryWordFits()
        {
            var words = PaperMenu.Words;
            foreach (var id in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).Where(id => !id.EndsWith(".", StringComparison.Ordinal)))
                Assert.IsTrue(words.HasText(id), id);
            foreach (AutoCondition condition in Enum.GetValues(typeof(AutoCondition)))
                foreach (var kind in new[] { TextIds.If, TextIds.Pick }) Assert.IsTrue(words.HasText(kind + KitWords.Key(condition)), condition.ToString());
            using var menu = Open();
            foreach (var choice in Enumerable.Range(0, 9))
            {
                Tap(menu, "Add", "Choice/" + choice, "Choice/3");
                var line = new[] { "When", "If", "Value" }.Select(p => "Rule/0/" + p).Where(menu.Has).Select(menu.Place).ToArray();
                for (var i = 1; i < line.Length; i++) Assert.LessOrEqual(line[i - 1].Right, line[i].X, choice + ": side by side");
                Assert.LessOrEqual(line.Last().Right, menu.Place("Rule/0/Drop").X, choice + ": clear of the buttons");
                foreach (var word in new[] { "If", "Value", "Do" }.Select(p => "Rule/0/" + p + "/Word").Where(menu.Has))
                    Assert.LessOrEqual(PlayerNames.Wide(menu.Part(word).Text!) * menu.Look.Role(menu.Part(word).Role!).Size, menu.Place(word).Width, menu.Part(word).Text);
                Tap(menu, "Rule/0/Drop");
            }
        }

        /// <summary>
        /// T-227: in Unity the dark at the foot of the list swallowed "then use". Wherever a finger leaves the list, and so on a phone of any height, each word
        /// stands out by 5 to 1 or more. The limit of tools/ui is 4.5.
        /// </summary>
        [TestCase("tall", 1f)]
        [TestCase("small", 1f)]
        [TestCase("tablet", 1f)]
        [TestCase("tall", 1.3f)]
        [TestCase("small", 1.3f)]
        [TestCase("tablet", 1.3f)]
        public void EveryWordOnAutoIsReadable(string name, float letters)
        {
            var before = KitFiles.LetterScale;
            try
            {
                KitFiles.LetterScale = letters;
                using var menu = Make(PaperMenu.Glasses.Single(g => g.Name == name).Glass);
                menu.Desk.Go(UnitPlaces.Auto, 101L);
                menu.Pass(1000);
                Readable("a new hero");
                Tap(menu, "Add", "Choice/3", "Choice/5", "Add", "Choice/0", "Choice/3", "Equip1/Boss", "Skill/Off");
                Readable("two rules");
                Tap(menu, "Arts/Off");
                Readable("a rule that rests");

                void Readable(string what)
                {
                    var (seen, end) = (new HashSet<string>(), -1f);
                    for (var at = 0; ; at += 6)
                    {
                        menu.Scroll(at);
                        menu.Pass(20);
                        if (menu.ListAt == end) break;
                        end = menu.ListAt;
                        // What is on its way out at an end of the list grows dark there: a hard cut looked broken to two blind judges. Each word is asked for wherever it stands between the ends.
                        var pieces = menu.Pieces.ToArray();
                        var between = pieces.Where(p => p.Window is { } w && p.Box.Y - end * letters >= w.Y + (end > 1 ? MenuFrame.SoftHigh : 0) && p.Box.Bottom - end * letters <= w.Bottom - MenuFrame.SoftHigh || p.Window == null).Select(p => p.Id).ToHashSet();
                        foreach (var (id, contrast) in ReadableWords.Of(pieces, menu.Look, end * letters).Where(w => between.Contains(w.Id)))
                        {
                            seen.Add(id);
                            Assert.GreaterOrEqual(contrast, 5, what + ", pushed up by " + end + ": " + id);
                        }
                    }
                    CollectionAssert.IsSubsetOf(new[] { "Skill/Says", "Equip3/Name", "Rules/Says", "Back/Label", "Add/Label" }, seen);
                    if (what != "a new hero") CollectionAssert.IsSubsetOf(new[] { "Rule/1/Use", "Rule/1/Do/Word", "Defense", "Reset/Label" }, seen);
                    menu.Scroll(0);
                    menu.Pass(20);
                }
            }
            finally
            {
                KitFiles.LetterScale = before;
            }
        }

        /// <summary>For our own eyes, on a machine without Unity (Units/README.md): client/Build is not in the repo.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                _saved.Clear();
                using var menu = Make(glass);
                void Shot(string screen)
                {
                    menu.Pass(1000);
                    menu.WritePieces(screen, name);
                }
                menu.Desk.Go(new UnitPage(101));
                Shot("Auto-hero");
                menu.Tap(UnitPlaces.Auto);
                Shot("Auto-new");
                Tap(menu, "Add");
                Shot("Auto-when");
                Tap(menu, "Choice/3", "Choice/5", "Rule/0/Value", "Choice/3", "Add", "Choice/0", "Choice/3", "Equip1/Boss");
                Shot("Auto");
                menu.Scroll(4000);
                Shot("Auto-foot");
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Auto")));
        }
    }
}
