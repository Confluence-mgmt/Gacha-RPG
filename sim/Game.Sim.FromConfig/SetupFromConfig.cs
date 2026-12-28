using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>What the ability of a worn item is worth, with the level and breaks of that item in it.</summary>
    /// <param name="StrengthBp">Of everything in it that has a size: heals, effects, gauge and break. 10,000 is as written.</param>
    /// <param name="PowerBp">Of its damage, with the strength in it already. 0: it does none.</param>
    public sealed record ItemPower(int StrengthBp, int PowerBp, int CooldownMs);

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
        /// <summary>What those items are worth, by the same places. Where nothing is said, the ability is as written in the config.</summary>
        public ItemPower?[] Worn { get; init; } = Array.Empty<ItemPower?>();
        public int PlayerSlot { get; init; }
        public int UnitSlot { get; init; }
        /// <summary>How far this copy has grown: before it is awakened it has no true_arts, no super_arts and not all
        /// passives yet, and the gauge is smaller. Null: as far as this unit can go.</summary>
        public C.Tier? Tier { get; init; }
        /// <summary>Where it stands at the start. Null: its place in combat.battle.partyPlaces.</summary>
        public int? StartX { get; init; }
        public int? StartY { get; init; }
        public AutoSetup Auto { get; init; } = new AutoSetup();
    }

    /// <summary>A stage and a party as a battle.</summary>
    public sealed class SetupFromConfig
    {
        private static readonly ActionSlot[] EnemySkills = { ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4 };
        private readonly C.GameConfig _config;
        private readonly ActionFromConfig _actions;
        private readonly bool _hasFasterItems;

        private SetupFromConfig(C.GameConfig config, bool isRaid)
        {
            _config = config;
            _actions = new ActionFromConfig(config, isRaid);
            _hasFasterItems = RulesFromConfig.HasFasterItems(config);
        }

        public static BattleSetup Make(C.GameConfig config, string stageId, IReadOnlyList<PlayerUnit> party) =>
            new SetupFromConfig(config, IsRaid(config, stageId)).Setup(stageId, party);

        private BattleSetup Setup(string stageId, IReadOnlyList<PlayerUnit> party)
        {
            C.BattleRules rules = _config.Combat.Battle;
            C.Stage stage = Row(_config, stageId);
            if (party.Count < 1 || party.Count > rules.UnitsPerParty) throw new ConfigToSimException("party", "combat.battle.unitsPerParty allows no party of this size");
            CheckParty(party);
            int content = stage.ContentBp ?? _config.Combat.Damage.ContentBp;
            return new BattleSetup
            {
                Players = Players(party, content),
                Waves = Waves(stage, content),
            };
        }

        /// <summary>A unit has other numbers against a boss of the Weekly Raid, such as for a break bar that arrives shorter.</summary>
        private static bool IsRaid(C.GameConfig config, string stageId)
        {
            foreach (C.Wave wave in Row(config, stageId).Waves)
                foreach (C.Spawn spawn in wave.Enemies)
                    if (spawn.Boss != null && config.Tables.BossTable.TryFindById(spawn.Boss, out C.Boss boss)
                        && config.Tables.EnemyTable.TryFindById(boss.Enemy, out C.Enemy enemy) && enemy.Kind == C.EnemyKind.WeeklyRaid) return true;
            return false;
        }

        private static C.Stage Row(C.GameConfig config, string stageId) =>
            config.Tables.StageTable.All[ActionFromConfig.IndexOf(config.Tables.StageTable.All, stageId, row => row.Id)];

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

        /// <summary>
        /// Every effect, unit, item, enemy, boss and stage once, with the same code as a battle. For the check of a config: what is refused here
        /// would be refused when somebody wants to play. The text says what was being made.
        /// </summary>
        public static IEnumerable<(string Making, ConfigToSimException Problem)> Refusals(C.GameConfig config)
        {
            var found = new List<(string, ConfigToSimException)>();
            void Try(string making, Action make)
            {
                try
                {
                    make();
                }
                catch (ConfigToSimException e)
                {
                    found.Add((making, e));
                }
            }

            var setup = new SetupFromConfig(config, isRaid: false);
            Try("combat", () => RulesFromConfig.Make(config));
            foreach (C.Effect row in config.Tables.EffectTable.All) Try("effect " + row.Id, () => EffectFromConfig.CheckShape(row));
            // As far grown as it can be, so with all it has.
            foreach (C.Unit row in config.Tables.UnitTable.All)
                Try("unit " + row.Id, () => setup.Player(new PlayerUnit { UnitId = row.Id, MaxHealth = row.Stats90.Hp, Attack = row.Stats90.Atk, Defense = row.Stats90.Def, StartX = 0, StartY = 0 }, 0, 0));
            foreach (C.Equipment row in config.Tables.EquipmentTable.All) Try("item " + row.Id, () => setup._actions.Make(row.Skill, ActionSlot.Equip1));
            foreach (C.Enemy row in config.Tables.EnemyTable.All) Try("enemy " + row.Id, () => setup.Enemy(row.Id, null));
            foreach (C.Boss row in config.Tables.BossTable.All) Try("boss " + row.Id, () => setup.Enemy(row.Enemy, row));
            foreach (C.Stage row in config.Tables.StageTable.All) Try("stage " + row.Id, () => setup.Waves(row, 0));
            return found;
        }

        private WaveSetup[] Waves(C.Stage stage, int content)
        {
            C.BattleRules rules = _config.Combat.Battle;
            if (stage.Waves.Count < rules.WavesMin || stage.Waves.Count > rules.WavesMax)
                throw new ConfigToSimException("stage " + stage.Id, "combat.battle.wavesMin and wavesMax allow no such number of waves");
            return Units.Map(stage.Waves, wave => new WaveSetup { Enemies = Units.Map(wave.Enemies, spawn => Spawn(spawn, content)) });
        }

        /// <summary>The settings of the player. Where there are none, those of a new unit.</summary>
        private AutoSetup Auto(AutoSetup given)
        {
            AutoMode[] modes = AutoFromConfig.NewUnitModes(_config.Combat.Auto);
            Array.Copy(given.Modes, modes, given.Modes.Length);
            return given with { Modes = modes };
        }

        private UnitSetup[] Players(IReadOnlyList<PlayerUnit> party, int content)
        {
            var players = new UnitSetup[party.Count];
            for (int i = 0; i < players.Length; i++) players[i] = Player(party[i], i, content);
            return players;
        }

        private UnitSetup Player(PlayerUnit unit, int place, int content)
        {
            IReadOnlyList<C.FieldPlace> places = _config.Combat.Battle.PartyPlaces ?? Array.Empty<C.FieldPlace>();
            if ((unit.StartX == null || unit.StartY == null) && place >= places.Count)
                throw new ConfigToSimException("unit " + unit.UnitId, "it does not say where it starts, and combat.battle.partyPlaces has no place for it");
            foreach (AutoRule rule in unit.Auto.Rules)
                if (!AutoFromConfig.IsOffered(_config.Combat.Auto.Conditions, rule.Condition))
                    throw new ConfigToSimException("auto rule of " + unit.UnitId, "combat.auto.conditions does not offer this condition");
            return new UnitSetup
            {
                Unit = Unit(unit),
                PlayerSlot = unit.PlayerSlot,
                UnitSlot = unit.UnitSlot,
                StartX = unit.StartX ?? places[place].XMilli,
                StartY = unit.StartY ?? places[place].DepthMilli,
                ContentBp = content,
                Auto = Auto(unit.Auto),
            };
        }

        private UnitConfig Unit(PlayerUnit unit)
        {
            int index = ActionFromConfig.IndexOf(_config.Tables.UnitTable.All, unit.UnitId, one => one.Id);
            C.Unit row = _config.Tables.UnitTable.All[index];
            C.Tier tier = unit.Tier ?? row.Tier;
            // One that ascended while its unit still could keeps it, and fights on when the config ends at awakened.
            if (tier > row.Tier && !(tier == C.Tier.Ascended && row.Tier == C.Tier.Awakened)) throw new ConfigToSimException("unit " + row.Id, "it cannot grow that far");
            var actions = new List<ActionConfig>();
            void Add(string? id, ActionSlot slot)
            {
                if (id != null) _actions.Add(id, slot, actions);
            }

            Add(row.Basic, ActionSlot.Basic);
            Add(row.Skill, ActionSlot.Skill);
            Add(row.Arts, ActionSlot.Arts);
            if (tier >= C.Tier.Awakened) Add(row.TrueArts, ActionSlot.TrueArts);
            if (tier >= C.Tier.Awakened) Add(row.SuperArts, ActionSlot.SuperArts);
            if (unit.Equipment.Length > ActionSlot.Equip3 - ActionSlot.Equip1 + 1) throw new ConfigToSimException("unit " + row.Id, "it wears too many items");
            for (int i = 0; i < unit.Equipment.Length; i++)
            {
                if (!(unit.Equipment[i] is { } item)) continue;
                ItemPower? power = i < unit.Worn.Length ? unit.Worn[i] : null;
                if (power != null && (power.StrengthBp < 1 || power.PowerBp < 0 || power.CooldownMs < 1)) throw new ConfigToSimException("item " + item, "it cannot be worth that little");
                C.Equipment worn = _config.Tables.EquipmentTable.All[ItemIndex(item)];
                actions.Add(_actions.Make(worn.Skill, ActionSlot.Equip1 + i, power) with { ItemType = _hasFasterItems ? EffectFromConfig.TypeOf(worn.Type) : ItemType.None });
            }

            var passives = new List<EffectConfig>();
            var moments = new List<MomentConfig>();
            int known = tier >= C.Tier.Awakened ? row.Passives.Count : Math.Min(row.Passives.Count, _config.Combat.Battle.PassivesBeforeAwakening ?? row.Passives.Count);
            for (int i = 0; i < known; i++) _actions.AddPassives(row.Passives[i], passives, moments);
            if (moments.Count > MomentState.Most) throw new ConfigToSimException("unit " + row.Id, "it has more passives with a moment than a fight has room for");
            CheckState(row);
            var stats = new List<StatValue> { new StatValue(StatKind.CriticalRate, row.CriticalChanceBp) };
            AddResist(row.Resist, stats);
            return new UnitConfig
            {
                Id = index + 1,
                Element = (Element)row.Element,
                Race = (Race)row.Race,
                Tier = tier switch { C.Tier.Ascended => UnitTier.Ascended, C.Tier.Awakened => UnitTier.Awakened, _ => UnitTier.Base },
                MaxHealth = unit.MaxHealth,
                Attack = unit.Attack,
                Defense = unit.Defense,
                BaseStats = stats.ToArray(),
                Movement = Movement(row.Movement, 0),
                Actions = actions.ToArray(),
                Passives = passives.ToArray(),
                Moments = moments.ToArray(),
            };
        }

        /// <summary>
        /// What asks for a stage that the unit can never reach would do nothing. Of the whole row, also when this copy has not grown so far:
        /// what it lacks then comes later.
        /// </summary>
        private void CheckState(C.Unit unit)
        {
            bool lights = false, lifts = false;
            int asked = 0;
            void Look(string? id, bool isOther)
            {
                if (id == null) return;
                C.Skill row = _actions.Row(id, out _);
                foreach (C.AppliedEffect applied in row.Effects)
                {
                    C.Effect effect = _config.Tables.EffectTable.All[ActionFromConfig.IndexOf(_config.Tables.EffectTable.All, applied.Effect, one => one.Id)];
                    C.EffectKind kind = effect.Kind;
                    bool comes = applied.ChanceBp > 0 && (effect.OnlyElement ?? unit.Element) == unit.Element && (effect.OnlyRace ?? unit.Race) == unit.Race;
                    // One that comes only in the state cannot be what begins it.
                    lights |= comes && kind == C.EffectKind.Stance && !isOther && applied.Stage == null && Units.ToTicks(effect.DurationMs ?? 0) > 0;
                    lifts |= comes && kind == C.EffectKind.StanceUp;
                    asked = Math.Max(asked, kind == C.EffectKind.StanceUp ? 2 : applied.Stage ?? (kind == C.EffectKind.Stance ? 1 : 0));
                }

                if (row.InStance == null || isOther) return;
                asked = Math.Max(asked, 1);
                Look(row.InStance, true);
            }

            foreach (string? id in new[] { unit.Basic, unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts }) Look(id, false);
            foreach (string id in unit.Passives) Look(id, false);
            if (asked > 0 && !lights) throw new ConfigToSimException("unit " + unit.Id, "it asks for its state, and nothing brings it there");
            if (asked > 1 && !lifts) throw new ConfigToSimException("unit " + unit.Id, "it asks for the second stage, and nothing lifts it there");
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
                Movement = Movement(row.Movement, row.HalfWidthMilli ?? 0),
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

        // The units of players are points: only the width of an enemy decides whether somebody stands inside it.
        private MovementSpec Movement(C.Movement style, int halfWidth)
        {
            C.MovementRules rules = _config.Combat.Movement;
            return new MovementSpec
            {
                Style = (MovementStyle)style,
                HalfWidthMilli = halfWidth,
                SpeedMilli = Units.PerTick(style == C.Movement.Dash ? rules.DashMilliPerSecond : rules.WalkMilliPerSecond),
            };
        }

        private static void AddResist(IReadOnlyList<C.StatusResist> from, List<StatValue> to)
        {
            foreach (C.StatusResist resist in from) to.Add(new StatValue(StatKinds.Resist((StatusKind)resist.Status), resist.Bp));
        }
    }
}
