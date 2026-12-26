using System.Globalization;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Config.Validator;

/// <summary>raids.json.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>The levels of the bosses, and no other raid.</summary>
    private IEnumerable<Raid> RaidLevels => (config.WeeklyRaid?.Bosses ?? []).SelectMany(boss => boss.Levels).Distinct(StringComparer.Ordinal)
        .Select(id => tables.RaidTable.TryFindById(id, out var raid) ? raid : null).OfType<Raid>();

    private IEnumerable<Cost> RaidGives => RaidLevels.SelectMany(raid => (raid.Always ?? []).Concat(raid.Full ?? []));

    [Check]
    private void Raids()
    {
        foreach (var raid in tables.RaidTable.All) Need("raids", raid.Id, tables.StageTable.TryFindById(raid.Stage, out _), $"stage \"{raid.Stage}\"");
        foreach (var two in tables.RaidTable.All.GroupBy(raid => raid.Stage, StringComparer.Ordinal).Where(two => two.Count() > 1)) Bad("raids", two.Last().Id, $"its stage \"{two.Key}\" is the one of \"{two.First().Id}\"");
        var levels = RaidLevels.Select(raid => raid.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var raid in tables.RaidTable.All.Where(raid => !levels.Contains(raid.Id)))
        {
            if (raid is not { Always: null, Full: null, Crystals: null, Frame: null }) Bad("raids", raid.Id, "is no level of a boss, so it gives only what its stage drops");
            if (config.WeeklyRaid != null && tables.StageTable.TryFindById(raid.Stage, out var stage) && stage.Waves.SelectMany(wave => wave.Enemies).Any(spawn => Who(spawn)?.Kind == EnemyKind.WeeklyRaid))
                Bad("raids", raid.Id, "has a boss of the kind weekly_raid and is no level of a boss of the Weekly Raid");
        }
        if (config.WeeklyRaid is not { } weekly)
        {
            if (config.Story?.Unlocks.Any(line => line.Feature == UnlockFeature.WeeklyRaid) == true) Bad("raids", "rules", "are missing, and stages.json has an unlock for the Weekly Raid");
            return;
        }

        var numbers = weekly.Rules;
        if (config.Story is { } story && !story.Unlocks.Any(line => line is { Feature: UnlockFeature.WeeklyRaid, Rank: not null, Unit: UnlockUnit.AwakenedUnit }))
            Bad("raids", "rules", "no line of \"unlocks\" in stages.json asks for a rank and an awakened unit for the Weekly Raid");
        var effects = weekly.BossRules.ToDictionary(rule => rule, EffectsOf);
        foreach (var same in effects.Values.SelectMany(rule => rule.Boss).GroupBy(effect => effect.Id).Concat(effects.Values.SelectMany(rule => rule.Team).GroupBy(effect => effect.Id)).Where(same => same.Count() > 1))
            Bad("raids", "bossRules", $"\"{tables.EffectTable.All[same.Key - 1].Id}\" stands in {same.Count()} rules, and in one fight the sim could not tell them apart");
        var full = RaidLevels.SelectMany(raid => raid.Full ?? []).Select(good => good.Id).ToHashSet(StringComparer.Ordinal);
        Once("raids", "bosses", weekly.Bosses.SelectMany(boss => boss.Levels));
        foreach (var boss in weekly.Bosses)
        {
            if (boss.Levels.Count != numbers.LevelsPerBoss) Bad("raids", boss.Id, $"has {boss.Levels.Count} levels, not {numbers.LevelsPerBoss}");
            RulesOf(boss.Id, boss.Rules);
            foreach (var id in boss.Levels)
            {
                if (tables.RaidTable.TryFindById(id, out var level)) CheckLevel(level, id == boss.Levels[^1]);
                else Need("raids", boss.Id, false, $"raid \"{id}\"");
            }
            var crystals = boss.Levels.Select(id => tables.RaidTable.TryFindById(id, out var level) ? level.Crystals ?? 0 : 0).ToArray();
            if (!crystals.Order().SequenceEqual(crystals)) Bad("raids", boss.Id, "a harder level gives fewer crystals");
        }

        DateOnly? last = null;
        foreach (var plan in weekly.Weeks)
        {
            if (!DateOnly.TryParseExact(plan.From, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)) Bad("raids", "weeks", $"\"{plan.From}\" is no day such as 2027-01-04");
            else
            {
                if (config.Daily is { } daily && from.DayOfWeek.ToString() != daily.Rules.WeekStartsOn.ToString()) Bad("raids", "weeks", $"{plan.From} is a {from.DayOfWeek}, a week begins on {daily.Rules.WeekStartsOn}");
                if (from <= last) Bad("raids", "weeks", $"{plan.From} is not after the line before it");
                last = from;
            }
            foreach (var turn in plan.Turns)
            {
                Need("raids", "weeks", weekly.Bosses.Any(boss => boss.Id == turn.Boss), $"boss \"{turn.Boss}\"");
                if (turn.Rules != null) RulesOf("weeks", turn.Rules);
            }
        }

        foreach (var boss in weekly.Bosses)
        {
            var from = weekly.Weeks.Where((plan, at) => Shown(plan, at).Any(turn => turn.Boss == boss.Id)).FirstOrDefault()?.From;
            if (boss.Closed == null && from == null) Bad("raids", boss.Id, "stands in no week, so nobody ever fights it. Say in \"closed\" why, or give it a week");
            if (boss.Closed != null && from != null) Bad("raids", boss.Id, $"is closed and stands in the week from {from}");
        }

        // The turns that come before the next line begins.
        IEnumerable<WeeklyRaidTurn> Shown(WeeklyRaidPlan plan, int at) =>
            at + 1 < weekly.Weeks.Count && DayOf(plan) is { } from && DayOf(weekly.Weeks[at + 1]) is { } next ? plan.Turns.Take((next.DayNumber - from.DayNumber) / 7) : plan.Turns;

        static DateOnly? DayOf(WeeklyRaidPlan plan) =>
            DateOnly.TryParseExact(plan.From, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

        RaidRule EffectsOf(WeeklyRaidRule rule)
        {
            var good = rule.Boss.Concat(rule.Team).ToArray();
            if (good.Length == 0) Bad("raids", rule.Id, "does nothing");
            foreach (var id in good) Need("raids", rule.Id, tables.EffectTable.TryFindById(id, out _), $"effect \"{id}\"");
            var nothing = new RaidRule(rule.Id, [], []);
            if (good.Length == 0 || good.Any(id => !tables.EffectTable.TryFindById(id, out _))) return nothing;
            RaidRule made;
            try
            {
                made = RaidSetup.RuleOf(config, rule.Id);
            }
            catch (ConfigToSimException e)
            {
                Bad("raids", rule.Id, e.Message);
                return nothing;
            }
            foreach (var effect in made.Boss.Concat(made.Team))
            {
                var name = tables.EffectTable.All[effect.Id - 1].Id;
                if (effect is not { Kind: Sim.EffectKind.StatBuff, DurationTicks: SimInfo.Forever, RateBp: > 0 }) Bad("raids", rule.Id, $"\"{name}\" is no change of a stat from the start to the end");
                else if (!effect.CanStack) Bad("raids", rule.Id, $"\"{name}\" does not stack, so a passive could take its place");
                else if (effect.RateBp > (IsCut(effect.StatKind) ? numbers.MostCutBp : numbers.MostRiseBp)) Bad("raids", rule.Id, $"\"{name}\" changes {effect.StatKind} by {effect.RateBp}, more than the rules allow");
            }
            return made;
        }

        // As the sim adds them up for one hit, and for the attack of a team. More than that and a week could not be won.
        void RulesOf(string who, IReadOnlyList<string> names)
        {
            if (names.Count != numbers.RulesPerBoss) Bad("raids", who, $"has {names.Count} rules, not {numbers.RulesPerBoss}");
            Once("raids", who, names);
            foreach (var name in names) Need("raids", who, weekly.BossRules.Any(rule => rule.Id == name), $"rule \"{name}\"");
            var chosen = effects.Where(rule => names.Contains(rule.Key.Id)).Select(rule => rule.Value).ToArray();
            foreach (var side in new[] { chosen.SelectMany(rule => rule.Boss).ToArray(), chosen.SelectMany(rule => rule.Team).ToArray() })
            {
                var taken = Sum(StatKind.DamageTakenDown) + Enum.GetValues<Sim.DamageType>().Max(type => Sum(StatKinds.ResistUp(type))) + Enum.GetValues<Sim.Element>().Max(element => Sum(StatKinds.ResistUp(element)));
                if (Math.Max(taken, Sum(StatKind.AttackDown)) > numbers.MostCutBp) Bad("raids", who, $"its rules together take {Math.Max(taken, Sum(StatKind.AttackDown))} away, more than mostCutBp {numbers.MostCutBp}");

                long Sum(StatKind stat) => side.Where(effect => effect.StatKind == stat).Sum(effect => effect.RateBp);
            }
        }

        void CheckLevel(Raid level, bool isLast)
        {
            if (level.Always == null || level.Full == null || level.Crystals is not { } crystals)
            {
                Bad("raids", level.Id, "is a level of a boss, so it needs always, full and crystals");
                return;
            }
            foreach (var good in level.Always.Concat(level.Full)) Need("raids", level.Id, Exists(good.Kind, good.Id), $"{Name(good.Kind)} \"{good.Id}\"");
            Once("raids", level.Id, level.Always.Select(good => good.Id));
            Once("raids", level.Id, level.Full.Select(good => good.Id));
            foreach (var good in level.Always.Where(good => !IsPlain(good.Id))) Bad("raids", level.Id, $"gives \"{good.Id}\" with every win: only gold and materials, and nothing that a full win gives");
            foreach (var good in level.Full.Where(good => KindOf(good.Id) is CurrencyKind.Crystals or CurrencyKind.Gold)) Bad("raids", level.Id, $"\"{good.Id}\" cannot stand in full: crystals have a place of their own, gold comes with every win");
            if ((long)crystals * numbers.FullWinsPerWeek < numbers.CrystalsPerWeek) Bad("raids", level.Id, $"{numbers.FullWinsPerWeek} full wins give {crystals * numbers.FullWinsPerWeek} crystals, not the {numbers.CrystalsPerWeek} of a week");
            if (level.Frame != null != isLast) Bad("raids", level.Id, "the last level has a frame, and no other");
            if (!tables.StageTable.TryFindById(level.Stage, out var stage)) return;
            if (!stage.Waves.SelectMany(wave => wave.Enemies).Any(spawn => spawn.Boss != null && Who(spawn)?.Kind == EnemyKind.WeeklyRaid)) Bad("raids", level.Id, "its stage has no boss of the kind weekly_raid");
            // The room rolls them with every win, also after the full ones.
            foreach (var good in (stage.LuckTable is { } luck ? stage.Drops.Append(luck) : stage.Drops).Distinct().SelectMany(id => tables.DropTable.TryFindById(id, out var drop) ? drop.Entries : [])
                .Select(entry => entry.Reward).Where(reward => reward.Kind != RewardKind.Nothing && !IsPlain(reward.Id!)).Select(reward => reward.Id).Distinct())
                Bad("raids", level.Id, $"its stage drops \"{good}\" with every win: only gold and materials, and nothing that a full win gives");
        }

        CurrencyKind? KindOf(string id) => tables.CurrencyTable.TryFindById(id, out var currency) ? currency.Kind : null;

        bool IsPlain(string id) => KindOf(id) == CurrencyKind.Gold || (tables.MaterialTable.TryFindById(id, out _) && !full.Contains(id));

        // The more of them, the less of a hit is left.
        static bool IsCut(StatKind stat) =>
            stat is StatKind.AttackDown or StatKind.DamageTakenDown or StatKind.PhysicalResistUp or StatKind.MagicResistUp or (>= StatKind.NeutralResistUp and <= StatKind.DarkResistUp);
    }
}
