using System;
using System.Linq;

namespace Game.Sim.Tests
{
    /// <summary>
    /// A fight with everything switched on: every kind of effect on every kind of target, items, all Arts, several skills of an
    /// enemy, bosses with a big attack, auto rules, wrong taps and Continue. The same for the same number.
    /// </summary>
    public sealed class WildBattle
    {
        private readonly Random _random;
        private readonly Random _moments;
        private readonly Random _questions;
        private readonly Random _stances;
        private readonly Random _items;
        private readonly Random _grows;
        private readonly bool _old;
        private int _id = 1;

        /// <param name="old">The very battles that were there before T-128, for tests with a hash from then: without the kinds and stats that came later.</param>
        public WildBattle(int number, int ticks, bool old = false)
        {
            _old = old;
            _random = new Random(number);
            // Drawn apart, so that everything else in these fights is as it was.
            _moments = new Random(~number);
            _questions = new Random(number ^ 0x0A5C1F);
            _stances = new Random(number ^ 0x57A9CE);
            _items = new Random(number ^ 0x17E325);
            _grows = new Random(number ^ 0x6120E5);
            Ticks = ticks;
            Seed = (ulong)_random.NextInt64();
            Setup = new BattleSetup
            {
                Players = Enumerable.Range(0, 4).Select(i => Place(Unit(false), 0, 6_000) with { PlayerSlot = i / 3, UnitSlot = i % 3, Auto = Auto() }).ToArray(),
                Waves = Many(1, 5, () => new WaveSetup { Enemies = Many(1, 3, () => Place(Unit(true), 9_000, 20_000)) }),
            };
            // One in five ends against a team like those of the players, with the auto settings of its own.
            if (!old && new Random(number ^ 0x07EA35).Next(5) == 0)
            {
                WaveSetup team = new WaveSetup { IsTeam = true, Enemies = Setup.Players.Reverse().Select(unit => unit with { StartX = 20_000 - unit.StartX }).ToArray() };
                Setup = Setup with { Waves = Setup.Waves.Take(Setup.Waves.Length - 1).Append(team).ToArray() };
            }

            Inputs = Enumerable.Range(0, ticks / 10).Select(_ => Input()).OrderBy(input => input.Tick).ToArray();
        }

        /// <summary>With the Arts Chain on, which the rules of the other tests leave off.</summary>
        public static BattleConfig Config { get; } = Kit.Config with
        {
            Flow = Kit.Config.Flow with { ArtsChainTicks = 3 * SimInfo.TicksPerSecond, ArtsChainStepBp = 1_000, ArtsChainMaxBp = 3_000 },
        };

        /// <summary>And with items that can be made faster and damage that heals, for every fight that is not an old one.</summary>
        public static BattleConfig ConfigWithItems { get; } = Config with { Flow = Config.Flow with { ItemSpeedUpMaxBp = SimInfo.FullBp }, Status = Config.Status with { HealByDamageMaxBp = 500 } };

        public int Ticks { get; }
        public ulong Seed { get; }
        public BattleSetup Setup { get; }
        public BattleInput[] Inputs { get; }

        /// <summary>Plays it, and goes on after a defeat, twice at most.</summary>
        /// <param name="config">Left out: <see cref="ConfigWithItems"/>, for an old one <see cref="Config"/>.</param>
        public void Play(Action<Battle> eachTick, BattleConfig? config = null)
        {
            Battle battle = Battle.Create(config ?? (_old ? Config : ConfigWithItems), Setup, Seed);
            eachTick(battle);
            int next = 0;
            while (battle.State.Tick < Ticks)
            {
                int tick = battle.State.Tick + 1, first = next;
                while (next < Inputs.Length && Inputs[next].Tick <= tick) next++;
                if (battle.State.Outcome == BattleOutcome.Defeat && battle.State.Continues < 2) battle.Step(new[] { BattleInput.Continue(tick, 0) });
                else if (battle.State.Outcome == BattleOutcome.Running) battle.Step(Inputs.AsSpan(first, next - first));
                else return;
                eachTick(battle);
            }
        }

        private BattleInput Input()
        {
            int tick = _random.Next(1, Ticks + 1), player = _random.Next(2), unit = _random.Next(player == 0 ? 3 : 1);
            return _random.Next(12) switch
            {
                0 => BattleInput.SetAuto(tick, player, unit, Any<AutoSlot>(), Any<AutoMode>()),
                1 => BattleInput.SetAutoArts(tick, player, unit, Any<AutoArts>()),
                // Nonsense: a wrong unit, tick, action and target.
                2 => new BattleInput(tick - _random.Next(2), _random.Next(-1, 4), _random.Next(-1, 6), (InputAction)_random.Next(-2, 13), _random.Next(-9, 99)),
                _ => new BattleInput(tick, player, unit, (InputAction)_random.Next((int)InputAction.SetAuto), _random.Next(-1, 4)),
            };
        }

