using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Sim.Tests
{
    /// <summary>A made-up fight with taps, the same for the same number.</summary>
    public sealed class RandomBattle
    {
        private readonly Random _random;

        public RandomBattle(int number, int ticks = 300)
        {
            _random = new Random(number);
            Ticks = ticks;
            Seed = (ulong)_random.NextInt64();
            Setup = Kit.Setup(Units(4, false)) with
            {
                Waves = Enumerable.Range(0, _random.Next(1, 4)).Select(_ => Kit.Wave(Units(_random.Next(1, 4), true))).ToArray(),
            };
            Inputs = Enumerable.Range(0, 30).Select(_ => Input()).OrderBy(input => input.Tick).ToList();
        }

        public int Ticks { get; }
        public ulong Seed { get; }
        public BattleSetup Setup { get; }
        public List<BattleInput> Inputs { get; }

        /// <summary>The hash after Create and after every tick.</summary>
        public ulong[] Play(BattleModules modules, ulong? seed = null, List<BattleInput>? inputs = null)
        {
            ILookup<int, BattleInput> byTick = (inputs ?? Inputs).ToLookup(input => input.Tick);
            Battle battle = Battle.Create(Kit.Config, Setup, seed ?? Seed, modules);
            var hashes = new ulong[Ticks + 1];
            hashes[0] = battle.StateHash();
            for (int tick = 1; tick <= Ticks; tick++)
            {
                battle.Step(byTick[tick].ToArray());
                hashes[tick] = battle.StateHash();
            }

            return hashes;
        }

        private BattleInput Input()
        {
            int tick = _random.Next(1, Ticks + 1);
            int unit = _random.Next(0, 4);
            return _random.Next(6) == 0
                ? BattleInput.SetAuto(tick, 0, unit, (AutoSlot)_random.Next(5), (AutoMode)_random.Next(3))
                : new BattleInput(tick, 0, unit, (InputAction)_random.Next(0, 7), _random.Next(-1, 4));
        }

        private UnitConfig[] Units(int count, bool enemies) => Enumerable.Range(0, count).Select(_ => new UnitConfig
        {
            Id = _random.Next(1, 100),
            MaxHealth = _random.Next(500, enemies ? 20_000 : 5_000),
            Attack = _random.Next(400, 5_000),
            Defense = _random.Next(0, 1_000),
            Element = (Element)_random.Next(1, 6),
            Tier = (UnitTier)_random.Next(3),
            IsBoss = enemies && _random.Next(3) == 0,
            Break = new BreakSpec { BarMax = enemies ? _random.Next(0, 3_000) : 0 },
            Movement = new MovementSpec { Style = (MovementStyle)_random.Next(4), SpeedMilli = _random.Next(100, 400) },
            BaseStats = new[] { new StatValue(StatKind.CriticalRate, _random.Next(0, 5_000)) },
            Passives = new[]
            {
                new EffectConfig
                {
                    Id = 7, Kind = EffectKind.StatBuff, Target = EffectTarget.AllAllies, StatKind = StatKind.AttackUp, RateBp = 500,
                    DurationTicks = SimInfo.Forever,
                },
            },
            Actions = new[]
            {
                Action(ActionSlot.Basic, 0), Action(ActionSlot.Skill, 0), Action(ActionSlot.Arts, 100_000), Action(ActionSlot.Equip1, 0),
            },
        }).ToArray();

        private ActionConfig Action(ActionSlot slot, int gauge) => new ActionConfig
        {
            Id = _random.Next(1, 1_000),
            Slot = slot,
            Element = (Element)_random.Next(6),
            DamageType = (DamageType)_random.Next(2),
            GaugeCostMilli = gauge,
            CooldownTicks = slot == ActionSlot.Basic ? _random.Next(20, 60) : _random.Next(60, 200),
            DurationTicks = _random.Next(10, 30),
            ReachMilli = _random.Next(1_000, 12_000),
            Area = new AreaSpec { Shape = (AreaShape)_random.Next(4), WidthMilli = 3_000, DepthMilli = 1_000 },
            Hits = Enumerable.Range(1, _random.Next(1, 5)).Select(i => new HitConfig
            {
                AtTick = i * 2,
                RateBp = _random.Next(5_000, slot == ActionSlot.Basic ? 10_000 : 100_000),
                BreakDamage = _random.Next(0, 300),
            }).ToArray(),
        };
    }
}
