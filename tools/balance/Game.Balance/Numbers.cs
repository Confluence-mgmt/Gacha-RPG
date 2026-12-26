using System.Globalization;
using System.Text.RegularExpressions;
using Game.Config;

namespace Game.Balance;

/// <summary>
/// The numbers of enemies that nobody types: health from the time a fight should last, attack from the level, and the power of
/// each skill from the share of health it should take. Section 6.10 of the spec, by way of combat.difficulty.
/// </summary>
public sealed class Numbers
{
    private readonly GameConfig _config;
    private readonly DifficultyRules _difficulty;
    private readonly Party _party;

    public Numbers(GameConfig config, Party party)
    {
        _config = config;
        _party = party;
        _difficulty = config.Combat.Difficulty ?? throw new InvalidOperationException("combat.json has no difficulty");
    }

    public ReferencePoint? PointOf(Enemy enemy) => _difficulty.Points.FirstOrDefault(p => p.Level == enemy.Level);

    public EnemyTarget? TargetOf(Enemy enemy) => _difficulty.Targets.FirstOrDefault(t => t.Kind == enemy.Kind);

    /// <summary>Health = seconds to kill x what the reference party deals in a second, shared by all of the wave.</summary>
    public static long Health(EnemyTarget target, ReferencePoint point) => (long)Math.Round((decimal)target.Seconds * point.PartyDamagePerSecond / target.PerWave, MidpointRounding.AwayFromZero);

    /// <summary>The formula of section 6.5 turned around: which power takes this share from the average unit of the party. No critical, no element, no bonus.</summary>
    /// <param name="contentBp">Of the stage: it weakens both sides, and the share must stay.</param>
    public long Power(int shareBp, ReferencePoint point, int contentBp = 10_000)
    {
        var stats = _party.UnitsAt(point.Level).Select(m => _party.StatsOf(_config, m, point.Level)).ToList();
        var health = stats.Average(s => (decimal)s.Hp);
        var defense = stats.Average(s => (decimal)s.Def);
        var rules = _config.Combat.Damage;
        var attack = (decimal)rules.AttackScale * point.UnitAtk / (rules.AttackHalf + point.UnitAtk);
        var comesThrough = rules.DefenseHalf / (rules.DefenseHalf + defense);
        return (long)Math.Round(health * shareBp * 10_000 / (attack * comesThrough * contentBp), MidpointRounding.AwayFromZero);
    }

    /// <summary>All skills of an enemy, with the big attack if it is a boss.</summary>
    public IEnumerable<(Skill Skill, bool IsBig)> SkillsOf(Enemy enemy)
    {
        var target = TargetOf(enemy);
        foreach (var id in enemy.Skills)
        {
            var skill = _config.Tables.SkillTable.FindById(id);
            yield return (skill, IsElite(enemy) && skill.CooldownMs > 0 && skill.HealthShareBp > target?.HitMaxBp);
        }

        foreach (var boss in _config.Tables.BossTable.All.Where(b => b.Enemy == enemy.Id))
            yield return (_config.Tables.SkillTable.FindById(boss.BigAttack), true);
    }

    // An elite has no boss gauge: its big attack is one of its skills.
    private static bool IsElite(Enemy enemy) => enemy.Kind == EnemyKind.Elite;

    /// <summary>What an author wrote and section 6.10 does not allow.</summary>
    public IEnumerable<string> Problems()
    {
        foreach (var enemy in _config.Tables.EnemyTable.All)
        {
            if (TargetOf(enemy) is not { } target || PointOf(enemy) == null)
            {
                yield return $"enemies.json, {enemy.Id}: give it a \"kind\" and a \"level\" that combat.difficulty knows. Without them nobody can say how much health it needs.";
                continue;
            }

            foreach (var (skill, big) in SkillsOf(enemy).Where(s => s.Skill.Hits.Count > 0))
            {
                if (skill.HealthShareBp is not { } share)
                    yield return $"skills.json, {skill.Id}: give it a \"healthShareBp\", the share of health that one hit of {enemy.Id} takes. The tool works out the power.";
                else if (big && share != target.BigBp)
                    yield return $"skills.json, {skill.Id}: the big attack of {enemy.Id} must take {Text.Percent(target.BigBp ?? 0)} of health, and it says {Text.Percent(share)}. Change healthShareBp.";
                else if (!big && (share < target.HitMinBp || share > target.HitMaxBp))
                    yield return $"skills.json, {skill.Id}: a normal hit of {enemy.Id} must take {Text.Percent(target.HitMinBp)} to {Text.Percent(target.HitMaxBp)} of health, and it says {Text.Percent(share)}. Change healthShareBp.";
            }
        }
    }

