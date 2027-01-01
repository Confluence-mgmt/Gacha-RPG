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
using EffectTarget = Game.Sim.EffectTarget;

namespace Game.BattleOverlay
{
    /// <summary>What an item is, for its button: name, kind and whom it reaches.</summary>
    public readonly struct ItemFacts
    {
        public ItemFacts(string name, string kind, string icon, string reach, string picture)
        {
            Name = name;
            Picture = picture;
            Kind = kind;
            Icon = icon;
            Reach = reach;
        }

        public string Name { get; }

        /// <summary>physical, magic, heal, defense or support: a color of the look has the same name.</summary>
        public string Kind { get; }
        public string Icon { get; }

        /// <summary>The thing itself, and with "_cut" behind it as it stands on its button.</summary>
        public string Picture { get; }

        /// <summary>foe, self or all: the sign in the corner.</summary>
        public string Reach { get; }
    }

    /// <summary>Everything the fight says in words, from the config and /strings. What stands on the screen is asked for once, not in each picture.</summary>
    public sealed class FightWords
    {
        private readonly GameConfig _config;
        private readonly Lazy<BattleConfig> _rules;

        public FightWords(StringTable table, GameConfig config)
        {
            Table = table;
            _config = config;
            _rules = new Lazy<BattleConfig>(() => RulesFromConfig.Make(config));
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

        /// <summary>The one that a whole guild fights for a week.</summary>
        public bool IsRaidBoss(string figure) => _config.Tables.EnemyTable.All.FirstOrDefault(e => e.Id == figure)?.Kind == Game.Config.EnemyKind.WeeklyRaid;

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
            var icon = IconOf(item.Type);
            return new ItemFacts(Table.Name("item." + item.Id), kind, icon, Reach(action), PictureOf(item.Id));
        }

        /// <summary>What a hero can wear at this place, from 0. Null: nobody knows this hero, or he has no such place.</summary>
        public (string Name, string Icon)? PlaceOf(string unit, int place)
        {
            if (!_config.Tables.UnitTable.TryFindById(unit, out var row) || place >= row.Slots.Count) return null;
            return (Table.Text(TextIds.PlaceOf + row.Slots[place].Type.ToString().ToLowerInvariant()), IconOf(row.Slots[place].Type));
        }

        private static string IconOf(SlotType type) => type switch { SlotType.Physical => "blade", SlotType.Magic => "staff", SlotType.Heal => "potion", SlotType.Defense => "shield", _ => "horn" };

        /// <summary>A worn or a polished one is the same thing: eq_worn_storm_glass has item_storm_glass.</summary>
        public static string PictureOf(string item) => "item_" + item.Replace("eq_", "").Replace("worn_", "").Replace("polished_", "");

        /// <summary>What it does, one line for each thing.</summary>
        /// <param name="rules">Those of the fight: in the Arena a heal is worth less. Null: those of the config.</param>
        public IEnumerable<string> Lines(ActionConfig action, BattleConfig? rules = null)
        {
            foreach (var line in Of(rules).Lines(action)) yield return line;
            if (action.CooldownTicks > 0 && action.CooldownTicks != SimInfo.Forever) yield return Table.Text(TextIds.ItemWait, ("seconds", EffectWords.Seconds(action.CooldownTicks)));
        }

        /// <summary>The same for what comes by itself.</summary>
        public IEnumerable<string> Lines(MomentConfig moment, BattleConfig? rules = null) => Of(rules).Lines(moment);

        /// <summary>What works on a unit now, as it is now, with the time that is left. A line for what has a sign (<see cref="Signs"/>), in the order of the signs.</summary>
        /// <param name="all">Everybody in the fight. Without them nobody knows whom it covers.</param>
        public IEnumerable<string> Running(UnitState unit, int tick, IReadOnlyList<UnitState>? all = null, BattleConfig? rules = null)
        {
            rules ??= _rules.Value;
            var words = Of(rules);
            var lines = new List<(SignKind Kind, string Line)>();
            void Add(SignKind kind, string what, int until) =>
                lines.Add((kind, until == SimInfo.Forever ? what : Table.Text(TextIds.TimeLeft, ("what", what), ("seconds", Math.Max(1, (until - tick) / SimInfo.TicksPerSecond)))));
            for (var i = 0; i < unit.Status.Running.Count; i++)
                if (Signs.IsNews(unit, i, all, rules)) Add(Signs.KindOf(unit.Status.Running[i].Effect), words.Now(unit.Status.Running[i]), unit.Status.Running[i].Until);
            for (var i = 0; i < unit.Gauge.Generators.Count; i++)
                if (Signs.IsNews(unit, unit.Gauge.Generators[i], rules)) Add(SignKind.Gauge, words.Now(unit.Gauge.Generators[i].Effect), unit.Gauge.Generators[i].Until);
            if (unit.Stance.Stage > 0) Add(SignKind.State, Table.Text(TextIds.StanceNow, ("stage", unit.Stance.Stage)), unit.Stance.Until);
            if (all != null && Signs.CoversUntil(unit, all) is var covers && covers > 0) Add(SignKind.TakesHits, this[TextIds.TakesHits], covers);
            return lines.OrderBy(l => l.Kind).Select(l => l.Line);
        }

        private EffectWords Of(BattleConfig? rules) => new EffectWords(Table, rules ?? _rules.Value);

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
