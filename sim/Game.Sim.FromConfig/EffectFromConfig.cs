using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>One row of effects.json as somebody applies it. What amountBp is a share of: config/README.md.</summary>
    internal static class EffectFromConfig
    {
        /// <param name="id">The number of the row. Two rows on one unit differ in it, also when they do the same.</param>
        /// <param name="isRaid">The fight has a boss of the Weekly Raid.</param>
        /// <param name="isEnemy">An enemy does it, so whoever it hits has no break bar.</param>
        public static EffectConfig Make(C.Effect row, int id, C.AppliedEffect applied, bool isPassive, bool isRaid = false, bool isEnemy = false)
        {
            CheckShape(row);
            EffectConfig effect = Kind(row, isRaid) with
            {
                Id = id,
                Target = applied.Target switch
                {
                    C.EffectTarget.Hit => EffectTarget.HitTarget,
                    C.EffectTarget.Self => EffectTarget.Self,
                    C.EffectTarget.Ally => EffectTarget.LowestHealthAlly,
                    C.EffectTarget.Allies => EffectTarget.AllAllies,
                    C.EffectTarget.Enemies => EffectTarget.AllEnemies,
                    C.EffectTarget.OtherAllies => EffectTarget.OtherAllies,
                    _ => throw new ConfigToSimException("effect " + row.Id, "the sim does not know who it is for"),
                },
                Stage = applied.Stage ?? 0,
                OnlyElement = (Element?)row.OnlyElement,
                OnlyRace = (Race?)row.OnlyRace,
                ChanceBp = applied.ChanceBp,
                // 0 on an ailment: the time in status.json.
                DurationTicks = row.DurationMs is { } ms ? Units.ToTicks(ms) : isPassive ? SimInfo.Forever : 0,
                CanStack = row.Stacks,
                // Those that do not stack are one group for each thing they do. One that stacks stands apart from them all.
                StackGroup = row.Stacks ? id : 0,
                MaxStacks = row.MaxStacks ?? 0,
                MostAtHealthBp = row.MostAtHealthBp ?? 0,
            };
            if (isPassive && effect.Target == EffectTarget.HitTarget) throw new ConfigToSimException("effect " + row.Id, "a passive hits nobody");
            if (WhyNot(effect, isPassive, isEnemy) is { } reason) throw new ConfigToSimException("effect " + row.Id, reason);
            // With 0 ticks it would end in the tick it came. And a row without an end belongs to a passive: on both, one would replace the other.
            if (row.DurationMs == null && !isPassive && !row.ThisAction && NeedsTime(effect.Kind))
                throw new ConfigToSimException("effect " + row.Id, "it needs \"durationMs\" on everything but a passive that is always there");
            if (row.ThisAction && WhyNotInThisAction(effect, isPassive) is { } why) throw new ConfigToSimException("effect " + row.Id, why);
            if (row.MaxStacks != null && effect.Kind == EffectKind.Heal && effect.DurationTicks == 0)
                throw new ConfigToSimException("effect " + row.Id, "\"maxStacks\" is for what lasts, and this heal comes at once");
            return effect;
        }

        private static string? WhyNotInThisAction(EffectConfig effect, bool isPassive)
        {
            if (isPassive) return "\"thisAction\" is for an ability with damage, and a passive has no action";
            if (effect.Target != EffectTarget.Self) return "a bonus for this action is for whoever strikes: \"self\"";
            return effect.ChanceBp < SimInfo.FullBp ? "a bonus for this action is there or not: \"chanceBp\" 10000" : null;
        }

        /// <summary>
        /// What is wrong with a row whoever has it: keys that its kind does not read, or that do not go together. Also asked for every row by itself, so that one that
        /// nobody has yet is refused too.
        /// </summary>
        public static void CheckShape(C.Effect row)
        {
            ConfigToSimException Refused(string reason) => new ConfigToSimException("effect " + row.Id, reason);
            if (row.Kind == C.EffectKind.SpendHealth && row.DurationMs < 1_000) throw Refused("a price each second for less than a second is never paid");
            if (row.Kind == C.EffectKind.HealByDamage && row.AmountBp > SimInfo.FullBp) throw Refused("no more than all of the damage can come back: 10000 is the whole");
            if (row.MostAtHealthBp == null && row.MaxStacks == null && !row.ThisAction) return;

            EffectConfig effect = Kind(row, false);
            bool isBonus = effect.Kind == EffectKind.StatBuff, isSwitch = effect.StatKind == StatKind.SuperCritical;
            if (row.MostAtHealthBp != null && (!isBonus || isSwitch)) throw Refused("\"mostAtHealthBp\" is for a bonus with an \"amountBp\", and " + row.Kind + " has none that could grow");
            if (row.MostAtHealthBp is < 1 or >= SimInfo.FullBp) throw Refused("\"mostAtHealthBp\" is a share of the health above 0 and under 10000");
            if (row.MaxStacks != null)
            {
                if (!row.Stacks) throw Refused("\"maxStacks\" needs \"stacks\": true, or there is never more than one");
                if (row.MaxStacks < 2) throw Refused("\"maxStacks\" is 2 or more. For one at a time: \"stacks\": false");
                if (isSwitch || !(isBonus || effect.Kind == EffectKind.Barrier || effect.Kind == EffectKind.Heal || effect.Kind == EffectKind.Drain))
                    throw Refused("\"maxStacks\" is for a bonus, a barrier, or what is healed or paid each second, and " + row.Kind + " has no layers");
            }

            if (!row.ThisAction) return;
            if (!isBonus || !IsOfAnAttacker(effect.StatKind)) throw Refused("\"thisAction\" is for a bonus that makes hits stronger, and " + row.Kind + " is none");
            if (row.DurationMs != null) throw Refused("\"thisAction\" lasts as long as the action, \"durationMs\" says nothing");
            if (row.MostAtHealthBp != null || row.MaxStacks != null) throw Refused("\"thisAction\" neither grows nor has layers");
        }

        /// <summary>What a hit reads of the one who strikes, and of nobody else.</summary>
        internal static bool IsOfAnAttacker(StatKind stat) =>
            stat == StatKind.AttackUp || (stat >= StatKind.IgnoreDefense && stat <= StatKind.SpiritKiller)
            || stat == StatKind.CriticalRate || stat == StatKind.CriticalDamageUp || stat == StatKind.SuperCritical || stat == StatKind.HealByDamage;

        private static bool IsOnItems(StatKind stat) => stat >= StatKind.ItemSpeedUp && stat <= StatKind.SupportItemSpeedUp;

        private const string HelpsAnEnemy = "it would help an enemy. It is for \"self\", \"ally\", \"allies\" or \"other_allies\"";

        /// <summary>These would do nothing, or the opposite of what was meant, and nobody would be told.</summary>
        private static string? WhyNot(EffectConfig effect, bool isPassive, bool isEnemy)
        {
            if (isPassive && effect.Stage > 0 && effect.Target != EffectTarget.Self) return "a passive that asks for a stage is for \"self\"";
            bool forOthers = effect.Target == EffectTarget.HitTarget || effect.Target == EffectTarget.AllEnemies;
            switch (effect.Kind)
            {
                case EffectKind.Revive:
                case EffectKind.SpendHealth:
                case EffectKind.Drain:
                case EffectKind.CooldownCut:
                case EffectKind.ItemsReady:
                case EffectKind.BreakDamage:
                    if (isPassive) return "a passive gives it at the start of the fight, where it is of no use";
                    break;
                case EffectKind.Stance:
                case EffectKind.StanceUp:
                    if (isPassive) return "a state begins with an ability or a moment, not with the fight";
                    if (effect.Kind == EffectKind.StanceUp && effect.Stage >= StanceState.Most) return "there is nothing above the second stage";
                    return effect.Target == EffectTarget.Self ? null : "a unit brings only itself into its state: \"self\"";
                case EffectKind.BreakBarCut:
                    return isPassive && effect.Target == EffectTarget.AllEnemies ? null : "only a passive can have it, for \"enemies\"";
            }

            bool onBar = effect.Kind == EffectKind.BreakDamage || effect.StatKind == StatKind.BreakDamageUp || effect.StatKind == StatKind.BreakDamageTakenUp;
            if (isEnemy && onBar) return "an enemy fights units, and they have no break bar: only units and items may have it";
            bool onItems = effect.Kind == EffectKind.ItemsReady || IsOnItems(effect.StatKind);
            if (isEnemy && onItems) return "an enemy has no items";
            if (effect.Kind == EffectKind.StatBuff)
            {
                return effect.StatKind switch
                {
                    StatKind.BreakDamageTakenUp when !forOthers => "it is for \"hit\" or \"enemies\", nobody else has a break bar",
                    StatKind.AttackUp when forOthers => HelpsAnEnemy,
                    StatKind.BreakDamageUp when forOthers => HelpsAnEnemy,
                    StatKind.HealingUp when forOthers => HelpsAnEnemy,
                    StatKind.HealByDamage when forOthers => HelpsAnEnemy,
                    _ when forOthers && IsOnItems(effect.StatKind) => HelpsAnEnemy,
                    _ => null,
                };
            }

            return effect.Kind switch
            {
                EffectKind.Revive when forOthers || effect.Target == EffectTarget.Self => "it is for allies, and nobody calls himself back",
                EffectKind.SpendHealth or EffectKind.Drain when effect.Target != EffectTarget.Self => "a unit pays with its own health only: \"self\"",
                EffectKind.ItemsReady when effect.Target != EffectTarget.Self => "a unit makes only its own items ready: \"self\"",
                EffectKind.Heal when forOthers => HelpsAnEnemy,
                EffectKind.CooldownCut when forOthers => HelpsAnEnemy,
                EffectKind.Taunt when forOthers => "it is for whoever wants to be hit, not for the enemies",
                EffectKind.BreakDamage when !forOthers => "it is for \"hit\" or \"enemies\", nobody else has a break bar",
                _ => null,
            };
        }

        /// <summary>The rest happens at once, or, for an ailment, has its time in status.json.</summary>
        private static bool NeedsTime(EffectKind kind) =>
            kind == EffectKind.StatBuff || kind == EffectKind.Barrier || kind == EffectKind.Cover || kind == EffectKind.Taunt || kind == EffectKind.GaugePerSecond
            || kind == EffectKind.Stance;

        private static EffectConfig Kind(C.Effect row, bool isRaid)
        {
            long bp = row.AmountBp ?? 0;
            if (row.Element != null && row.DamageType != null) throw new ConfigToSimException("effect " + row.Id, "it names an element and a damageType, only one of them can hold");
            EffectConfig Buff(StatKind stat) => new EffectConfig { Kind = EffectKind.StatBuff, StatKind = stat, RateBp = bp };
            switch (row.Kind)
            {
                case C.EffectKind.Status: return new EffectConfig { Kind = EffectKind.Ailment, StatusKind = Status(row), Level = row.Level ?? 1 };
                case C.EffectKind.Cleanse: return new EffectConfig { Kind = EffectKind.Cleanse };
                case C.EffectKind.Heal: return new EffectConfig { Kind = EffectKind.Heal, RateBp = bp, Basis = AmountBasis.TargetMaxHealth };
                case C.EffectKind.Barrier: return new EffectConfig { Kind = EffectKind.Barrier, RateBp = bp, Basis = AmountBasis.SourceMaxHealth };
                case C.EffectKind.Cover: return new EffectConfig { Kind = EffectKind.Cover };
                case C.EffectKind.GaugeGift: return new EffectConfig { Kind = EffectKind.GaugeGift, Amount = (long)(row.Gauge ?? 0) * Units.Milli };
                case C.EffectKind.GaugePerSecond:
                    return new EffectConfig
                    {
                        Kind = EffectKind.GaugePerSecond,
                        Amount = row.GaugeMilliPerSecond ?? 0,
                        GaugeCategory = (GaugeCategory)(row.Category ?? throw Lacks(row, "category")),
                    };
                case C.EffectKind.AtkUp: return Buff(StatKind.AttackUp);
                case C.EffectKind.AtkDown: return Buff(StatKind.AttackDown);
                case C.EffectKind.DefUp: return Buff(StatKind.DefenseUp);
                case C.EffectKind.DefDown: return Buff(StatKind.DefenseDown);
                case C.EffectKind.IgnoreDef: return Buff(StatKind.IgnoreDefense);
                case C.EffectKind.DamageUp: return Buff(StatKind.DamageUp);
                case C.EffectKind.PhysicalDamageUp: return Buff(StatKind.PhysicalDamageUp);
                case C.EffectKind.MagicDamageUp: return Buff(StatKind.MagicDamageUp);
                case C.EffectKind.ElementDamageUp: return Buff(StatKinds.DamageUp((Element)(row.Element ?? throw Lacks(row, "element"))));
                case C.EffectKind.ArtsDamageUp: return Buff(StatKind.ArtsDamageUp);
                // Killers are against a race only (spec 21). One against an element would do nothing.
                case C.EffectKind.Killer when row.Element != null: throw new ConfigToSimException("effect " + row.Id, "a killer is against a race, never against an element");
                case C.EffectKind.Killer: return Buff(StatKinds.Killer((Race)(row.Race ?? throw Lacks(row, "race"))));
                case C.EffectKind.ResistanceDown when row.DamageType is { } weakType: return Buff(StatKinds.ResistDown((DamageType)weakType));
                case C.EffectKind.ResistanceUp when row.DamageType is { } strongType: return Buff(StatKinds.ResistUp((DamageType)strongType));
                case C.EffectKind.DamageTakenUp:
                case C.EffectKind.ResistanceDown:
                    return Buff(row.Element is { } weak ? StatKinds.ResistDown((Element)weak) : StatKind.DamageTakenUp);
                case C.EffectKind.ResistanceUp:
                case C.EffectKind.Mitigation:
                    return Buff(row.Element is { } strong ? StatKinds.ResistUp((Element)strong) : StatKind.DamageTakenDown);
                case C.EffectKind.CriticalUp: return Buff(StatKind.CriticalRate);
                case C.EffectKind.CriticalResistanceUp: return Buff(StatKind.CriticalResist);
                case C.EffectKind.CriticalDamageUp: return Buff(StatKind.CriticalDamageUp);
                // It is there or not, any value above 0 does it.
                case C.EffectKind.SuperCritical: return Buff(StatKind.SuperCritical) with { RateBp = SimInfo.FullBp };
                case C.EffectKind.StatusResistanceUp: return Buff(StatKinds.Resist(Status(row)));
                case C.EffectKind.Revive: return new EffectConfig { Kind = EffectKind.Revive, RateBp = bp, Basis = AmountBasis.TargetMaxHealth };
                case C.EffectKind.SpendHealth: return new EffectConfig { Kind = row.DurationMs == null ? EffectKind.SpendHealth : EffectKind.Drain, RateBp = bp, Basis = AmountBasis.TargetMaxHealth };
                case C.EffectKind.CooldownCut: return new EffectConfig { Kind = EffectKind.CooldownCut, Amount = Units.ToTicks(row.CooldownMs ?? throw Lacks(row, "cooldownMs")) };
                case C.EffectKind.Taunt: return new EffectConfig { Kind = EffectKind.Taunt };
                case C.EffectKind.BreakDamage: return new EffectConfig { Kind = EffectKind.BreakDamage, Amount = row.BreakValue ?? throw Lacks(row, "breakValue") };
                case C.EffectKind.BreakDamageUp: return Buff(StatKind.BreakDamageUp);
                case C.EffectKind.BreakDamageTakenUp: return Buff(StatKind.BreakDamageTakenUp);
                case C.EffectKind.BreakBarCut:
                    // Asked for in every fight, or it would be missed only in a raid.
                    int inRaid = row.RaidAmountBp ?? throw Lacks(row, "raidAmountBp");
                    return new EffectConfig { Kind = EffectKind.BreakBarCut, RateBp = isRaid ? inRaid : bp };
                case C.EffectKind.Stance: return new EffectConfig { Kind = EffectKind.Stance };
                case C.EffectKind.StanceUp: return new EffectConfig { Kind = EffectKind.StanceUp };
                case C.EffectKind.HealingUp: return Buff(StatKind.HealingUp);
                case C.EffectKind.EquipmentSpeedUp: return Buff(StatKinds.ItemSpeedUp(row.EquipmentType is { } type ? TypeOf(type) : ItemType.None));
                case C.EffectKind.HealByDamage: return Buff(StatKind.HealByDamage);
                case C.EffectKind.EquipmentReady: return new EffectConfig { Kind = EffectKind.ItemsReady };
                default: throw new ConfigToSimException("effect " + row.Id, "the sim does not know this kind");
            }
        }

        /// <summary>The words of the config, one place further: the first one here is None.</summary>
        public static ItemType TypeOf(C.SlotType type) => ItemType.Physical + (int)type;

        private static StatusKind Status(C.Effect row) => (StatusKind)(row.Status ?? throw Lacks(row, "status"));

        private static ConfigToSimException Lacks(C.Effect row, string key) => new ConfigToSimException("effect " + row.Id, "it needs \"" + key + "\"");
    }
}