    /// <summary>Every number in the files that is not the one of the tool, as "where, key, is, should be".</summary>
    public IEnumerable<(string File, string Id, string Key, long Is, long ShouldBe)> Wrong()
    {
        var powers = new Dictionary<string, (long Power, string Enemy)>();
        foreach (var enemy in _config.Tables.EnemyTable.All)
        {
            if (TargetOf(enemy) is not { } target || PointOf(enemy) is not { } point) continue;
            if (enemy.Stats.Hp != Health(target, point)) yield return ("enemies", enemy.Id, "hp", enemy.Stats.Hp, Health(target, point));
            if (enemy.Stats.Atk != point.UnitAtk) yield return ("enemies", enemy.Id, "atk", enemy.Stats.Atk, point.UnitAtk);
            var content = ContentOf(enemy);
            foreach (var (skill, _) in SkillsOf(enemy))
            {
                if (skill.HealthShareBp is not { } share) continue;
                var power = Power(share, point, content);
                if (powers.TryGetValue(skill.Id, out var other) && other.Power != power)
                    throw new InvalidOperationException($"skills.json, {skill.Id}: {enemy.Id} and {other.Enemy} are of different levels and share this skill. Each needs a row of its own.");
                powers[skill.Id] = (power, enemy.Id);
                if (skill.PowerBp != power) yield return ("skills", skill.Id, "powerBp", skill.PowerBp ?? 0, power);
            }
        }
    }

    /// <summary>The contentBp of the stages in which it fights. One row has one power, so they must all have the same.</summary>
    private int ContentOf(Enemy enemy)
    {
        var stages = _config.Tables.StageTable.All.Where(stage => stage.Waves.SelectMany(wave => wave.Enemies)
            .Any(spawn => spawn.Enemy == enemy.Id || (spawn.Boss != null && _config.Tables.BossTable.FindById(spawn.Boss).Enemy == enemy.Id))).ToList();
        var contents = stages.Select(stage => stage.ContentBp ?? _config.Combat.Damage.ContentBp).Distinct().ToList();
        if (contents.Count > 1) throw new InvalidOperationException($"enemies.json, {enemy.Id}: it fights in stages with different contentBp ({string.Join(", ", stages.Select(stage => stage.Id))}). Each needs a row of its own.");
        return contents.Count == 0 ? _config.Combat.Damage.ContentBp : contents[0];
    }

    /// <summary>The same files with the numbers of the tool in them. The layout and everything else stay as they are.</summary>
    public static ConfigFiles Written(ConfigFiles files, Party party)
    {
        foreach (var (file, id, key, _, value) in new Numbers(ConfigLoader.Load(files), party).Wrong().DistinctBy(w => (w.File, w.Id, w.Key)).ToList())
        {
            // From the id of the row to the first such key after it, but never into the next row.
            var place = new Regex($"(\"id\": \"{Regex.Escape(id)}\"(?:(?!\"id\":)[\\s\\S])*?\"{key}\": )-?\\d+");
            var text = files.Text(file)!;
            if (place.Matches(text).Count != 1) throw new InvalidOperationException($"{file}.json, {id}: write \"{key}\" as a number after its \"id\", then the tool can fill it in.");
            files = files.With(file, place.Replace(text, m => m.Groups[1].Value + value.ToString(CultureInfo.InvariantCulture)));
        }

        return files;
    }
}
