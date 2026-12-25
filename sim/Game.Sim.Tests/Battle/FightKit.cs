using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Sim.Tests
{
    /// <summary>A team of four and three waves with a boss, played by the real modules, with numbers near those of the game.</summary>
    internal static class FightKit
    {
        public const int Second = SimInfo.TicksPerSecond;
        private const long Percent = SimInfo.FullBp / 100;

        // The kits of the four roles. Every id is used once.
        private static readonly UnitConfig Attacker = Hero(1, Element.Fire, Race.Human, MovementStyle.Dash) with
        {
            Tier = UnitTier.Ascended,
            BaseStats = new[] { new StatValue(StatKind.CriticalRate, 2_000) },
            Actions = new[]
            {
                Basic(110), Attack(111, ActionSlot.Skill, 2_500, 900, 12, new AreaSpec { Shape = AreaShape.Box, WidthMilli = 4_000, DepthMilli = 2_000 }, Ailment(1_011, StatusKind.Burn, 6_000)),
                Arts(112, ActionSlot.Arts, 20_000, 2_000), Arts(113, ActionSlot.TrueArts, 50_000, 3_000), Arts(114, ActionSlot.SuperArts, 120_000, 3_500),
                Attack(115, ActionSlot.Equip1, 1_000, 500, 30, new AreaSpec()),
            },
        };

        private static readonly UnitConfig Supporter = Hero(2, Element.Fire, Race.Spirit, MovementStyle.Ranged) with
        {
            Tier = UnitTier.Awakened,
            Passives = new[] { Generator(2_001, GaugeCategory.NoAilment, 2_500, SimInfo.Forever), Buff(2_002, StatKind.AttackUp, 1_500, SimInfo.Forever) with { Target = EffectTarget.AllAllies } },
            Actions = new[]
            {
                Basic(120) with { DamageType = DamageType.Magic },
                Help(121, ActionSlot.Skill, 14, Generator(2_011, GaugeCategory.Skill, 3_000, 10 * Second), Buff(2_012, StatKind.DamageUp, 2_000, 10 * Second) with { Target = EffectTarget.AllAllies }),
                Arts(122, ActionSlot.Arts, 15_000, 1_500), Arts(123, ActionSlot.TrueArts, 30_000, 2_500),
                Help(125, ActionSlot.Equip1, 40, new EffectConfig { Id = 2_051, Kind = EffectKind.GaugeGift, Target = EffectTarget.LowestHealthAlly, Amount = 20_000 }),
            },
        };

        private static readonly UnitConfig Breaker = Hero(3, Element.Water, Race.Beast, MovementStyle.Melee) with
        {
            Actions = new[]
            {
                Basic(130), Attack(131, ActionSlot.Skill, 1_800, 1_800, 10, new AreaSpec(), Ailment(3_011, StatusKind.Freeze, 5_000)),
                Arts(132, ActionSlot.Arts, 18_000, 3_000),
                Help(135, ActionSlot.Equip1, 45, new EffectConfig { Id = 3_051, Kind = EffectKind.Taunt, Target = EffectTarget.Self, DurationTicks = 6 * Second },
                    new EffectConfig { Id = 3_052, Kind = EffectKind.Cover, Target = EffectTarget.OtherAllies, DurationTicks = 6 * Second }),
            },
        };

        private static readonly UnitConfig Healer = Hero(4, Element.Light, Race.God, MovementStyle.Float) with
        {
            Actions = new[]
            {
                Basic(140) with { DamageType = DamageType.Magic },
                Help(141, ActionSlot.Skill, 16, Heal(4_011, 2_500, EffectTarget.AllAllies), new EffectConfig { Id = 4_012, Kind = EffectKind.Cleanse, Target = EffectTarget.AllAllies }),
                Arts(142, ActionSlot.Arts, 15_000, 1_000) with
                {
                    Effects = new[]
                    {
                        new EffectConfig { Id = 4_021, Kind = EffectKind.Barrier, Target = EffectTarget.AllAllies, RateBp = 2_000, Basis = AmountBasis.SourceMaxHealth, DurationTicks = 10 * Second },
                        new EffectConfig { Id = 4_022, Kind = EffectKind.Revive, Target = EffectTarget.OtherAllies, RateBp = 3_000 },
                    },
                },
                Help(145, ActionSlot.Equip1, 25, Heal(4_051, 5_000, EffectTarget.LowestHealthAlly)),
            },
        };

        /// <summary>Damage of a normal hit is a few percent of a hero's health, the big attack half of it.</summary>
        private static UnitConfig Mob(int id, long health, long attack) => new UnitConfig
        {
            Id = id,
            Element = Element.Earth,
            Race = Race.Beast,
            MaxHealth = health,
            Attack = attack,
            Defense = 300,
            Movement = new MovementSpec { Style = MovementStyle.Melee, SpeedMilli = MovementTestRules.Walk, HalfWidthMilli = 400 },
            Actions = new[] { Basic(id + 1), Attack(id + 2, ActionSlot.Skill, 200, 0, 8, new AreaSpec(), Ailment(id + 3, StatusKind.Poison, 5_000)) },
        };

        private static UnitConfig Boss(long health, long attack) => Mob(300, health, attack) with
        {
            IsBoss = true,
            Defense = 1_000,
            Break = new BreakSpec { BarMax = 12_000 },
            Movement = new MovementSpec { Style = MovementStyle.Melee, SpeedMilli = MovementTestRules.Walk / 2, HalfWidthMilli = 2_000 },
            Actions = new[]
            {
                Basic(301), Attack(302, ActionSlot.Skill, 200, 0, 9, new AreaSpec { Shape = AreaShape.Line }, Ailment(3_001, StatusKind.Bleed, 5_000) with { Level = 1 }),
                Attack(303, ActionSlot.EnemySkill2, 250, 0, 13, new AreaSpec(), Ailment(3_002, StatusKind.Paralysis, 4_000)),
                Attack(304, ActionSlot.BossAttack, 700, 0, 0, new AreaSpec { Shape = AreaShape.All }, new EffectConfig { Id = 3_003, Kind = EffectKind.Push, Amount = 2_000 }),
            },
        };

        public static readonly AutoMode[] AllOn = Enumerable.Repeat(AutoMode.On, AutoState.Slots).ToArray();

        /// <param name="strengthBp">What the damage of the enemies is multiplied with. 10,000 is a fair fight, 100,000 the end of the team.</param>
        /// <param name="bossHealth">Decides how long it takes.</param>
        public static BattleSetup Setup(int strengthBp = SimInfo.FullBp, long bossHealth = 1_500_000, AutoMode[]? modes = null) => new BattleSetup
        {
            Players = new[] { Attacker, Supporter, Breaker, Healer }.Select((unit, i) => new UnitSetup
            {
                Unit = unit,
                UnitSlot = i,
                StartX = 3_000 - (i * 500),
                StartY = 500 + (i * 1_000),
                Auto = new AutoSetup { Modes = modes ?? AllOn },
            }).ToArray(),
            Waves = new[]
            {
                new WaveSetup { Enemies = new[] { At(Mob(200, 40_000, 700), 15_000, 1_000), At(Mob(210, 40_000, 700), 16_000, 2_000), At(Mob(220, 40_000, 700), 15_000, 3_000) } },
                new WaveSetup { Enemies = new[] { At(Mob(230, 60_000, 700), 15_000, 1_000), At(Mob(240, 60_000, 700), 16_000, 3_000) } },
                new WaveSetup { Enemies = new[] { At(Boss(bossHealth, 700), 15_000, 2_000), At(Mob(250, 80_000, 700), 14_000, 500) } },
            },
        }.WithStrength(strengthBp);

        private static BattleSetup WithStrength(this BattleSetup setup, int bp) => setup with
        {
            Waves = setup.Waves.Select(wave => new WaveSetup { Enemies = wave.Enemies.Select(enemy => enemy with { ContentBp = bp }).ToArray() }).ToArray(),
        };

        public static Battle Start(BattleSetup? setup = null, ulong seed = 1, BattleConfig? config = null) =>
            Battle.Create(config ?? Kit.Config, setup ?? Setup(), seed);

        /// <summary>The same with every switch of auto play off: only taps start anything but basic attacks.</summary>
        public static BattleSetup ByHand(this BattleSetup setup) =>
            setup with { Players = setup.Players.Select(unit => unit with { Auto = new AutoSetup { Modes = AutoBench.AllOff } }).ToArray() };

        /// <summary>Between two ticks, through the same door as the effects of an action.</summary>
        public static void Give(this Battle battle, EffectConfig effect, int target, int source, BattleConfig? config = null)
        {
            UnitState[] units = battle.State.Units;
            var ctx = new BattleContext(config ?? Kit.Config, new BattleSetup(), battle.State, new BattleModules());
            ctx.Modules.Effects.Apply(ctx, units[source], units[target], effect);
        }

        /// <summary>Steps until the end or the tick, and gives every event on the way.</summary>
        public static List<BattleEvent> Play(this Battle battle, int toTick = int.MaxValue, params BattleInput[] inputs)
        {
            var events = new List<BattleEvent>();
            while (battle.State.Outcome == BattleOutcome.Running && battle.State.Tick < toTick)
            {
                battle.Step(inputs.Where(input => input.Tick == battle.State.Tick + 1).ToArray());
                events.AddRange(battle.Events.All());
            }

            return events;
        }

        public static UnitSetup At(UnitConfig unit, int x, int y) => new UnitSetup { Unit = unit, StartX = x, StartY = y };

        public static EffectConfig Ailment(int id, StatusKind kind, int chanceBp) =>
            new EffectConfig { Id = id, Kind = EffectKind.Ailment, StatusKind = kind, ChanceBp = chanceBp };

        public static EffectConfig Buff(int id, StatKind stat, long bp, int ticks) =>
            new EffectConfig { Id = id, Kind = EffectKind.StatBuff, Target = EffectTarget.Self, StatKind = stat, RateBp = bp, DurationTicks = ticks };

        public static EffectConfig Generator(int id, GaugeCategory category, long milli, int ticks) =>
            new EffectConfig { Id = id, Kind = EffectKind.GaugePerSecond, Target = EffectTarget.AllAllies, GaugeCategory = category, Amount = milli, DurationTicks = ticks };

        public static EffectConfig Heal(int id, long bp, EffectTarget target) =>
            new EffectConfig { Id = id, Kind = EffectKind.Heal, Target = target, RateBp = bp, Basis = AmountBasis.TargetMaxHealth };

        private static UnitConfig Hero(int id, Element element, Race race, MovementStyle style) => new UnitConfig
        {
            Id = id,
            Element = element,
            Race = race,
            MaxHealth = 6_400,
            Attack = 2_900,
            Defense = 500,
            Movement = new MovementSpec { Style = style, SpeedMilli = style == MovementStyle.Dash ? MovementTestRules.Dash : MovementTestRules.Walk },
        };

        private static ActionConfig Basic(int id) => new ActionConfig
        {
            Id = id,
            Slot = ActionSlot.Basic,
            CooldownTicks = 2 * Second,
            DurationTicks = 18,
            Hits = new[] { new HitConfig { AtTick = 8, RateBp = 100 * Percent } },
        };

        /// <summary>Two hits. The effect rides on the first.</summary>
        private static ActionConfig Attack(int id, ActionSlot slot, long percent, int breakValue, int seconds, AreaSpec area, params EffectConfig[] effects) => new ActionConfig
        {
            Id = id,
            Slot = slot,
            Element = id < 200 ? Element.Fire : Element.Earth,
            CooldownTicks = seconds * Second,
            DurationTicks = 40,
            Area = area,
            Hits = new[]
            {
                new HitConfig { AtTick = 15, RateBp = percent * Percent / 2, BreakDamage = breakValue / 2, Effects = effects },
                new HitConfig { AtTick = 25, RateBp = percent * Percent / 2, BreakDamage = breakValue / 2 },
            },
        };

        private static ActionConfig Arts(int id, ActionSlot slot, long percent, int breakValue) =>
            Attack(id, slot, percent, breakValue, 0, new AreaSpec { Shape = AreaShape.All }) with { GaugeCostMilli = 100_000 * (1 + slot - ActionSlot.Arts), EffectsAtTick = 15 };

        private static ActionConfig Help(int id, ActionSlot slot, int seconds, params EffectConfig[] effects) =>
            new ActionConfig { Id = id, Slot = slot, CooldownTicks = seconds * Second, DurationTicks = 20, Effects = effects, EffectsAtTick = 10 };
    }
}
