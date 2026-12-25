using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>One row of effects.json as somebody applies it. What amountBp is a share of: config/README.md.</summary>
    internal static class EffectFromConfig
    {
        /// <param name="id">The number of the row. Two rows on one unit differ in it, also when they do the same.</param>
        public static EffectConfig Make(C.Effect row, int id, C.AppliedEffect applied, bool isPassive)
        {
            EffectConfig effect = Kind(row) with
            {
                Id = id,
                Target = applied.Target switch
                {
                    C.EffectTarget.Hit => EffectTarget.HitTarget,
                    C.EffectTarget.Self => EffectTarget.Self,
                    C.EffectTarget.Ally => EffectTarget.LowestHealthAlly,
                    C.EffectTarget.Allies => EffectTarget.AllAllies,
                    C.EffectTarget.Enemies => EffectTarget.AllEnemies,
                    _ => throw new ConfigToSimException("effect " + row.Id, "the sim does not know who it is for"),
                },
                OnlyElement = (Element?)row.OnlyElement,
                OnlyRace = (Race?)row.OnlyRace,
                ChanceBp = applied.ChanceBp,
                // 0 on an ailment: the time in status.json.
                DurationTicks = row.DurationMs is { } ms ? Units.ToTicks(ms) : isPassive ? SimInfo.Forever : 0,
                CanStack = row.Stacks,
                // Those that do not stack are one group for each thing they do. One that stacks stands apart from them all.
                StackGroup = row.Stacks ? id : 0,
            };
            if (isPassive && effect.Target == EffectTarget.HitTarget) throw new ConfigToSimException("effect " + row.Id, "a passive hits nobody");
            // With 0 ticks it would end in the tick it came. And a row without an end belongs to a passive: on both, one would replace the other.
            if (row.DurationMs == null && !isPassive && NeedsTime(effect.Kind))
                throw new ConfigToSimException("effect " + row.Id, "it needs \"durationMs\" on everything but a passive");
            return effect;
        }

        /// <summary>The rest happens at once, or, for an ailment, has its time in status.json.</summary>
        private static bool NeedsTime(EffectKind kind) =>
            kind == EffectKind.StatBuff || kind == EffectKind.Barrier || kind == EffectKind.Cover || kind == EffectKind.GaugePerSecond;

        private static EffectConfig Kind(C.Effect row)
        {
            long bp = row.AmountBp ?? 0;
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
                default: throw new ConfigToSimException("effect " + row.Id, "the sim does not know this kind");
            }
        }

        private static StatusKind Status(C.Effect row) => (StatusKind)(row.Status ?? throw Lacks(row, "status"));

        private static ConfigToSimException Lacks(C.Effect row, string key) => new ConfigToSimException("effect " + row.Id, "it needs \"" + key + "\"");
    }
}
