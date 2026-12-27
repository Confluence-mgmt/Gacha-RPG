using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Summon;
using MessagePack;

namespace Game.Server.Progress;

/// <summary>Turns what the rules say into what is sent. It decides nothing.</summary>
internal static class ProgressReplies
{
    /// <param name="content">An open one.</param>
    /// <param name="number">Of its config.</param>
    /// <param name="state">Settled.</param>
    public static ProgressInfo Info(ProgressContent content, int number, ProgressState state, PlayerFacts facts, DateTimeOffset now)
    {
        var (book, today, next) = (content.Book!, content.Daily!.Look(now), content.Book!.Next(state, now));
        return new()
        {
            ServerTimeMs = now.ToUnixTimeMilliseconds(),
            Session = Session(content, number, state.Session),
            // Only what can be played: how much more there is, nobody can count.
            Stages = [.. content.Stages!.Look(state.Story).Where(line => book.CanEnter(state, line.Stage.Id, now)).Select(Stage)],
            Daily = [.. today.Open.Where(stage => book.CanEnter(state, stage.Id, now)).Select(stage => new DailyStageInfo { Id = stage.Id, Element = stage.Element })],
            DailyEndsAtMs = today.Until.ToUnixTimeMilliseconds(),
            // What is closed is not in the game yet, so the app does not hear of it.
            Unlocks = [.. content.Unlocks!.Rows.Where(row => row.Closed == null).Select(row => new UnlockInfo
            {
                What = Same<Unlock>(row.Feature),
                Open = content.Unlocks.Check(state, facts, row.Feature) is null,
                Stage = row.Stage,
                Chapter = row.Chapter ?? 0,
                Rank = row.Rank ?? 0,
                Unit = row.Unit switch
                {
                    null => UnlockUnit.None,
                    UnitNeed.AwakenedUnit => UnlockUnit.Awakened,
                    UnitNeed.AscendedUnitAtCap => UnlockUnit.AscendedAtCap,
                    _ => throw new InvalidOperationException($"the contract has no {row.Unit}"),
                },
            })],
            Next = new() { Kind = Same<NextKind>(next.Kind), Stage = next.Stage },
        };
    }

    /// <summary>With the mark over all of it.</summary>
    public static FirstSessionInfo Session(ProgressContent content, int number, FirstSessionState at)
    {
        var info = new FirstSessionInfo
        {
            Step = Same<SessionStep>(at.Next),
            Starters = at.Next == FirstStep.Starter ? [.. content.Session!.Starters] : [],
            Starter = at.Starter,
            Free = at.Next == FirstStep.FreeSummon ? Free(content, number, at.Summon) : null,
            LeveledUp = at.LeveledUp,
            Equipped = at.Equipped,
        };
        info.Seen = Convert.ToBase64String(SHA256.HashData(MessagePackSerializer.Serialize(info, Wire.Options)).AsSpan(0, 12));
        return info;
    }

    /// <summary>The enums have the same names. A test holds them together.</summary>
    public static T Same<T>(Enum one) where T : struct, Enum => Enum.Parse<T>(one.ToString());

    private static FreeSummonInfo Free(ProgressContent content, int number, FirstSummonState summon)
    {
        var shown = content.Session!.Summon.Show();
        var row = shown.Rows.Single(); // nothing rises, so the first pull has the chances of all
        return new()
        {
            Draws = summon.Number,
            Drawn = [.. summon.Drawn.Select(unit => new PulledOne { Id = unit.Id, Tier = SummonReplies.Tier(unit.Tier) })],
            RedrawsLeft = content.Session.Summon.RedrawsLeft(summon),
            Lost = summon.IsLost(number, content.Knows(summon)),
            MultiCount = shown.MultiCount,
            Odds = new() { FromPull = row.FromPull, Each = Tiers(row.Each), LastOfMulti = Tiers(row.LastOfMulti) },
            Roll = summon.Roll,
        };
    }

    private static TierChance[] Tiers(IReadOnlyList<ShownTier> tiers) => [.. tiers.Select(tier => new TierChance
    {
        Tier = SummonReplies.Tier(tier.Tier),
        Percent = tier.Percent,
        Items = [.. tier.Items.Select(item => new ItemChance { Id = item.Id, Featured = item.Featured, Percent = item.Percent })],
    })];

    private static StageInfo Stage(StageLine line) => new()
    {
        Id = line.Stage.Id,
        Chapter = line.Stage.Chapter,
        HardOf = line.Stage.HardOf,
        Won = line.Won,
        Goals = [.. line.Stage.Goals.Select(goal => new StageGoalInfo
        {
            Id = goal.Id,
            Rewards = [.. goal.Gets.Select(get => new ItemCount { Item = get.Item, Count = get.Count })],
            Done = line.GoalsDone.Contains(goal.Id),
        })],
    };
}
