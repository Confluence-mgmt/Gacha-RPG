using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Config;
using Game.Menu;
using Game.Strings;

namespace Game.Units
{
    /// <summary>
    /// What a skill does, in words, out of the numbers of /config. Nobody writes these sentences for each unit, so they are never older than
    /// the numbers. A new kind of effect needs one line: units.fx.[kind].
    /// </summary>
    public static class KitWords
    {
        /// <param name="powerBp">Of an item as it is now, from the server. Null: as it is written down.</param>
        /// <param name="strengthBp">How much of its written strength an effect of this item has now.</param>
        public static IReadOnlyList<string> Lines(StringTable words, GameConfig config, string id, int? powerBp = null, int strengthBp = 10_000)
        {
            var lines = new List<string>();
            if (!config.Tables.SkillTable.TryFindById(id, out var skill)) return lines;
            var power = powerBp ?? skill.PowerBp ?? 0;
            if (power > 0 && skill.Hits.Count > 0)
                lines.Add(words.Text(TextIds.Damage,
                    ("power", Percent(power)),
                    ("element", words.Text(TextIds.ElementName + Key(skill.Element ?? Element.Neutral))),
                    ("kind", words.Text(TextIds.DamageKind + Key(skill.DamageType ?? DamageType.Physical))),
                    ("area", words.Text(TextIds.Area + Key(skill.Area?.Type ?? AreaType.Single)))));
            foreach (var applied in skill.Effects)
                if (config.Tables.EffectTable.TryFindById(applied.Effect, out var effect)) lines.Add(Effect(words, applied, effect, strengthBp, skill.Kind == ActionKind.Passive && skill.When == null));
            // A passive with a moment is one thing: what stands before its first line is for all of them.
            if (skill.When is { } when && lines.Count > 0)
                lines[0] = words.Text(skill.OncePerFight ? TextIds.OnOnce : TextIds.On, ("when", words.Text(TextIds.When + Key(when))), ("what", lines[0]));
            if (skill.InStance is { } other && config.Tables.SkillTable.TryFindById(other, out var inState))
            {
                // Its Break too: the head of the page has room for one only.
                var all = Lines(words, config, other).ToList();
                if (inState.BreakValue > 0) all.Add(words.Text(TextIds.BreakOf, ("value", Written.Number(inState.BreakValue))));
                lines.Add(words.Text(TextIds.Instead, ("what", Sentences(words, all))));
            }
            return lines;
        }

        /// <summary>The lines one after the other, each with a full stop. Some texts end with one already.</summary>
        public static string Sentences(StringTable words, IEnumerable<string> lines) =>
            string.Join(" ", lines.Select(line => line.EndsWith(".", StringComparison.Ordinal) ? line : words.Text(TextIds.Sentence, ("what", line))));

        /// <summary>Such as "13 s" and "Break 900", each only when it has one.</summary>
        public static string Head(StringTable words, GameConfig config, string id, int? cooldownMs = null)
        {
            if (!config.Tables.SkillTable.TryFindById(id, out var skill)) return "";
            var parts = new List<string>();
            if ((cooldownMs ?? skill.CooldownMs) is var wait && wait > 0) parts.Add(words.Text(TextIds.Cooldown, ("seconds", Tenths(wait))));
            if (skill.BreakValue > 0) parts.Add(words.Text(TextIds.BreakOf, ("value", Written.Number(skill.BreakValue))));
            return string.Join("   ", parts);
        }

        /// <summary>As the ids of the words write a value of the config: TrueArts is true_arts.</summary>
        public static string Key(Enum value) =>
            string.Concat(value.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));

        /// <summary>13,000 ms are "13", 9,750 are "9.8".</summary>
        public static string Tenths(int milliseconds) => (milliseconds / 1000m).ToString("0.#", CultureInfo.InvariantCulture);

        private static string Effect(StringTable words, AppliedEffect applied, Game.Config.Effect effect, int strengthBp, bool isAlways)
        {
            var who = words.Text(TextIds.Who + Key(applied.Target));
            if (effect.OnlyElement is { } element) who = words.Text(TextIds.OnlyOf, ("who", who), ("only", words.Text(TextIds.ElementName + Key(element))));
            if (effect.OnlyRace is { } race) who = words.Text(TextIds.OnlyOf, ("who", who), ("only", words.Text(TextIds.Race + Key(race))));
            var line = words.Text((effect.EquipmentType == null ? TextIds.Effect : TextIds.EffectOfType) + Key(effect.Kind),
                ("type", effect.EquipmentType is { } type ? words.Text(TextIds.Slot + Key(type)) : ""),
                ("who", who),
                ("amount", Percent((int)((long)(effect.AmountBp ?? 0) * strengthBp / 10_000))),
                ("gauge", (effect.Gauge ?? 0) * (long)strengthBp / 10_000),
                ("speed", Tenths(effect.GaugeMilliPerSecond ?? 0)),
                ("status", effect.Status is { } status ? words.Text(TextIds.Status + Key(status)) : ""),
                ("element", effect.Element is { } of ? words.Text(TextIds.ElementName + Key(of)) : ""),
                ("race", effect.Race is { } against ? words.Text(TextIds.Race + Key(against)) : ""));
            // R37: each one more is worse. And a gift that nothing sets off comes once, when the fight begins.
            if (effect.Status == StatusKind.Bleed && effect.Kind == EffectKind.Status) line = words.Text(TextIds.AddsUp, ("what", line));
            if (isAlways && effect.Kind == EffectKind.GaugeGift) line = words.Text(TextIds.AtTheStart, ("what", line));
            if (effect.DurationMs is { } time) line = words.Text(TextIds.For, ("what", line), ("seconds", Tenths(time)));
            if (applied.ChanceBp < 10_000) line = words.Text(TextIds.Chance, ("what", line), ("chance", Percent(applied.ChanceBp)));
            return applied.Stage is not { } stage ? line : stage == 1 ? words.Text(TextIds.Ignited, ("what", line)) : words.Text(TextIds.IgnitedMore, ("stage", stage), ("what", line));
        }

        /// <summary>320,000 is "3,200", 1,250 is "12.5".</summary>
        private static string Percent(int bp) => (bp / 100m).ToString("#,0.#", CultureInfo.InvariantCulture);
    }
}
