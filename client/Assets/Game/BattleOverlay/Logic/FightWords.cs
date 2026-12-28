using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.Strings;
using StatusKind = Game.Sim.StatusKind;
using Element = Game.Sim.Element;
using DamageType = Game.Sim.DamageType;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;

namespace Game.BattleOverlay
{
    /// <summary>What an item is, for its button: name, kind and whom it reaches.</summary>
    public readonly struct ItemFacts
    {
        public ItemFacts(string name, string kind, string icon, string reach)
        {
            Name = name;
            Kind = kind;
            Icon = icon;
            Reach = reach;
        }

        public string Name { get; }

        /// <summary>physical, magic, heal, defense or support: a color of the look has the same name.</summary>
        public string Kind { get; }
        public string Icon { get; }

        /// <summary>foe, self or all: the sign in the corner.</summary>
        public string Reach { get; }
    }

    /// <summary>Everything the fight says in words, from the config and /strings. What stands on the screen is asked for once, not in each picture.</summary>
    public sealed class FightWords
    {
        private readonly GameConfig _config;

        public FightWords(StringTable table, GameConfig config)
        {
            Table = table;
            _config = config;
            Arts = new[] { table.Name("arts"), table.Name("true_arts"), table.Name("super_arts") };
        }

        public StringTable Table { get; }

        /// <summary>The words for one, two and three flicks.</summary>
        public IReadOnlyList<string> Arts { get; }

        public string this[string id] => Table.Text(id);

        /// <summary>The words that a layout asks for: {name:arts}, {text:battle.auto}.</summary>
        public string Say(string table, string id) => table == "name" ? Table.Name(id) : Table.Text(id);

        /// <summary>A unit or an enemy. An enemy of another level is the same enemy.</summary>
        public string NameOf(string figure)
        {
            if (!figure.StartsWith("en_", StringComparison.Ordinal)) return Table.Name("unit." + figure);
            var level = figure.LastIndexOf("_l", StringComparison.Ordinal);
            return Table.Name("enemy." + (level > 0 && figure.Skip(level + 2).All(char.IsDigit) ? figure.Substring(0, level) : figure));
        }

        /// <summary>For the small plate over a head: Gorvane the Gatebreaker is Gorvane there. His strip above says all of it.</summary>
        public string ShortNameOf(string figure)
        {
            var name = NameOf(figure);
            var title = name.IndexOf(" the ", StringComparison.Ordinal);
            return title < 0 ? name : name.Substring(0, title).TrimEnd(',');
        }

        /// <summary>As large as the field. A boss of a story is a boss as small as its people.</summary>
        public bool IsGiant(string figure) => _config.Tables.EnemyTable.All.FirstOrDefault(e => e.Id == figure) is { } enemy && enemy.Kind >= Game.Config.EnemyKind.GiantBossAdvanced;

        /// <summary>As the map says it. A stage that is not on the map, such as that of a raid, has no name of its own there: it is called by whom the party meets last.</summary>
        public string NameOfStage(string stage)
        {
            if (stage == ArenaSetup.StageId) return Table.Text(TextIds.Arena);
            if (_config.Tables.StageTable.All.First(s => s.Id == stage) is { Story: null, Daily: null } off)
            {
                var last = off.Waves[^1].Enemies[0];
                return NameOf(last.Enemy ?? _config.Tables.BossTable.All.First(b => b.Id == last.Boss).Enemy);
            }
            var hard = stage.StartsWith("h", StringComparison.Ordinal) && _config.Tables.StageTable.All.Any(s => s.Id == "s" + stage.Substring(1));
            return hard ? Table.Text("story.hard", ("stage", Table.Name("stage.s" + stage.Substring(1)))) : Table.Name("stage." + stage);
        }

        public ItemFacts Facts(ActionConfig action)
        {
            // The sim counts the skills of the config from 1.
            var skill = _config.Tables.SkillTable.All[action.Id - 1].Id;
            var item = _config.Tables.EquipmentTable.All.First(e => e.Skill == skill);
            var kind = item.Type.ToString().ToLowerInvariant();
            var icon = item.Type switch { SlotType.Physical => "blade", SlotType.Magic => "staff", SlotType.Heal => "potion", SlotType.Defense => "shield", _ => "horn" };
            return new ItemFacts(Table.Name("item." + item.Id), kind, icon, Reach(action));
        }

