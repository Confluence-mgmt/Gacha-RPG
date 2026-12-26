using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using Game.Config;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Wallet;
using Game.Sim;
using Game.Sim.FromConfig;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;

namespace Game.Server.WeeklyRaid;

/// <summary>One level of a boss.</summary>
/// <param name="Raid">Its id in raids.json, which names the stage. The room is opened with it.</param>
/// <param name="Always">With every win: gold and materials.</param>
/// <param name="Full">On top of that with the first wins of a week: cores and stones.</param>
/// <param name="Crystals">The same, but never more than are left of those of the week. Enough at every level to get all of them (R55).</param>
/// <param name="Frame">The same, but once for ever. Only the last level has one.</param>
public sealed record RaidLevel(string Raid, IReadOnlyList<Amount> Always, IReadOnlyList<Amount> Full, long Crystals, string? Frame);

/// <param name="Levels">From the easiest on.</param>
/// <param name="Rules">Ids of the rules that count when the list of the weeks names none.</param>
public sealed record RaidBoss(string Id, IReadOnlyList<RaidLevel> Levels, IReadOnlyList<string> Rules);

/// <summary>One week.</summary>
/// <param name="Rules">Null: those of the boss.</param>
public sealed record RaidTurn(string Boss, IReadOnlyList<string>? Rules = null);

/// <summary>From this week on these bosses come one after the other, and then again from the first one.</summary>
/// <param name="From">The first day of a week.</param>
public sealed record RaidPlanFrom(DateOnly From, IReadOnlyList<RaidTurn> Turns);

/// <summary>What /config says about the Weekly Raid.</summary>
public sealed record RaidTerms
{
    /// <summary>The one of energy and missions: when a day and a week begin.</summary>
    public required GameCalendar Calendar { get; init; }

    /// <summary>The row of the unlocks (5.2). It is asked by the feature that has them all.</summary>
    public required UnlockRow Gate { get; init; }

    /// <summary>Those of all rooms: how many can fight, and what somebody gets who does nothing (13.4).</summary>
    public required RoomRules Rooms { get; init; }

    /// <summary>For a halved reward: the chance of each thing that cannot be halved to stay (ruling R50). The one of all drops.</summary>
    public required int HalvedKeepsBp { get; init; }

    public required int FullWinsPerWeek { get; init; }

    public required long CrystalsPerWeek { get; init; }

    public required int LevelsPerBoss { get; init; }

    public required int RulesPerBoss { get; init; }

    /// <summary>One change of a rule adds at most so much to a stat.</summary>
    public required int MostRiseBp { get; init; }

    /// <summary>
    /// All rules of a week together take at most so much off the damage of a hit, and off the attack of a team. Less than all of it,
    /// or nobody could win that week.
    /// </summary>
    public required int MostCutBp { get; init; }

    public required IReadOnlyList<RaidRule> Rules { get; init; }

    public required IReadOnlyList<RaidBoss> Bosses { get; init; }

    /// <summary>
    /// The oldest first. To change the order, add a line that begins in a coming week: changing one that has begun would change
    /// the boss in the middle of a week.
    /// </summary>
    public required IReadOnlyList<RaidPlanFrom> Weeks { get; init; }

    // Asked with every call.
    private static readonly ConditionalWeakTable<GameConfig, RaidPlan> Plans = [];

    /// <summary>
    /// All of it stands in raids.json. Four values have a home already and get no second one: README.md. A version from before that has no Weekly Raid.
    /// </summary>
    public static RaidPlan From(GameConfig config) => Plans.GetValue(config, Make);

