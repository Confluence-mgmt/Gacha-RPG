using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>What a player brings: a unit of the config with its growth worked out, its items and its settings.</summary>
    public sealed record PlayerUnit
    {
        public string UnitId { get; init; } = "";
        /// <summary>With level, breaks and items already in them.</summary>
        public long MaxHealth { get; init; }
        public long Attack { get; init; }
        public long Defense { get; init; }
        /// <summary>Rows of equipment.json for Equip1 to Equip3. Null: an empty slot.</summary>
        public string?[] Equipment { get; init; } = Array.Empty<string?>();
        public int PlayerSlot { get; init; }
        public int UnitSlot { get; init; }
        /// <summary>Where it stands at the start. The config has no key for it yet.</summary>
        public int StartX { get; init; }
        public int StartY { get; init; }
        public AutoSetup Auto { get; init; } = new AutoSetup();
    }

    /// <summary>A stage and a party as a battle.</summary>
    public sealed class SetupFromConfig
    {
        private static readonly ActionSlot[] EnemySkills = { ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4 };
        private readonly C.GameConfig _config;
        private readonly ActionFromConfig _actions;

        private SetupFromConfig(C.GameConfig config)
        {
            _config = config;
            _actions = new ActionFromConfig(config);
        }

        public static BattleSetup Make(C.GameConfig config, string stageId, IReadOnlyList<PlayerUnit> party) =>
            new SetupFromConfig(config).Setup(stageId, party);

        private BattleSetup Setup(string stageId, IReadOnlyList<PlayerUnit> party)
        {
            C.BattleRules rules = _config.Combat.Battle;
            C.Stage stage = _config.Tables.StageTable.All[ActionFromConfig.IndexOf(_config.Tables.StageTable.All, stageId, row => row.Id)];
            if (party.Count < 1 || party.Count > rules.UnitsPerParty) throw new ConfigToSimException("party", "combat.battle.unitsPerParty allows no party of this size");
            if (stage.Waves.Count < rules.WavesMin || stage.Waves.Count > rules.WavesMax)
                throw new ConfigToSimException("stage " + stageId, "combat.battle.wavesMin and wavesMax allow no such number of waves");
            CheckParty(party);
            int content = stage.ContentBp ?? _config.Combat.Damage.ContentBp;
            return new BattleSetup
            {
                Players = Units.Map(party, unit => Player(unit, content)),
                Waves = Units.Map(stage.Waves, wave => new WaveSetup { Enemies = Units.Map(wave.Enemies, spawn => Spawn(spawn, content)) }),
            };
        }

        /// <summary>It comes from outside the config. Each of these would start a battle that goes wrong later, or in silence.</summary>
        private void CheckParty(IReadOnlyList<PlayerUnit> party)
        {
            AutoRules auto = RulesFromConfig.Auto(_config.Combat.Auto);
            for (int i = 0; i < party.Count; i++)
            {
                PlayerUnit unit = party[i];
                if (unit.MaxHealth <= 0) throw new ConfigToSimException("unit " + unit.UnitId, "it has no health");
                if (AutoCheck.Find(auto, unit.Auto) != AutoProblem.None) throw new ConfigToSimException("unit " + unit.UnitId, "its auto settings are not allowed, AutoCheck says why");
                for (int j = 0; j < i; j++)
                    if (party[j].PlayerSlot == unit.PlayerSlot && party[j].UnitSlot == unit.UnitSlot)
                        throw new ConfigToSimException("unit " + unit.UnitId, "another unit has the same slots, and an input could not tell them apart");
            }
        }

        private UnitSetup Player(PlayerUnit unit, int content)
        {
            foreach (AutoRule rule in unit.Auto.Rules)
                if (!AutoFromConfig.IsOffered(_config.Combat.Auto.Conditions, rule.Condition))
                    throw new ConfigToSimException("auto rule of " + unit.UnitId, "combat.auto.conditions does not offer this condition");
            return new UnitSetup
            {
                Unit = Unit(unit),
                PlayerSlot = unit.PlayerSlot,
                UnitSlot = unit.UnitSlot,
                StartX = unit.StartX,
                StartY = unit.StartY,
                ContentBp = content,
                Auto = unit.Auto,
            };
        }

        private UnitConfig Unit(PlayerUnit unit)
        {
            int index = ActionFromConfig.IndexOf(_config.Tables.UnitTable.All, unit.UnitId, one => one.Id);
            C.Unit row = _config.Tables.UnitTable.All[index];
            var actions = new List<ActionConfig>();
            void Add(string? id, ActionSlot slot)
            {
                if (id != null) actions.Add(_actions.Make(id, slot));
            }

            Add(row.Basic, ActionSlot.Basic);
            Add(row.Skill, ActionSlot.Skill);
            Add(row.Arts, ActionSlot.Arts);
            Add(row.TrueArts, ActionSlot.TrueArts);
            Add(row.SuperArts, ActionSlot.SuperArts);
            if (unit.Equipment.Length > ActionSlot.Equip3 - ActionSlot.Equip1 + 1) throw new ConfigToSimException("unit " + row.Id, "it wears too many items");
            for (int i = 0; i < unit.Equipment.Length; i++)
                if (unit.Equipment[i] is { } item) Add(_config.Tables.EquipmentTable.All[ItemIndex(item)].Skill, ActionSlot.Equip1 + i);

            var passives = new List<EffectConfig>();
            foreach (string passive in row.Passives) _actions.AddPassives(passive, passives);
            var stats = new List<StatValue> { new StatValue(StatKind.CriticalRate, row.CriticalChanceBp) };
            AddResist(row.Resist, stats);
            return new UnitConfig
            {
                Id = index + 1,
                Element = (Element)row.Element,
                Race = (Race)row.Race,
                Tier = row.Tier switch { C.Tier.Ascended => UnitTier.Ascended, C.Tier.Awakened => UnitTier.Awakened, _ => UnitTier.Base },
                MaxHealth = unit.MaxHealth,
                Attack = unit.Attack,
                Defense = unit.Defense,
                BaseStats = stats.ToArray(),
                Movement = Movement(row.Movement),
                Actions = actions.ToArray(),
                Passives = passives.ToArray(),
            };
        }

        private int ItemIndex(string id) => ActionFromConfig.IndexOf(_config.Tables.EquipmentTable.All, id, row => row.Id);

        private UnitSetup Spawn(C.Spawn spawn, int content)
        {
            UnitConfig unit;
            if (spawn.Boss == null) unit = Enemy(spawn.Enemy ?? throw new ConfigToSimException("stage", "a spawn names nobody"), null);
            else
            {
                IReadOnlyList<C.Boss> bosses = _config.Tables.BossTable.All;
                C.Boss boss = bosses[ActionFromConfig.IndexOf(bosses, spawn.Boss, row => row.Id)];
                unit = Enemy(boss.Enemy, boss);
            }

            return new UnitSetup { Unit = unit, StartX = spawn.XMilli, StartY = spawn.DepthMilli, ContentBp = content };
        }

        private UnitConfig Enemy(string id, C.Boss? boss)
        {
            int index = ActionFromConfig.IndexOf(_config.Tables.EnemyTable.All, id, one => one.Id);
            C.Enemy row = _config.Tables.EnemyTable.All[index];
            var stats = new List<StatValue>();
            AddResist(row.Resist, stats);
            return new UnitConfig
            {
                Id = index + 1,
                Element = (Element)row.Element,
                Race = (Race)row.Race,
                IsBoss = boss != null,
                MaxHealth = row.Stats.Hp,
                Attack = row.Stats.Atk,
                Defense = row.Stats.Def,
                BaseStats = stats.ToArray(),
                Movement = Movement(row.Movement),
                Actions = EnemyActions(row, boss),
                Break = boss == null ? new BreakSpec() : new BreakSpec
                {
                    BarMax = boss.BreakBar,
                    OrbTicks = Units.ToTicks(boss.OrbMs ?? 0),
                    DamageOnlyWhileBroken = boss.DamageOnlyWhileBroken,
                    DamageOnlyFrom = (DamageType?)boss.DamageOnlyFrom,
                },
            };
        }

        /// <summary>The row without a cooldown is what it does all the time, the others are its skills.</summary>
        private ActionConfig[] EnemyActions(C.Enemy enemy, C.Boss? boss)
        {
            var actions = new List<ActionConfig>();
            bool hasBasic = false;
            int skills = 0;
            foreach (string id in enemy.Skills)
            {
                bool basic = _actions.Row(id, out _).CooldownMs == 0;
                if ((basic && hasBasic) || (!basic && skills == EnemySkills.Length))
                    throw new ConfigToSimException("enemy " + enemy.Id, "one skill without a cooldown and four with one are the most it can have");
                hasBasic |= basic;
                actions.Add(_actions.Make(id, basic ? ActionSlot.Basic : EnemySkills[skills++]));
            }

            if (boss != null) actions.Add(BigAttack(boss));
            return actions.ToArray();
        }

        /// <summary>The boss gauge says when it comes, not a cooldown. Its last hit throws the units back.</summary>
        private ActionConfig BigAttack(C.Boss boss)
        {
            ActionConfig action = _actions.Make(boss.BigAttack, ActionSlot.BossAttack) with { CooldownTicks = 0 };
            if (boss.PushMilli == 0) return action;
            if (action.Hits.Length == 0) throw new ConfigToSimException("boss " + boss.Id, "pushMilli needs a big attack that hits");
            HitConfig last = action.Hits[action.Hits.Length - 1];
            var effects = new EffectConfig[last.Effects.Length + 1];
            Array.Copy(last.Effects, effects, last.Effects.Length);
            effects[last.Effects.Length] = new EffectConfig { Kind = EffectKind.Push, Amount = boss.PushMilli };
            action.Hits[action.Hits.Length - 1] = last with { Effects = effects };
            return action;
        }

        // The width of a body has no key yet: everybody is a point until T-019 adds it here.
        private MovementSpec Movement(C.Movement style)
        {
            C.MovementRules rules = _config.Combat.Movement;
            return new MovementSpec
            {
                Style = (MovementStyle)style,
                SpeedMilli = Units.PerTick(style == C.Movement.Dash ? rules.DashMilliPerSecond : rules.WalkMilliPerSecond),
            };
        }

        private static void AddResist(IReadOnlyList<C.StatusResist> from, List<StatValue> to)
        {
            foreach (C.StatusResist resist in from) to.Add(new StatValue(StatKinds.Resist((StatusKind)resist.Status), resist.Bp));
        }
    }
}