        /// <summary>What it does, one line for each thing.</summary>
        public IEnumerable<string> Lines(ActionConfig action)
        {
            if (action.Hits.Length > 0 && action.Hits.Sum(h => h.RateBp) > 0)
                yield return Table.Text(action.Area.Shape == AreaShape.Single ? TextIds.HitsOne : TextIds.HitsMany,
                    ("percent", Number(action.Hits.Sum(h => h.RateBp) / 100)), ("type", this[action.DamageType == DamageType.Physical ? TextIds.Physical : TextIds.Magic]));
            var breaks = action.Hits.Sum(h => h.BreakDamage);
            if (breaks > 0) yield return Table.Text(TextIds.ItemBreak, ("amount", Number(breaks)));
            foreach (var effect in action.Effects.Concat(action.Hits.SelectMany(h => h.Effects)).GroupBy(e => (e.Kind, e.StatKind, e.StatusKind, e.Target)).Select(g => g.First()))
                yield return Line(effect);
            if (action.CooldownTicks > 0 && action.CooldownTicks != SimInfo.Forever)
                yield return Table.Text(TextIds.ItemWait, ("seconds", action.CooldownTicks / SimInfo.TicksPerSecond));
        }

        /// <summary>What works on a unit now, as it is now, with the time that is left. A line for what has a sign (<see cref="Signs"/>), in the order of the signs.</summary>
        /// <param name="all">Everybody in the fight. Without them nobody knows whom it covers.</param>
        public IEnumerable<string> Running(UnitState unit, int tick, IReadOnlyList<UnitState>? all = null)
        {
            var lines = new List<(SignKind Kind, string Line)>();
            void Add(SignKind kind, string what, int until) =>
                lines.Add((kind, until == SimInfo.Forever ? what : Table.Text(TextIds.TimeLeft, ("what", what), ("seconds", Math.Max(1, (until - tick) / SimInfo.TicksPerSecond)))));
            for (var i = 0; i < unit.Status.Running.Count; i++)
            {
                var running = unit.Status.Running[i];
                if (!Signs.IsNews(running)) continue;
                var kind = Signs.KindOf(running.Effect);
                if (kind == SignKind.Cover && all != null && !Signs.IsCovered(running, all)) continue;
                Add(kind, Now(running), running.Until);
            }
            for (var i = 0; i < unit.Gauge.Generators.Count; i++)
                if (Signs.IsNews(unit.Gauge.Generators[i])) Add(SignKind.Gauge, What(unit.Gauge.Generators[i].Effect), unit.Gauge.Generators[i].Until);
            if (unit.Stance.Stage > 0) Add(SignKind.State, Table.Text(TextIds.StanceNow, ("stage", unit.Stance.Stage)), unit.Stance.Until);
            if (all != null && Signs.CoversUntil(unit, all) is var covers && covers > 0) Add(SignKind.TakesHits, this[TextIds.TakesHits], covers);
            return lines.OrderBy(l => l.Kind).Select(l => l.Line);
        }

        /// <summary>What is left of a barrier, which wound it is and how far a bonus has grown.</summary>
        private string Now(in RunningEffect running) => running.Effect.Kind switch
        {
            EffectKind.Barrier => Table.Text(TextIds.Amount, ("what", this[TextIds.Barrier]), ("amount", Number(running.Left))),
            EffectKind.Ailment when running.Effect.StatusKind == StatusKind.Bleed => Table.Text(TextIds.Amount, ("what", What(running.Effect)), ("amount", running.Level)),
            EffectKind.StatBuff => Raises(running.Effect, running.BonusBp),
            _ => What(running.Effect),
        };

        private string Raises(EffectConfig effect, long bp) => Table.Text(TextIds.Stat, ("stat", this[TextIds.StatOf + effect.StatKind]), ("percent", bp / 100));

        private string Line(EffectConfig effect)
        {
            var who = this[effect.Target switch
            {
                EffectTarget.HitTarget => TextIds.WhoHit,
                EffectTarget.Self => TextIds.WhoSelf,
                EffectTarget.AllAllies => TextIds.WhoAllies,
                EffectTarget.OtherAllies => TextIds.WhoOthers,
                EffectTarget.LowestHealthAlly => TextIds.WhoAlly,
                _ => TextIds.WhoEnemies,
            }];
            var what = What(effect);
            if (effect.ChanceBp < SimInfo.FullBp) what = Table.Text(TextIds.Chance, ("what", what), ("percent", effect.ChanceBp / 100));
            return effect.DurationTicks > 0 && effect.DurationTicks != SimInfo.Forever
                ? Table.Text(TextIds.ForTime, ("what", what), ("who", who), ("seconds", effect.DurationTicks / SimInfo.TicksPerSecond))
                : Table.Text(TextIds.For, ("what", what), ("who", who));
        }

