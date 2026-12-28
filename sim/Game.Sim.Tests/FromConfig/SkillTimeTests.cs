using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// Ruling R92: an ability takes the time of the recordings and strikes several times. What a player gets out of one use stays the
    /// same. Each ability of that day is used once against a boss who does nothing, and beside it the same one as it was before: one hit.
    /// What holds for any ability is asked of those that are shipped today too: their names begin with "now ".
    /// </summary>
    public class SkillTimeTests
    {
        /// <summary>Power and break before R92, typed from config/skills.json of 26 December. All of them had one hit, or none.</summary>
        private static readonly Dictionary<string, (long Power, int Break)> Before = new()
        {
            ["u01_skill"] = (320_000, 900),
            ["u01_arts"] = (1_500_000, 1_500),
            ["u01_true"] = (4_500_000, 2_500),
            ["u01_super"] = (12_000_000, 3_000),
            ["u02_skill"] = (280_000, 600),
            ["u02_true"] = (3_000_000, 2_000),
            ["u02_super"] = (10_000_000, 2_000),
            ["u04_skill"] = (300_000, 1_200),
            ["u04_arts"] = (1_500_000, 3_000),
            ["u04_true"] = (3_000_000, 4_000),
            ["u04_super"] = (10_000_000, 4_000),
            ["u05_true"] = (3_000_000, 2_000),
            ["u05_super"] = (10_000_000, 2_000),
            ["u06_skill"] = (220_000, 800),
            ["u06_arts"] = (1_800_000, 1_400),
            ["u06_true"] = (4_000_000, 2_400),
            ["u06_super"] = (11_000_000, 2_600),
        };

        /// <summary>
        /// Their own buff strengthened the whole single hit. Now it comes with the last of several and strengthens only that one, so
        /// they have more power instead. Without it they would do so much less, in basis points.
        /// </summary>
        private static readonly Dictionary<string, int> Raised = new() { ["u01_super"] = 250, ["u02_true"] = 603, ["u02_super"] = 672, ["u06_arts"] = 755, ["u06_true"] = 964, ["u06_super"] = 986 };

        private const string Now = "now ";

        private static readonly GameConfig Shipped = ConfigLoader.Load(ConfigKit.Shipped), OfThatDay = ConfigLoader.Load(ConfigKit.Before);

        private static ConfigFiles FilesOf(string id) => id.StartsWith(Now, StringComparison.Ordinal) ? ConfigKit.Shipped : ConfigKit.Before;
        private static GameConfig ConfigOf(string id) => id.StartsWith(Now, StringComparison.Ordinal) ? Shipped : OfThatDay;
        private static string Name(string id) => id.StartsWith(Now, StringComparison.Ordinal) ? id.Substring(Now.Length) : id;

        public static IEnumerable<object[]> WithHits => Before.Keys.Select(id => new object[] { id });
        public static IEnumerable<object[]> AllOfThem => WithHits.Append(new object[] { "u02_arts" }).Append(new object[] { "u05_skill" }).Append(new object[] { "u05_arts" });

        public static IEnumerable<object[]> AndThoseOfToday => AllOfThem.Concat(AbilitiesOf(Shipped.Tables.UnitTable.All).Select(id => new object[] { Now + id }));

        private static IEnumerable<string> AbilitiesOf(IEnumerable<Game.Config.Unit> units) => units.SelectMany(unit => new[] { unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts }).OfType<string>();

        [Fact]
        public void NoneIsForgotten()
        {
            string[] shipped = AbilitiesOf(OfThatDay.Tables.UnitTable.All.Where(unit => new[] { "u01", "u02", "u04", "u05", "u06" }.Contains(unit.Id))).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.Equal(shipped, AllOfThem.Select(row => (string)row[0]).OrderBy(id => id, StringComparer.Ordinal));
        }

        [Theory]
        [MemberData(nameof(WithHits))]
        public void SameWhole(string id)
        {
            ActionConfig now = Action(id), before = AsBefore(id);
            Assert.Equal(SimInfo.FullBp, ConfigOf(id).Tables.SkillTable.FindById(id).Hits.Sum(hit => hit.ShareBp));
            Assert.Equal(before.Hits[0].BreakDamage, now.Hits.Sum(hit => hit.BreakDamage));
            if (!Raised.ContainsKey(id)) Assert.Equal(before.Hits[0].RateBp, now.Hits.Sum(hit => hit.RateBp));

            double was = Damage(id, before), isNow = Damage(id, now);
            Assert.True(Math.Abs(isNow / was - 1) < 0.02, $"{id}: {was:0} before, {isNow:0} now");
            if (!Raised.TryGetValue(id, out int lost)) return;
            // And the raise is as large as it has to be, not larger.
            ActionConfig notRaised = now with { Hits = now.Hits.Select(hit => hit with { RateBp = hit.RateBp * before.Hits[0].RateBp / now.Hits.Sum(one => one.RateBp) }).ToArray() };
            Assert.InRange(10_000 - (10_000 * Damage(id, notRaised) / was), lost - 10, lost + 10);
        }

        /// <summary>Break, ether orbs and everything that comes besides: as much from many hits as from one.</summary>
        [Theory]
        [MemberData(nameof(WithHits))]
        public void NoGiftForManyHits(string id)
        {
            (long Break, int Orbs, long Gauge, string Besides) Gets(ActionConfig action)
            {
                Battle battle = Start(id, action);
                List<BattleEvent> events = Use(battle, action, 170);
                BattleEventType[] counted = { BattleEventType.StatusLanded, BattleEventType.StatusResisted, BattleEventType.BuffStarted, BattleEventType.Healed, BattleEventType.BarrierStarted, BattleEventType.GeneratorStarted };
                return (events.Where(e => e.Type == BattleEventType.BreakDamaged).Sum(e => e.Amount), events.Count(e => e.Type == BattleEventType.EtherDropped), battle.State.Units[0].Gauge.Milli,
                    string.Join(", ", counted.Select(type => $"{events.Count(e => e.Type == type)} {type}")));
            }

            ActionConfig now = Action(id), before = AsBefore(id);
            var (was, isNow) = (Gets(before), Gets(now));
            Assert.Equal(was, isNow);
            Assert.True(was.Break > 0 && was.Orbs > 0 && was.Gauge > 0, was.ToString());
        }

        /// <summary>So that no ability strengthens its own later hits. One without hits brings it when it did before.</summary>
        [Theory]
        [MemberData(nameof(AndThoseOfToday))]
        public void EffectsWithTheLastHit(string id)
        {
            ActionConfig now = Action(id);
            if (now.Hits.Length == 0)
            {
                int then = now.Slot == ActionSlot.Skill ? 12 : 19;
                Assert.Equal(then, now.EffectsAtTick);
                List<BattleEvent> events = Use(Start(id, now, hurt: true), now, 170);
                int start = events.Single(e => e.Type == BattleEventType.ActionStarted).Tick;
                BattleEventType[] seen = { BattleEventType.Healed, BattleEventType.BuffStarted, BattleEventType.BarrierStarted };
                Assert.Equal(new[] { start + then }, events.Where(e => seen.Contains(e.Type)).Select(e => e.Tick).Distinct());
                // Whatever its length.
                Assert.Equal(then, Action(id, row => row["durationTicks"] = 100).EffectsAtTick);
                return;
            }

            Assert.Equal(now.Hits[^1].AtTick, now.EffectsAtTick);
            Assert.All(now.Hits.SkipLast(1), hit => Assert.Empty(hit.Effects));
            Assert.Equal(ConfigOf(id).Tables.SkillTable.FindById(Name(id)).Effects.Count, now.Effects.Length + now.Hits[^1].Effects.Length);
            // All hits but the last are as strong as without any effect.
            ActionConfig bare = now with { Effects = Array.Empty<EffectConfig>(), Hits = now.Hits.Select(hit => hit with { Effects = Array.Empty<EffectConfig>() }).ToArray() };
            long[] Each(ActionConfig action) => Use(Start(id, action, seed: 5), action, 170).Where(e => e.Type == BattleEventType.Hit).Select(e => e.Amount).ToArray();
            Assert.Equal(now.Hits.Length, Each(now).Length);
            Assert.Equal(Each(bare).SkipLast(1), Each(now).SkipLast(1));
        }

        /// <summary>A version of the config from before the key: halfway through, as then.</summary>
        [Fact]
        public void AnOldVersionKeepsItsMoment()
        {
            ConfigFiles old = ConfigKit.Changed(ConfigKit.Before, "combat", root =>
            {
                foreach (string kind in new[] { "skill", "arts" }) ((JObject)root["rules"]!["actions"]![kind]!).Remove("effectsAtTick");
            });
            BattleSetup setup = SetupFromConfig.Make(ConfigLoader.Load(old), "fire_giant_advanced", new[] { new PlayerUnit { UnitId = "u05", MaxHealth = 1 } });
            Assert.Equal((22, 40), (setup.Players[0].Unit.ActionIn(ActionSlot.Skill)!.EffectsAtTick, setup.Players[0].Unit.ActionIn(ActionSlot.Arts)!.EffectsAtTick));
        }

        [Theory]
        [MemberData(nameof(AndThoseOfToday))]
        public void CutOffBringsNothing(string id)
        {
            ActionConfig now = Action(id);
            int last = now.EffectsAtTick;
            BattleEventType[] besides = { BattleEventType.StatusLanded, BattleEventType.StatusResisted, BattleEventType.BuffStarted, BattleEventType.Healed, BattleEventType.BarrierStarted };
            bool Brings(IEnumerable<BattleEvent> events) => events.Any(e => besides.Contains(e.Type) && (e.Source == 0 || e.Target == 0));
            foreach (bool falls in new[] { true, false })
            {
                (List<BattleEvent> Events, int Hits) Cut(int afterTicks)
                {
                    // With a friend, or the fight would be over with the one who falls.
                    Battle battle = Start(id, now, hurt: true, friend: true);
                    var events = new List<BattleEvent>();
                    battle.State.Units[0].Gauge.Milli = 300_000;
                    int begun = 0;
                    while (battle.State.Tick < 200 && battle.State.Outcome == BattleOutcome.Running)
                    {
                        if (begun > 0 && battle.State.Tick == begun + afterTicks)
                        {
                            events.Clear();
                            if (falls) battle.State.Units[0].Health = 0;
                            else battle.State.Units[0].Status.Set(StatusKind.Freeze, true);
                        }

                        battle.Step(battle.State.Tick == 2 ? new[] { new BattleInput(3, 0, 0, Tap(now.Slot)) } : Array.Empty<BattleInput>());
                        foreach (BattleEvent e in battle.Events.All())
                        {
                            events.Add(e);
                            if (e.Type == BattleEventType.ActionStarted) begun = e.Tick;
                        }
                    }

                    return (events, events.Count(e => e.Type == BattleEventType.Hit));
                }

                var early = Cut(last - 1);
                Assert.Equal((false, 0), (Brings(early.Events), early.Hits));
                Assert.Contains(early.Events, e => e.Type == BattleEventType.ActionCancelled);
            }

            // Nobody cut it off, and all of it came.
            if (id.StartsWith(Now, StringComparison.Ordinal)) return;
            if (now.Slot != ActionSlot.Skill || id == "u05_skill" || id == "u01_skill" || id == "u04_skill") Assert.True(id == "u06_skill" || Brings(Use(Start(id, now, hurt: true), now, 200)), id);
        }

        [Fact]
        public void LeftFrom165()
        {
            EffectConfig raise = new EffectConfig { Id = 1, Kind = EffectKind.Revive, Target = EffectTarget.AllAllies, RateBp = 3_000 };
            ActionConfig Slow(EffectConfig effect) => Kit.Action(ActionSlot.TrueArts) with { OnlyRevives = true, DurationTicks = 60, EffectsAtTick = 40, Hits = Array.Empty<HitConfig>(), Effects = new[] { effect } };
            // Two who can call back, two others. How many of the two begin, and how many of the others stand in the end.
            (int Begun, int Standing) Fight(EffectConfig effect, int fallen, bool byHit = false, bool stunned = false, bool enemyFalls = false)
            {
                ActionConfig action = Slow(effect);
                if (byHit) action = action with { Area = new AreaSpec { Shape = AreaShape.All }, Effects = Array.Empty<EffectConfig>(), Hits = new[] { new HitConfig { AtTick = 10 }, new HitConfig { AtTick = 40, Effects = new[] { effect } } } };
                UnitConfig healer = Kit.Unit with { Tier = UnitTier.Awakened, Actions = new[] { action } }, plain = Kit.Unit;
                BattleSetup setup = Kit.Setup(new[] { healer, healer, plain, plain }, Kit.Boss, Kit.Boss);
                for (int i = 0; i < 4; i++) setup.Players[i] = setup.Players[i] with { StartX = 16_000, Auto = new AutoSetup { Modes = AutoBench.AllOn } };
                Battle battle = Battle.Create(Kit.Config, setup, 1);
                battle.Step();
                for (int i = 0; i < fallen; i++) battle.State.Units[2 + i].Health = 0;
                if (enemyFalls) battle.State.Units[5].Health = 0;
                List<BattleEvent> events = battle.Play(battle.State.Tick + 10);
                if (stunned) battle.State.Units[0].Status.Set(StatusKind.Freeze, true);
                events.AddRange(battle.Play(200));
                return (events.Count(e => e.Type == BattleEventType.ActionStarted), battle.State.Units.Skip(2).Take(2).Count(unit => unit.Alive));
            }

            Assert.Equal((1, 2), Fight(raise, 1));
            Assert.Equal((1, 2), Fight(raise, 2));
            Assert.Equal((1, 2), Fight(raise, 1, byHit: true));
            // Each for one: with two down both have something to do, with one down only the first.
            EffectConfig one = raise with { Target = EffectTarget.LowestHealthAlly };
            Assert.Equal((1, 2), Fight(one, 1));
            Assert.Equal((2, 2), Fight(one, 2));
            // The one who was about to do it is stunned: the other one takes over.
            Assert.Equal((2, 2), Fight(raise, 1, stunned: true));
            // The fallen of the other side are nobody's business.
            Assert.Equal((0, 2), Fight(raise, 0, enemyFalls: true));
        }

        /// <summary>
        /// The numbers of fights with an action, an effect and a status from before the words of T-128. If one of them is always written into the
        /// fingerprint, also where it says nothing, the open battles of an update get another number: this turns red.
        /// </summary>
        [Fact]
        public void LeftFrom165AFightKeepsItsNumber()
        {
            Assert.Equal(2977851019112718070UL, BattleFingerprint.Of(Kit.Config, FightKit.Setup(), 7));
        }

        private static readonly Dictionary<string, ActionSlot> Slots = new() { ["skill"] = ActionSlot.Skill, ["arts"] = ActionSlot.Arts, ["true"] = ActionSlot.TrueArts, ["super"] = ActionSlot.SuperArts };

        private static InputAction Tap(ActionSlot slot) => slot switch
        {
            ActionSlot.Skill => InputAction.Skill,
            ActionSlot.Arts => InputAction.Arts,
            ActionSlot.TrueArts => InputAction.TrueArts,
            _ => InputAction.SuperArts,
        };

        private static BattleSetup Setup(GameConfig config, string id)
        {
            Game.Config.Unit unit = config.Tables.UnitTable.FindById(Name(id).Substring(0, 3));
            return SetupFromConfig.Make(config, "fire_giant_advanced", new[]
            {
                new PlayerUnit { UnitId = unit.Id, MaxHealth = unit.Stats90.Hp, Attack = unit.Stats90.Atk, Defense = unit.Stats90.Def, StartX = 15_000, StartY = 2_000, Auto = new AutoSetup { Modes = AutoBench.AllOff } },
            });
        }

        private static ActionConfig Action(string id, Action<JToken>? change = null)
        {
            GameConfig config = change == null ? ConfigOf(id) : ConfigLoader.Load(ConfigKit.Changed(FilesOf(id), "skills", root => change(root["skills"]!.Single(row => (string?)row["id"] == Name(id)))));
            return Setup(config, id).Players[0].Unit.ActionIn(Slots[Name(id).Substring(4)])!;
        }

        /// <summary>One hit with all of it, and what it brings in the same moment.</summary>
        private static ActionConfig AsBefore(string id)
        {
            ActionConfig now = Action(id);
            return now with { Hits = new[] { now.Hits[^1] with { RateBp = Before[id].Power, BreakDamage = Before[id].Break } } };
        }

        /// <summary>The unit with its passives and only this ability, against a boss who does nothing and has the defense of the bosses of the config.</summary>
        private static Battle Start(string id, ActionConfig action, ulong seed = 1, bool hurt = false, bool friend = false, int? criticalBp = null)
        {
            BattleConfig rules = ConfigKit.Rules(ConfigKit.Shipped);
            if (criticalBp is { } always) rules = rules with { Damage = rules.Damage with { CriticalChanceMinBp = always, CriticalChanceMaxBp = always } };
            BattleSetup setup = Setup(ConfigOf(id), id);
            UnitSetup hero = setup.Players[0] with { Unit = setup.Players[0].Unit with { Actions = new[] { action } } };
            UnitConfig boss = Kit.Boss with { MaxHealth = 2_000_000_000, Defense = 1_000, Break = new BreakSpec { BarMax = 100_000 }, Movement = new MovementSpec { Style = MovementStyle.Melee, HalfWidthMilli = 1_000 } };
            Battle battle = Battle.Create(rules, new BattleSetup { Players = friend ? new[] { hero, hero with { UnitSlot = 1, Unit = hero.Unit with { Actions = Array.Empty<ActionConfig>(), Passives = Array.Empty<EffectConfig>() } } } : new[] { hero }, Waves = new[] { new WaveSetup { Enemies = new[] { FightKit.At(boss, 17_500, 2_000) } } } }, seed);
            if (hurt) battle.State.Units[0].Health /= 2;
            return battle;
        }

        private static List<BattleEvent> Use(Battle battle, ActionConfig action, int toTick)
        {
            battle.State.Units[0].Gauge.Milli = action.GaugeCostMilli;
            return battle.Play(toTick, new BattleInput(3, 0, 0, Tap(action.Slot)));
        }

        /// <summary>
        /// What one use does on average: each hit with the chance for a critical that its unit has when it lands. Worked out from a use without any
        /// critical and one with nothing else, so it is exact and no matter of seeds.
        /// </summary>
        private static double Damage(string id, ActionConfig action)
        {
            double sum = 0;
            foreach (int always in new[] { 0, SimInfo.FullBp })
            {
                Battle battle = Start(id, action, criticalBp: always);
                battle.State.Units[0].Gauge.Milli = action.GaugeCostMilli;
                while (battle.State.Tick < 170)
                {
                    battle.Step(battle.State.Tick == 2 ? new[] { new BattleInput(3, 0, 0, Tap(action.Slot)) } : Array.Empty<BattleInput>());
                    double chance = battle.State.Units[0].Stats[StatKind.CriticalRate] / (double)SimInfo.FullBp;
                    sum += battle.Events.All(BattleEventType.Hit).Sum(e => e.Amount) * (always > 0 ? chance : 1 - chance);
                }
            }

            return sum;
        }
    }
}
