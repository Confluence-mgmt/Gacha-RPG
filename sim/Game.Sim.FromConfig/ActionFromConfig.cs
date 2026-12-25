using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>One row of skills.json as an action in a slot, or as passives.</summary>
    internal sealed class ActionFromConfig
    {
        private readonly C.GameConfig _config;

        public ActionFromConfig(C.GameConfig config) => _config = config;

        public ActionConfig Make(string id, ActionSlot slot)
        {
            C.Skill row = Row(id, out int number);
            int duration = row.DurationTicks;
            HitConfig[] hits = Hits(row, duration / 2);
            var others = new List<EffectConfig>();
            foreach (C.AppliedEffect applied in row.Effects)
                if (applied.Target != C.EffectTarget.Hit) others.Add(Effect(applied, false));
            return new ActionConfig
            {
                Id = number,
                Slot = slot,
                Element = (Element)(row.Element ?? C.Element.Neutral),
                DamageType = (DamageType)(row.DamageType ?? C.DamageType.Physical),
                GaugeCostMilli = CostOf(slot) * Units.Milli,
                CooldownTicks = Units.ToTicks(row.CooldownMs),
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
                // With the first hit, or without hits halfway through.
                EffectsAtTick = hits.Length > 0 ? hits[0].AtTick : duration / 2,
            };
        }

        public C.Skill Row(string id, out int number)
        {
            number = 1 + IndexOf(_config.Tables.SkillTable.All, id, row => row.Id);
            return _config.Tables.SkillTable.FindById(id);
        }

        public void AddPassives(string id, List<EffectConfig> to)
        {
            foreach (C.AppliedEffect applied in Row(id, out _).Effects) to.Add(Effect(applied, true));
        }

        private EffectConfig Effect(C.AppliedEffect applied, bool isPassive)
        {
            int index = IndexOf(_config.Tables.EffectTable.All, applied.Effect, row => row.Id);
            return EffectFromConfig.Make(_config.Tables.EffectTable.All[index], index + 1, applied, isPassive);
        }

        /// <summary>
        /// Shares out power and break. Each hit gets what the shares up to it are worth less what is given already, so the sum is
        /// exact whatever is rounded. Effects on whoever is hit come with the first hit, once for each target.
        /// </summary>
        private HitConfig[] Hits(C.Skill row, int middle)
        {
            var effects = new List<EffectConfig>();
            foreach (C.AppliedEffect applied in row.Effects)
                if (applied.Target == C.EffectTarget.Hit) effects.Add(Effect(applied, false));

            // No hits, but something for whoever is hit: one hit without power, which does no damage.
            if (row.Hits.Count == 0)
            {
                if (effects.Count == 0 && row.BreakValue == 0) return Array.Empty<HitConfig>();
                return new[] { new HitConfig { AtTick = middle, BreakDamage = row.BreakValue, Effects = effects.ToArray() } };
            }

            var hits = new HitConfig[row.Hits.Count];
            long share = 0, power = 0, broken = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                share += row.Hits[i].ShareBp;
                long powerSoFar = (row.PowerBp ?? 0) * share / SimInfo.FullBp, brokenSoFar = row.BreakValue * share / SimInfo.FullBp;
                hits[i] = new HitConfig
                {
                    AtTick = row.Hits[i].AtTick,
                    RateBp = powerSoFar - power,
                    BreakDamage = (int)(brokenSoFar - broken),
                    Effects = i == 0 ? effects.ToArray() : Array.Empty<EffectConfig>(),
                };
                power = powerSoFar;
                broken = brokenSoFar;
            }

            return hits;
        }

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