        private string What(EffectConfig effect)
        {
            switch (effect.Kind)
            {
                case EffectKind.Ailment: return this[TextIds.StateOf + effect.StatusKind];
                case EffectKind.StatBuff: return Raises(effect, effect.RateBp);
                case EffectKind.Barrier: return Of(effect, TextIds.Barrier, TextIds.BarrierOf);
                case EffectKind.Heal: return Of(effect, TextIds.Heal, TextIds.HealOf);
                case EffectKind.Cover: return this[TextIds.Cover];
                case EffectKind.Taunt: return this[TextIds.Taunt];
                case EffectKind.Cleanse: return this[TextIds.Cleanse];
                case EffectKind.GaugeGift: return Table.Text(TextIds.Gauge, ("amount", Points(effect.Amount)));
                case EffectKind.GaugePerSecond: return Table.Text(TextIds.GaugeSecond, ("amount", Points(effect.Amount)));
                case EffectKind.Push: return this[TextIds.Push];
                case EffectKind.BreakDamage: return Table.Text(TextIds.Break, ("amount", Number(effect.Amount)));
                case EffectKind.Revive: return Table.Text(TextIds.Revive, ("percent", effect.RateBp / 100));
                case EffectKind.SpendHealth:
                case EffectKind.Drain: return this[TextIds.Spend];
                case EffectKind.ItemsReady: return this[TextIds.ItemsReady];
                case EffectKind.CooldownCut: return Table.Text(TextIds.Cooldown, ("seconds", effect.Amount / SimInfo.TicksPerSecond));
                case EffectKind.BreakBarCut: return Table.Text(TextIds.BreakBar, ("percent", effect.RateBp / 100));
                case EffectKind.Stance: return this[TextIds.Stance];
                case EffectKind.StanceUp: return this[TextIds.StanceUp];
                default: throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "nobody has written what it does");
            }
        }

        private string Of(EffectConfig effect, string plain, string share) => effect.Basis == AmountBasis.None || effect.RateBp == 0
            ? Table.Text(TextIds.Amount, ("what", this[plain]), ("amount", Number(effect.Amount)))
            : Table.Text(share, ("percent", effect.RateBp / 100), ("basis", this[effect.Basis == AmountBasis.SourceAttack ? TextIds.BasisAttack
                : effect.Basis == AmountBasis.TargetMaxHealth ? TextIds.BasisTargetHealth : TextIds.BasisOwnHealth]));

        /// <summary>Gauge points, of which 100 are one Arts.</summary>
        private static decimal Points(long milli) => milli / 1000m;

        private static string Number(long value) => value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

        private static string Reach(ActionConfig action)
        {
            foreach (var effect in action.Effects)
            {
                if (effect.Target == EffectTarget.AllAllies || effect.Target == EffectTarget.OtherAllies) return "all";
                if (effect.Target == EffectTarget.Self || effect.Target == EffectTarget.LowestHealthAlly) return "self";
            }
            return "foe";
        }
    }

    /// <summary>What the config says about a boss, for the strip over the cards.</summary>
    public sealed class BossFacts
    {
        public const int MostLines = 2;

        /// <summary>From here up a stun never lands.</summary>
        private const long Immune = SimInfo.FullBp;

        private static readonly StatusKind[] Stops = { StatusKind.Paralysis, StatusKind.Freeze, StatusKind.Faint };

        private BossFacts(IReadOnlyList<string> lines, bool stay, IReadOnlyList<float> marks) => (Lines, Stay, Marks) = (lines, stay, marks);

        /// <summary>At most two, the ones that spoil an attack first.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>A rule that keeps attacks from doing harm stays on the screen. The others are read once.</summary>
        public bool Stay { get; }

        /// <summary>The shares of health at which its own rules change what it does, from high to low.</summary>
        public IReadOnlyList<float> Marks { get; }

        public static BossFacts Of(UnitSetup boss, BattleConfig rules, FightWords words)
        {
            var lines = new List<string>();
            var spec = boss.Unit.Break;
            if (spec.DamageOnlyWhileBroken) lines.Add(words[TextIds.RuleWhileBroken]);
            if (spec.DamageOnlyFrom is { } type) lines.Add(words[type == DamageType.Physical ? TextIds.RuleOnlyPhysical : TextIds.RuleOnlyMagic]);
            var stay = lines.Count > 0;
            foreach (var pair in rules.Damage.ElementBeats)
                if (pair.Target == boss.Unit.Element) lines.Add(words.Table.Text(TextIds.RuleWeak, ("element", words.Table.Name("element." + pair.Attacker.ToString().ToLowerInvariant()))));
            foreach (var stop in Stops)
                if (boss.Unit.BaseStats.Where(s => s.Kind == StatKinds.Resist(stop)).Sum(s => s.Bp) >= Immune)
                    lines.Add(words.Table.Text(TextIds.RuleImmune, ("status", words[TextIds.StateOf + stop])));
            var marks = boss.Auto.Rules.Where(r => r.Condition == Game.Sim.AutoCondition.OwnHealthUnder && r.Value > 0 && r.Value < SimInfo.FullBp)
                .Select(r => (float)r.Value / SimInfo.FullBp).Distinct().OrderByDescending(m => m).ToArray();
            return new BossFacts(lines.Take(MostLines).ToArray(), stay, marks);
        }
    }
}