    private static RaidPlan Make(GameConfig config)
    {
        var gate = ProgressTerms.From(config).Unlocks?.FirstOrDefault(row => row.Feature == Feature.WeeklyRaid);
        List<string> missing = [];
        if (config.WeeklyRaid is null) missing.Add("raids.json: the bosses, their rules, the weeks and all numbers");
        if (gate is null) missing.Add("stages.json: the row for the Weekly Raid in the table of the unlocks");
        if (config.Daily is null) missing.Add("missions.json: when a day and a week begin");
        if (config.Rooms is null) missing.Add("rooms.json: all of its numbers");
        if (config.Drops is null) missing.Add("drops.json: its rules");
        if (missing.Count > 0) return new(null, missing);

        var (raid, rules, daily) = (config.WeeklyRaid!, config.WeeklyRaid!.Rules, DailyRules.From(config));
        return new(new()
        {
            Calendar = new(daily.DayStartsAtUtcHour, daily.WeekStartsOn),
            Gate = gate!,
            Rooms = RoomTerms.From(config).Rules,
            HalvedKeepsBp = config.Drops!.HalvedKeepsBp,
            FullWinsPerWeek = rules.FullWinsPerWeek,
            CrystalsPerWeek = rules.CrystalsPerWeek,
            LevelsPerBoss = rules.LevelsPerBoss,
            RulesPerBoss = rules.RulesPerBoss,
            MostRiseBp = rules.MostRiseBp,
            MostCutBp = rules.MostCutBp,
            Rules = [.. raid.BossRules.Select(rule => RaidSetup.RuleOf(config, rule.Id))],
            Bosses = [.. raid.Bosses.Select(boss => new RaidBoss(boss.Id, [.. boss.Levels.Select(LevelOf)], boss.Rules))],
            Weeks = [.. raid.Weeks.Select(plan => new RaidPlanFrom(DateOnly.ParseExact(plan.From, "yyyy-MM-dd", CultureInfo.InvariantCulture), [.. plan.Turns.Select(turn => new RaidTurn(turn.Boss, turn.Rules))]))],
        }, []);

        RaidLevel LevelOf(string id)
        {
            var row = config.Tables.RaidTable.TryFindById(id, out var found) ? found : throw new InvalidOperationException($"raids.json has a level \"{id}\" and no such raid");
            return new(id, Gives(row.Always), Gives(row.Full), row.Crystals ?? 0, row.Frame);
        }

        static Amount[] Gives(IReadOnlyList<Cost>? gives) => [.. (gives ?? []).Select(good => new Amount(good.Id, good.Count))];
    }

    // Far above anything that makes sense. They keep every sum from overflowing.
    private const long MostOfOneItem = int.MaxValue;
    private const int MostWins = 1_000;