        private AutoSetup Auto() => new AutoSetup
        {
            Modes = Many(0, AutoState.Slots, Any<AutoMode>),
            Arts = _random.Next(3) == 0 ? null : Any<AutoArts>(),
            Rules = Many(0, 3, () => Known(new AutoRule
            {
                Condition = Any<AutoCondition>(),
                Value = _random.Next(1, 4) * (_random.Next(2) == 0 ? 1 : 2_500),
                Action = (ActionSlot)_random.Next(1, 8),
            })),
        };

        /// <summary>Not every number is a status and a level.</summary>
        private AutoRule Known(AutoRule rule) => rule.Condition != AutoCondition.EnemyHasStatus ? rule
            : rule with { Value = AutoRule.StatusValue((StatusKind)_questions.Next(StatusState.Kinds), _questions.Next(1, 4)) };

        /// <summary>One effect in four asks something, also where the config refuses it.</summary>
        private EffectCondition? OnlyIf(Random? from = null) => _old || (from ??= _questions).Next(4) > 0 ? null : new EffectCondition
        {
            Kind = (ConditionKind)from.Next(Enum.GetValues<ConditionKind>().Length),
            ShareBp = from.Next(1, 5) * 2_500,
            StatusKind = (StatusKind)from.Next(StatusState.Kinds),
            Level = from.Next(1, 4),
        };

        private UnitSetup Place(UnitConfig unit, int from, int to) =>
            new UnitSetup { Unit = unit, StartX = _random.Next(from, to), StartY = _random.Next(0, 4_001), ContentBp = _random.Next(5_000, 20_000) };

        private UnitConfig Unit(bool enemy)
        {
            bool boss = enemy && _random.Next(2) == 0;
            ActionSlot[] slots = enemy
                ? new[] { ActionSlot.Basic, ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4, ActionSlot.BossAttack }
                : Enumerable.Range(0, 8).Select(slot => (ActionSlot)slot).ToArray();
            return new UnitConfig
            {
                Id = _id++,
                Element = Any<Element>(),
                Race = Any<Race>(),
                Tier = Any<UnitTier>(),
                IsBoss = boss,
                MaxHealth = _random.Next(1_000, enemy ? 30_000 : 8_000),
                Attack = _random.Next(400, 5_000),
                Defense = _random.Next(0, 2_000),
                BaseStats = Many(0, 3, () => new StatValue(Any<StatKind>(), _random.Next(0, 5_000))),
                Movement = new MovementSpec { Style = Any<MovementStyle>(), SpeedMilli = _random.Next(50, 900), HalfWidthMilli = _random.Next(3) * 900 },
                Break = new BreakSpec
                {
                    BarMax = enemy ? _random.Next(0, 6_000) : 0,
                    OrbTicks = _random.Next(0, 40),
                    DamageOnlyWhileBroken = boss && _random.Next(8) == 0,
                    DamageOnlyFrom = boss && _random.Next(8) == 0 ? Any<DamageType>() : null,
                },
                Passives = Many(0, 3, () => Effect(true)).Concat(Faster(SimInfo.Forever)).Concat(Growing(true)).ToArray(),
                Moments = _old ? Array.Empty<MomentConfig>() : Enumerable.Range(0, _moments.Next(4)).Select(_ => Moment()).ToArray(),
                Actions = WithOthers(slots.Where(slot => slot == ActionSlot.Basic || _random.Next(4) > 0).Select(Action).ToArray()).Select(WithItems).ToArray(),
            };
        }

        /// <summary>Items have a kind, and any action may make items faster or ready again.</summary>
        private ActionConfig WithItems(ActionConfig action) => _old ? action : action with
        {
            ItemType = action.Slot >= ActionSlot.Equip1 && action.Slot <= ActionSlot.Equip3 ? (ItemType)_items.Next(6) : ItemType.None,
            Effects = action.Slot == ActionSlot.Basic ? action.Effects : action.Effects.Concat(Faster(_items.Next(1, 200))).Concat(Growing(false)).ToArray(),
            Bonuses = _grows.Next(5) > 0 ? Array.Empty<EffectConfig>() : new[] { Growing(StatKind.CriticalRate, EffectKind.StatBuff, true) with { MostAtHealthBp = 0, RateBp = 10_000 } },
        };

