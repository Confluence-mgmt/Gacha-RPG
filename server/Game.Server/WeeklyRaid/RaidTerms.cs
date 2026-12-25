using System.Diagnostics.CodeAnalysis;
using Game.Config;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Wallet;
using Game.Sim;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;

namespace Game.Server.WeeklyRaid;

/// <summary>One level of a boss.</summary>
/// <param name="Raid">Its id in raids.json, which names the stage. The room is opened with it.</param>
/// <param name="Always">With every win: gold and materials.</param>
/// <param name="Full">On top of that with the first wins of a week: cores and stones.</param>
/// <param name="Crystals">The same, but never more than are left of those of the week.</param>
/// <param name="Frame">The same, but once for ever. Only the last level has one.</param>
public sealed record RaidLevel(string Raid, IReadOnlyList<Amount> Always, IReadOnlyList<Amount> Full, long Crystals, string? Frame);

/// <param name="Levels">From the easiest on.</param>
/// <param name="Rules">Ids of the rules that count when the list of the weeks names none.</param>
public sealed record RaidBoss(string Id, IReadOnlyList<RaidLevel> Levels, IReadOnlyList<string> Rules);

/// <summary>Something that is different about a fight, as data for the sim.</summary>
/// <param name="Boss">What the boss has from the start to the end.</param>
/// <param name="Team">What every unit of the players has.</param>
public sealed record RaidRule(string Id, IReadOnlyList<EffectConfig> Boss, IReadOnlyList<EffectConfig> Team);

/// <summary>One week.</summary>
/// <param name="Rules">Null: those of the boss.</param>
public sealed record RaidTurn(string Boss, IReadOnlyList<string>? Rules = null);

/// <summary>From this week on these bosses come one after the other, and then again from the first one.</summary>
/// <param name="From">The first day of a week.</param>
public sealed record RaidPlanFrom(DateOnly From, IReadOnlyList<RaidTurn> Turns);

/// <summary>What /config will say about the Weekly Raid.</summary>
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

    public required IReadOnlyList<RaidRule> Rules { get; init; }

    public required IReadOnlyList<RaidBoss> Bosses { get; init; }

    /// <summary>
    /// The oldest first. To change the order, add a line that begins in a coming week: changing one that has begun would change
    /// the boss in the middle of a week.
    /// </summary>
    public required IReadOnlyList<RaidPlanFrom> Weeks { get; init; }

    /// <summary>
    /// The one place to change when the config has the Weekly Raid (T-055): make the terms from it. Until then it is closed for
    /// everybody, and the log names what is missing. Four values have a home already and get no second one: README.md.
    /// </summary>
    public static RaidPlan From(GameConfig config) => new(null,
    [
        "raids.json: the bosses with their levels in order" + (config.Tables.RaidTable.Count > 0 ? "" : ", and a row with a stage for each level"),
        "raids.json: how many levels and how many rules a boss has",
        "raids.json: gold and materials of each level for every win",
        "raids.json: cores, stones and crystals of each level for a full win, and the frame of the last one",
        "raids.json: how many wins of a week are full, and how many crystals a week has",
        "raids.json: the rules, with what they do to the boss and to the team",
        "raids.json: from which week on which boss comes, and with which rules",
        "the row for the Weekly Raid in the table of the unlocks: rank and awakened unit",
    ]);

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
            Need(boss.Levels[^1].Crystals * FullWinsPerWeek >= CrystalsPerWeek, $"{boss.Id}: nobody can get all crystals of a week");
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
            foreach (var side in new[] { effects.SelectMany(rule => rule.Boss), effects.SelectMany(rule => rule.Team) })
                Need(side.Select(effect => effect.Id).Distinct().Count() == side.Count(), $"{who}: two effects of the rules have one number, and the sim could not tell them apart");
        }

        void CheckLevel(RaidLevel level, bool isLast)
        {
            var stage = config.Tables.RaidTable.TryFindById(level.Raid, out var raid) && config.Tables.StageTable.TryFindById(raid.Stage, out var found) ? found : null;
            Need(stage != null, $"{level.Raid} is no raid with a stage");
            Need(stage.Waves.Any(wave => wave.Enemies.Any(spawn => spawn.Boss != null)), $"{level.Raid}: its stage has no boss");
            Need(Good(level.Always) && Good(level.Full), $"{level.Raid}: a broken reward, or one that the config does not know");
            Need(level.Always.All(line => IsPlain(line.Item)), $"{level.Raid}: more than gold and materials with every win, or something that only full wins give");
            Need(level.Full.All(line => line.Item != WalletItems.Crystals), $"{level.Raid}: crystals that nobody counts for the week");
            Need(level.Crystals is >= 0 and <= MostOfOneItem, $"{level.Raid}: less than no crystals, or too many to count");
            Need(isLast ? !string.IsNullOrWhiteSpace(level.Frame) : level.Frame == null, $"{level.Raid}: the last level has a frame, and no other");
            // The room rolls the drops of the stage with every win, also after the full ones.
            IEnumerable<string> tables = drops.Of(stage).LuckTable is { } luck ? stage.Drops.Append(luck) : stage.Drops;
            foreach (var reward in tables.SelectMany(id => config.Tables.DropTable.FindById(id).Entries).Select(entry => entry.Reward))
                Need(reward.Kind == RewardKind.Nothing || (reward.Kind is RewardKind.Material or RewardKind.Currency && IsPlain(reward.Id!)),
                    $"{level.Raid}: its stage drops {reward.Id} with every win, which is more than gold and materials");
        }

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

/// <summary>What the config gives: the terms, or why there are none.</summary>
public sealed record RaidPlan(RaidTerms? Terms, IReadOnlyList<string> Missing);