    /// <exception cref="ArgumentException">The server must not start with these. Says what is wrong.</exception>
    internal void Check(GameConfig config, DropTerms drops)
    {
        Need(Calendar != null, "no calendar");
        Need(Gate is { Feature: Feature.WeeklyRaid, Rank: >= 1, Unit: UnitNeed.AwakenedUnit }, "its row in the unlocks does not ask for a rank and an awakened unit");
        Need(Rooms is { IdleWinsInFull: >= 0, IdleShareBp: >= 1 and <= RoomRules.FullBp }, "the share of somebody who does nothing is not between none and all");
        Need(Rooms.Units >= 1 && Rooms.Units == config.Combat.Battle.UnitsPerParty, "a room does not take as many units as a battle");
        Need(HalvedKeepsBp is >= 0 and <= DropTable.Whole, "the chance of a halved reward is not between none and all");
        Need(FullWinsPerWeek is >= 1 and <= MostWins, "no win of a week is full, or nearly all are");
        Need(CrystalsPerWeek is >= 0 and <= MostOfOneItem, "a week has less than no crystals, or too many to count");
        Need(LevelsPerBoss >= 1 && RulesPerBoss >= 0, "a boss without levels");

        Need(MostRiseBp is >= 1 and <= SimInfo.FullBp && MostCutBp is >= 1 and < SimInfo.FullBp, "the most that a rule may change is not between nothing and all");

        Need(Rules != null && AreNames(Rules.Select(rule => rule?.Id)), "a rule without a name, or two with the same");
        foreach (var rule in Rules)
        {
            Need(rule is { Boss: not null, Team: not null } && rule.Boss.Count + rule.Team.Count > 0, $"rule {rule.Id} does nothing");
            foreach (var effect in rule.Boss.Concat(rule.Team))
            {
                // What the sim does with these is proved. Anything else would pass in silence and do something else than it says.
                Need(effect is { Kind: EffectKind.StatBuff, Target: EffectTarget.Self, DurationTicks: SimInfo.Forever, ChanceBp: SimInfo.FullBp, RateBp: > 0, Id: > 0 },
                    $"rule {rule.Id} has an effect that is no change of a stat from the start to the end, or has no number");
                Need(effect.CanStack, $"rule {rule.Id} has an effect that does not stack, so another one could take its place");
                // In group 0 stand the passives of the units, and there it would take the place of one of them.
                Need(effect.StackGroup == effect.Id, $"rule {rule.Id} has an effect without a group of its own, so it could take the place of a passive");
                Need(effect.RateBp <= (IsCut(effect.StatKind) ? MostCutBp : MostRiseBp), $"rule {rule.Id} changes {effect.StatKind} by too much");
            }
        }

        Need(Bosses is { Count: > 0 } && AreNames(Bosses.Select(boss => boss?.Id)), "no boss, one without a name, or two with the same");
        Need(AreNames(Bosses.SelectMany(boss => boss.Levels ?? []).Select(level => level?.Raid)), "a level without a raid, or two with the same one");
        var special = Bosses.SelectMany(boss => boss.Levels).SelectMany(level => level.Full ?? []).Select(line => line.Item).ToHashSet(StringComparer.Ordinal);
        foreach (var boss in Bosses)
        {
            Need(boss.Levels.Count == LevelsPerBoss, $"{boss.Id} has {boss.Levels.Count} levels, not {LevelsPerBoss}");
            CheckRules(boss.Id, boss.Rules);
            foreach (var level in boss.Levels) CheckLevel(level, level == boss.Levels[^1]);
            Need(boss.Levels.Zip(boss.Levels.Skip(1)).All(two => two.First.Crystals <= two.Second.Crystals), $"{boss.Id}: a harder level gives fewer crystals");
        }

        Need(Weeks is { Count: > 0 } && Weeks.All(plan => plan is { Turns.Count: > 0 } && plan.Turns.All(turn => turn != null)), "the list of the weeks is empty, or a part of it");
        Need(Weeks.All(plan => Calendar.WeekOf(Calendar.StartOf(plan.From)) == plan.From), "a part of the list of the weeks does not begin with a week");
        Need(Weeks.Zip(Weeks.Skip(1)).All(two => two.First.From < two.Second.From), "the list of the weeks is not in order");
        foreach (var turn in Weeks.SelectMany(plan => plan.Turns))
        {
            Need(Bosses.Any(boss => boss.Id == turn.Boss), $"the list of the weeks names {turn.Boss}, and there is no such boss");
            if (turn.Rules != null) CheckRules($"a week of {turn.Boss}", turn.Rules);
        }

        void CheckRules(string who, IReadOnlyList<string> names)
        {
            Need(names != null && AreNames(names) && names.Count == RulesPerBoss, $"{who} does not have {RulesPerBoss} different rules");
            foreach (var name in names) Need(Rules.Any(rule => rule.Id == name), $"{who} has a rule {name}, and there is none");
            var effects = names.Select(name => Rules.Single(rule => rule.Id == name)).ToArray();
            foreach (var side in new EffectConfig[][] { [.. effects.SelectMany(rule => rule.Boss)], [.. effects.SelectMany(rule => rule.Team)] })
            {
                Need(side.DistinctBy(effect => effect.Id).Count() == side.Length, $"{who}: two effects of the rules have one number, and the sim could not tell them apart");
                // What the sim adds up for one hit: DamageModule.TakenBp and AttackMilli.
                var taken = Sum(StatKind.DamageTakenDown) + Enum.GetValues<Sim.DamageType>().Max(type => Sum(StatKinds.ResistUp(type))) + Enum.GetValues<Sim.Element>().Max(element => Sum(StatKinds.ResistUp(element)));
                Need(taken <= MostCutBp && Sum(StatKind.AttackDown) <= MostCutBp, $"{who}: the rules together take too much away");

                long Sum(StatKind stat) => side.Where(effect => effect.StatKind == stat).Sum(effect => effect.RateBp);
            }
        }

        void CheckLevel(RaidLevel level, bool isLast)
        {
            var stage = config.Tables.RaidTable.TryFindById(level.Raid, out var raid) && config.Tables.StageTable.TryFindById(raid.Stage, out var found) ? found : null;
            Need(stage != null, $"{level.Raid} is no raid with a stage");
            Need(stage.Waves.Any(wave => wave.Enemies.Any(spawn => spawn.Boss != null)), $"{level.Raid}: its stage has no boss");
            Need(RoomDoor.IsWeekly(config, stage), $"{level.Raid}: its stage has no enemy of the kind weekly_raid, so while this feature is closed it would be open to everybody");
            Need(Good(level.Always) && Good(level.Full), $"{level.Raid}: a broken reward, or one that the config does not know");
            Need(level.Always.All(line => IsPlain(line.Item)), $"{level.Raid}: more than gold and materials with every win, or something that only full wins give");
            Need(level.Full.All(line => line.Item != WalletItems.Crystals), $"{level.Raid}: crystals that nobody counts for the week");
            // Nothing else can be in both lists: what is in Full of any level may not be in Always of any.
            Need(level.Full.All(line => line.Item != WalletItems.Gold), $"{level.Raid}: gold is no full reward, it comes with every win");
            Need(level.Crystals is >= 0 and <= MostOfOneItem, $"{level.Raid}: less than no crystals, or too many to count");
            // Ruling R55: also for whoever has only the first level open.
            Need(level.Crystals * FullWinsPerWeek >= CrystalsPerWeek, $"{level.Raid}: nobody can get all crystals of a week with it");
            Need(isLast ? !string.IsNullOrWhiteSpace(level.Frame) : level.Frame == null, $"{level.Raid}: the last level has a frame, and no other");
            // The room rolls the drops of the stage with every win, also after the full ones.
            IEnumerable<string> tables = drops.Of(stage).LuckTable is { } luck ? stage.Drops.Append(luck) : stage.Drops;
            foreach (var reward in tables.SelectMany(id => config.Tables.DropTable.FindById(id).Entries).Select(entry => entry.Reward))
                Need(reward.Kind == RewardKind.Nothing || (reward.Kind is RewardKind.Material or RewardKind.Currency && IsPlain(reward.Id!)),
                    $"{level.Raid}: its stage drops {reward.Id} with every win, which is more than gold and materials");
        }

        // The more of them, the less of a hit is left.
        static bool IsCut(StatKind stat) =>
            stat is StatKind.AttackDown or StatKind.DamageTakenDown or StatKind.PhysicalResistUp or StatKind.MagicResistUp or (>= StatKind.NeutralResistUp and <= StatKind.DarkResistUp);

        bool IsPlain(string item) => item == WalletItems.Gold || (config.Tables.MaterialTable.TryFindById(item, out _) && !special.Contains(item));

        bool Good(IReadOnlyList<Amount>? list) =>
            list != null && AreNames(list.Select(line => line.Item)) && list.All(line => line.Count is >= 1 and <= MostOfOneItem && WalletItems.IsKnown(config, line.Item));

        static bool AreNames(IEnumerable<string?> names) => names.All(name => !string.IsNullOrWhiteSpace(name)) && names.Distinct(StringComparer.Ordinal).Count() == names.Count();

        static void Need([DoesNotReturnIf(false)] bool good, string problem)
        {
            if (!good) throw new ArgumentException($"The Weekly Raid: {problem}");
        }
    }
}

/// <summary>Asked for each config: the live one, and the one that a fight began with.</summary>
public sealed record RaidTermsOf(Func<GameConfig, RaidPlan> Config);

/// <summary>What the config gives: the terms, or why there are none.</summary>
public sealed record RaidPlan(RaidTerms? Terms, IReadOnlyList<string> Missing);