        /// <summary>One time in three something that grows, is paid each second, heals by damage or has layers, or all of that.</summary>
        private EffectConfig[] Growing(bool passive) => _old || _grows.Next(3) > 0 ? Array.Empty<EffectConfig>() : new[]
        {
            Growing((StatKind)(_grows.Next(3) == 0 ? (int)StatKind.HealByDamage : _grows.Next(StatKinds.Count)),
                _grows.Next(3) > 0 ? EffectKind.StatBuff : new[] { EffectKind.Drain, EffectKind.Barrier, EffectKind.Heal }[_grows.Next(3)], passive),
        };

        private EffectConfig Growing(StatKind stat, EffectKind kind, bool passive)
        {
            // Few numbers, so that the same row often comes twice.
            int id = 500_000 + _grows.Next(20);
            bool stacks = _grows.Next(2) == 0;
            return new EffectConfig
            {
                Id = id,
                Kind = kind,
                Target = (EffectTarget)_grows.Next(Enum.GetValues<EffectTarget>().Length),
                OnlyIf = OnlyIf(_grows),
                DurationTicks = passive ? SimInfo.Forever : _grows.Next(1, 200),
                RateBp = _grows.Next(1, kind == EffectKind.StatBuff ? 9_000 : 800),
                Basis = AmountBasis.TargetMaxHealth,
                StatKind = stat,
                MostAtHealthBp = kind == EffectKind.StatBuff && _grows.Next(2) == 0 ? _grows.Next(1, 10_000) : 0,
                CanStack = stacks,
                StackGroup = stacks ? id : _grows.Next(3),
                MaxStacks = stacks ? _grows.Next(4) : 0,
            };
        }

        /// <summary>One time in five.</summary>
        private EffectConfig[] Faster(int ticks) => _old || _items.Next(5) > 0 ? Array.Empty<EffectConfig>() : new[]
        {
            new EffectConfig
            {
                Id = 400_000 + _items.Next(1_000),
                Kind = _items.Next(4) == 0 ? EffectKind.ItemsReady : EffectKind.StatBuff,
                Target = (EffectTarget)_items.Next(Enum.GetValues<EffectTarget>().Length),
                DurationTicks = ticks,
                RateBp = _items.Next(1, 9_000),
                StatKind = StatKinds.ItemSpeedUp((ItemType)_items.Next(6)),
                CanStack = _items.Next(2) == 0,
                StackGroup = _items.Next(3),
            },
        };

        /// <summary>Some have another action in their place while the unit is in its state, and a third of all units can light it with whatever they do.</summary>
        private ActionConfig[] WithOthers(ActionConfig[] actions)
        {
            if (_old || _stances.Next(3) > 0) return actions;
            ActionConfig[] all = actions.Concat(actions.Where(_ => _stances.Next(2) == 0).Select(action => action with
            {
                Id = 200_000 + action.Id,
                InStance = true,
                DurationTicks = action.DurationTicks + _stances.Next(20),
                Hits = action.Hits.Take(_stances.Next(5)).ToArray(),
            })).ToArray();
            int lights = _stances.Next(actions.Length), lifts = _stances.Next(all.Length);
            var light = new EffectConfig { Id = 300_000, Kind = EffectKind.Stance, Target = EffectTarget.Self, DurationTicks = _stances.Next(10) == 0 ? SimInfo.Forever : _stances.Next(0, 300) };
            all[lights] = all[lights] with { Effects = all[lights].Effects.Append(light).ToArray() };
            all[lifts] = all[lifts] with { Effects = all[lifts].Effects.Append(light with { Id = 300_001, Kind = EffectKind.StanceUp }).ToArray() };
            return all;
        }

        private ActionConfig Action(ActionSlot slot)
        {
            int gauge = slot >= ActionSlot.Arts && slot <= ActionSlot.SuperArts ? 100_000 * (1 + slot - ActionSlot.Arts) : 0;
            int length = _random.Next(0, 50);
            return new ActionConfig
            {
                Id = _id++,
                Slot = slot,
                Element = Any<Element>(),
                DamageType = Any<DamageType>(),
                GaugeCostMilli = gauge,
                CooldownTicks = gauge > 0 || slot == ActionSlot.BossAttack ? 0 : _random.Next(15) == 0 ? SimInfo.Forever : _random.Next(20, 200),
                DurationTicks = length,
                ReachMilli = _random.Next(2) * _random.Next(500, 15_000),
                Area = new AreaSpec
                {
                    Shape = Any<AreaShape>(),
                    WidthMilli = _random.Next(0, 6_000),
                    DepthMilli = _random.Next(0, 3_000),
                    IsGround = _random.Next(4) == 0,
                },
                Hits = Many(0, 4, () => new HitConfig
                {
                    AtTick = _random.Next(0, length + 1),
                    RateBp = _random.Next(10) == 0 ? 0 : _random.Next(5_000, gauge > 0 ? 400_000 : slot == ActionSlot.Basic ? 12_000 : 60_000),
                    BreakDamage = _random.Next(2) * _random.Next(0, 1_500),
                    Effects = Many(0, 2, () => Effect(false)),
                }).OrderBy(hit => hit.AtTick).ToArray(),
                Effects = slot == ActionSlot.Basic ? Array.Empty<EffectConfig>() : Many(0, 3, () => Effect(false)),
                EffectsAtTick = _random.Next(0, length + 1),
            };
        }

