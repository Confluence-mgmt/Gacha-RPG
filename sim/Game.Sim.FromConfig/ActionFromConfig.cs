using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>One row of skills.json as an action in a slot, or as passives.</summary>
    internal sealed class ActionFromConfig
    {
        private readonly C.GameConfig _config;
        private readonly bool _isRaid;

        /// <param name="isRaid">The fight has a boss of the Weekly Raid.</param>
        public ActionFromConfig(C.GameConfig config, bool isRaid = false)
        {
            _config = config;
            _isRaid = isRaid;
        }

        /// <param name="item">Of a worn item. Null: as written.</param>
        public ActionConfig Make(string id, ActionSlot slot, ItemPower? item = null)
        {
            C.Skill row = Row(id, out int number);
            if (row.When != null || row.OncePerFight) throw new ConfigToSimException("skill " + id, "only a passive has a moment");
            if (row.InStance != null && !IsOfAUnit(row.Kind)) throw new ConfigToSimException("skill " + id, "only an ability of a unit has another one for its state");
            int duration = row.DurationTicks;
            // Without hits: at the moment that its kind has, so that a longer one heals no later. Else halfway through.
            int withoutHits = RulesOf(row.Kind)?.EffectsAtTick ?? duration / 2;
            HitConfig[] hits = Hits(row, withoutHits, item);
            var others = new List<EffectConfig>();
            var bonuses = new List<EffectConfig>();
            foreach (C.AppliedEffect applied in row.Effects)
                if (applied.Target != C.EffectTarget.Hit) (IsForThisAction(applied) ? bonuses : others).Add(Sized(Effect(applied, row), item));
            return new ActionConfig
            {
                Id = number,
                Slot = slot,
                Element = (Element)(row.Element ?? C.Element.Neutral),
                DamageType = (DamageType)(row.DamageType ?? C.DamageType.Physical),
                GaugeCostMilli = CostOf(slot) * Units.Milli,
                CooldownTicks = Units.ToTicks(item?.CooldownMs ?? row.CooldownMs),
                DurationTicks = duration,
                ReachMilli = row.ReachMilli ?? 0,
                Area = row.Area == null ? new AreaSpec() : new AreaSpec
                {
                    Shape = (AreaShape)row.Area.Type,
                    WidthMilli = row.Area.WidthMilli,
                    DepthMilli = row.Area.DepthMilli,
                    IsGround = row.Area.Ground,
                },
                Hits = hits,
                Effects = others.ToArray(),
                // With the last hit, so that nothing strengthens its own later hits.
                EffectsAtTick = hits.Length > 0 ? hits[hits.Length - 1].AtTick : withoutHits,
                OnlyRevives = OnlyRevives(hits, others),
                Bonuses = bonuses.ToArray(),
            };
        }

        /// <summary>The row and, if it names one, the row that takes its place while the unit is in its state. The first one always stands first.</summary>
        public void Add(string id, ActionSlot slot, List<ActionConfig> to)
        {
            to.Add(Make(id, slot));
            if (!(Row(id, out _).InStance is { } other)) return;
            if (Row(other, out _).InStance != null) throw new ConfigToSimException("skill " + id, "the one that takes its place names another one, and that one would never come");
            to.Add(Make(other, slot) with { InStance = true });
        }

        /// <summary>Items and enemies have no state: an item is for whoever wears it.</summary>
        private static bool IsOfAUnit(C.ActionKind kind) => kind != C.ActionKind.Equipment && kind != C.ActionKind.Enemy;

        /// <summary>What it costs is no reason to use it. Anything else that it does is one.</summary>
        private static bool OnlyRevives(HitConfig[] hits, List<EffectConfig> others)
        {
            var effects = new List<EffectConfig>(others);
            foreach (HitConfig hit in hits)
            {
                if (hit.RateBp > 0 || hit.BreakDamage > 0) return false;
                effects.AddRange(hit.Effects);
            }

            bool revives = false;
            foreach (EffectConfig effect in effects)
            {
                if (effect.Kind != EffectKind.Revive && effect.Kind != EffectKind.SpendHealth && effect.Kind != EffectKind.Drain) return false;
                revives |= effect.Kind == EffectKind.Revive;
            }

            return revives;
        }

        public C.Skill Row(string id, out int number)
        {
            number = 1 + IndexOf(_config.Tables.SkillTable.All, id, row => row.Id);
            return _config.Tables.SkillTable.FindById(id);
        }

        /// <summary>One that is always there gives its effects, one with a moment is a thing of its own.</summary>
        public void AddPassives(string id, List<EffectConfig> to, List<MomentConfig> moments)
        {
            C.Skill row = Row(id, out _);
            if (row.When is { } when) moments.Add(MakeMoment(row, (Moment)when));
            else if (row.OncePerFight) throw new ConfigToSimException("skill " + id, "\"oncePerFight\" needs \"when\"");
            else if (row.InStance != null) throw new ConfigToSimException("skill " + id, "only an ability of a unit has another one for its state");
            else foreach (C.AppliedEffect applied in row.Effects) to.Add(Effect(applied, row, isPassive: true));
        }

        /// <summary>What would do nothing is refused, and so is a team that never falls.</summary>
        private MomentConfig MakeMoment(C.Skill row, Moment when)
        {
            string where = "skill " + row.Id;
            if (row.InStance != null) throw new ConfigToSimException(where, "only an ability of a unit has another one for its state");
            if (row.Effects.Count == 0) throw new ConfigToSimException(where, "its moment brings nothing");
            var effects = new List<EffectConfig>();
            foreach (C.AppliedEffect applied in row.Effects)
            {
                EffectConfig effect = Effect(applied, row);
                bool revives = effect.Kind == EffectKind.Revive;
                if (when == Moment.SelfFell && effect.Stage > 0) throw new ConfigToSimException(where, "who fell is in no state any more, so nothing can ask for its stage");
                if (effect.Target == EffectTarget.HitTarget) throw new ConfigToSimException(where, "a passive hits nobody");
                if (revives && !row.OncePerFight) throw new ConfigToSimException(where, "without \"oncePerFight\" a team that calls back would never fall");
                if (when == Moment.SelfFell && revives && effect.Target != EffectTarget.OtherAllies) throw new ConfigToSimException(where, "nobody calls himself back: \"other_allies\"");
                if (when == Moment.SelfFell && (effect.Target == EffectTarget.Self || effect.Kind == EffectKind.Cover)) throw new ConfigToSimException(where, "who fell gets nothing and covers nobody");
                if (when == Moment.SelfFell && effect.MostAtHealthBp > 0) throw new ConfigToSimException(where, "for who fell nothing grows with the health he has lost");
                effects.Add(effect);
            }

            return new MomentConfig { When = when, OncePerFight = row.OncePerFight, Effects = effects.ToArray() };
        }

        private EffectConfig Effect(C.AppliedEffect applied, C.Skill of, bool isPassive = false)
        {
            int index = IndexOf(_config.Tables.EffectTable.All, applied.Effect, row => row.Id);
            C.EffectKind kind = _config.Tables.EffectTable.All[index].Kind;
            if (applied.Stage is < 1 or > StanceState.Most) throw new ConfigToSimException("skill " + of.Id, "a state has no such stage");
            if (!IsOfAUnit(of.Kind) && (applied.Stage != null || kind == C.EffectKind.Stance || kind == C.EffectKind.StanceUp)) throw new ConfigToSimException("skill " + of.Id, "only a unit has a state");
            EffectConfig effect = EffectFromConfig.Make(_config.Tables.EffectTable.All[index], index + 1, applied, isPassive, _isRaid, of.Kind == C.ActionKind.Enemy);
            bool inThisAction = IsForThisAction(applied);
            if (inThisAction && of.Kind == C.ActionKind.Passive) throw new ConfigToSimException("skill " + of.Id, applied.Effect + ": \"thisAction\" is for an ability with damage, and a passive has no action");
            if (inThisAction && ((of.PowerBp ?? 0) == 0 || of.Hits.Count == 0)) throw new ConfigToSimException("skill " + of.Id, applied.Effect + ": \"thisAction\" is for an ability with damage, and this one does none");
            return ConditionFromConfig.Add(_config, applied, of, effect, isPassive, inThisAction);
        }

        private bool IsForThisAction(C.AppliedEffect applied) =>
            _config.Tables.EffectTable.All[IndexOf(_config.Tables.EffectTable.All, applied.Effect, row => row.Id)].ThisAction;

        /// <summary>
        /// With the strength of an item: heals, barriers, buffs and gauge have a size. How often and how long, an ailment and what
        /// is only there or not have none. What a unit pays is no strength: a weaker item is not cheaper.
        /// </summary>
        private static EffectConfig Sized(EffectConfig effect, ItemPower? item) => item == null || effect.StatKind == StatKind.SuperCritical || effect.Kind == EffectKind.SpendHealth || effect.Kind == EffectKind.Drain ? effect
            : effect with { RateBp = Of(effect.RateBp, item), Amount = Of(effect.Amount, item) };

        private static long Of(long written, ItemPower? item) => item == null ? written : written * item.StrengthBp / SimInfo.FullBp;

        /// <summary>
        /// Shares out power and break. Each hit gets what the shares up to it are worth less what is given already, so the sum is
        /// exact whatever is rounded. Effects on whoever is hit come with the last hit, once for each target.
        /// </summary>
        private HitConfig[] Hits(C.Skill row, int withoutHits, ItemPower? item)
        {
            long wholePower = item?.PowerBp ?? row.PowerBp ?? 0, wholeBreak = Of(row.BreakValue, item);
            var effects = new List<EffectConfig>();
            foreach (C.AppliedEffect applied in row.Effects)
                if (applied.Target == C.EffectTarget.Hit) effects.Add(Sized(Effect(applied, row), item));

            // No hits, but something for whoever is hit: one hit without power, which does no damage.
            if (row.Hits.Count == 0)
            {
                if (effects.Count == 0 && wholeBreak == 0) return Array.Empty<HitConfig>();
                return new[] { new HitConfig { AtTick = withoutHits, BreakDamage = (int)wholeBreak, Effects = effects.ToArray() } };
            }

            var hits = new HitConfig[row.Hits.Count];
            long share = 0, power = 0, broken = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                share += row.Hits[i].ShareBp;
                long powerSoFar = wholePower * share / SimInfo.FullBp, brokenSoFar = wholeBreak * share / SimInfo.FullBp;
                hits[i] = new HitConfig
                {
                    AtTick = row.Hits[i].AtTick,
                    RateBp = powerSoFar - power,
                    BreakDamage = (int)(brokenSoFar - broken),
                    Effects = i == hits.Length - 1 ? effects.ToArray() : Array.Empty<EffectConfig>(),
                };
                power = powerSoFar;
                broken = brokenSoFar;
            }

            return hits;
        }

        /// <summary>What the config says about all actions of a kind. Null: nothing.</summary>
        private C.ActionRules? RulesOf(C.ActionKind kind) => kind switch
        {
            C.ActionKind.Skill => _config.Combat.Actions.Skill,
            C.ActionKind.Arts => _config.Combat.Actions.Arts,
            _ => null,
        };

        private int CostOf(ActionSlot slot)
        {
            C.ActionsRules rules = _config.Combat.Actions;
            return slot switch
            {
                ActionSlot.Skill => rules.Skill.GaugeCost,
                ActionSlot.Arts => rules.Arts.GaugeCost,
                ActionSlot.TrueArts => rules.TrueArts.GaugeCost,
                ActionSlot.SuperArts => rules.SuperArts.GaugeCost,
                ActionSlot.Equip1 or ActionSlot.Equip2 or ActionSlot.Equip3 => rules.Equipment.GaugeCost,
                _ => 0,
            };
        }

        /// <summary>The place of a row. The tables are sorted by id, so it is the same on every device with the same config.</summary>
        public static int IndexOf<T>(IReadOnlyList<T> rows, string id, Func<T, string> idOf)
        {
            for (int i = 0; i < rows.Count; i++)
                if (string.Equals(idOf(rows[i]), id, StringComparison.Ordinal)) return i;
            throw new ConfigToSimException("\"" + id + "\"", "there is no such row in the config");
        }
    }
}