        private EffectConfig Effect(bool passive)
        {
            EffectKind kind = Any<EffectKind>();
            // At the start nobody is down or hurt, so the kinds after this one would do little.
            if (passive && kind > EffectKind.GaugePerSecond && kind != EffectKind.BreakBarCut) kind = EffectKind.StatBuff;
            return new EffectConfig
            {
                Id = _id++,
                Kind = kind,
                Stage = _old || _stances.Next(8) > 0 ? 0 : _stances.Next(1, StanceState.Most + 1),
                Target = Any<EffectTarget>(),
                OnlyIf = OnlyIf(),
                OnlyElement = _random.Next(6) == 0 ? Any<Element>() : null,
                OnlyRace = _random.Next(6) == 0 ? Any<Race>() : null,
                ChanceBp = _random.Next(2) == 0 ? SimInfo.FullBp : _random.Next(1_000, 12_000),
                DurationTicks = passive || _random.Next(12) == 0 ? SimInfo.Forever : _random.Next(5) == 0 ? 0 : _random.Next(1, 200),
                Amount = kind switch
                {
                    EffectKind.GaugeGift => _random.Next(1_000, 60_000),
                    EffectKind.GaugePerSecond => _random.Next(500, 9_000),
                    EffectKind.CooldownCut => _random.Next(1, 100),
                    EffectKind.Heal => _random.Next(0, passive ? 20 : 300),
                    _ => _random.Next(0, 1_200),
                },
                RateBp = _random.Next(0, passive ? 500 : kind == EffectKind.SpendHealth ? 1_500 : 4_000),
                Basis = Any<AmountBasis>(),
                Level = _random.Next(0, 4),
                StatusKind = Any<StatusKind>(),
                StatKind = Any<StatKind>(),
                GaugeCategory = Any<GaugeCategory>(),
                CanStack = _random.Next(2) == 0,
                StackGroup = _random.Next(3),
            };
        }

        /// <summary>Any two effects, also those that the config refuses, and mostly one that calls back.</summary>
        private MomentConfig Moment() => new MomentConfig
        {
            When = (Moment)_moments.Next(3),
            OncePerFight = _moments.Next(4) > 0,
            Effects = Enumerable.Range(0, 2).Select(_ => new EffectConfig
            {
                Id = 100_000 + _moments.Next(1_000),
                OnlyIf = OnlyIf(),
                Kind = _moments.Next(2) == 0 ? EffectKind.Revive : (EffectKind)_moments.Next(BeforeItems<EffectKind>()),
                Target = (EffectTarget)_moments.Next(Enum.GetValues<EffectTarget>().Length),
                ChanceBp = _moments.Next(3) == 0 ? 5_000 : SimInfo.FullBp,
                DurationTicks = _moments.Next(1, 200),
                Amount = _moments.Next(1, 3_000),
                RateBp = _moments.Next(1, 4_000),
                Basis = AmountBasis.TargetMaxHealth,
                StatKind = (StatKind)_moments.Next(BeforeItems<StatKind>()),
                StackGroup = _moments.Next(3),
            }).ToArray(),
        };

        private T Any<T>() where T : struct, Enum
        {
            T[] all = Enum.GetValues<T>();
            int known = !_old ? BeforeItems<T>() : typeof(T) == typeof(EffectKind) ? (int)EffectKind.CooldownCut + 1 : typeof(T) == typeof(StatKind) ? (int)StatKind.MoveSpeedUp + 1 : typeof(T) == typeof(AutoCondition) ? (int)AutoCondition.EnemiesAtLeast + 1 : all.Length;
            return all[_random.Next(known)];
        }

        /// <summary>So many there were before T-132. What came with it is drawn apart, so that everything else in these fights is as it was.</summary>
        private static int BeforeItems<T>() where T : struct, Enum =>
            typeof(T) == typeof(EffectKind) ? (int)EffectKind.ItemsReady : typeof(T) == typeof(StatKind) ? (int)StatKind.ItemSpeedUp : Enum.GetValues<T>().Length;

        private T[] Many<T>(int least, int most, Func<T> make) => Enumerable.Range(0, _random.Next(least, most + 1)).Select(_ => make()).ToArray();
    }
}
