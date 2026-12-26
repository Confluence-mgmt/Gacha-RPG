using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Wallet;
using Game.Sim.FromConfig;
using Grpc.Core;
using Npgsql;

namespace Game.Server.WeeklyRaid;

/// <summary>The books of the configs. The share of somebody who does nothing is the one of the rooms, so both halve the same wins.</summary>
public sealed class RaidBooks(RaidTermsOf terms, RoomTerms rooms)
{
    public RaidPlan PlanOf(GameConfig config)
    {
        var plan = terms.Config(config);
        return plan.Terms is { } its ? plan with { Terms = its with { Rooms = rooms.Rules } } : plan;
    }

    public RaidBook Of(GameConfig config) => new(PlanOf(config));

    public static string CodeOf(RaidRefusal reason) => reason switch
    {
        RaidRefusal.Closed => WeeklyRaidErrorCodes.Closed,
        RaidRefusal.NoRaidNow => WeeklyRaidErrorCodes.NoRaidNow,
        RaidRefusal.OtherWeek or RaidRefusal.UnknownRaid => WeeklyRaidErrorCodes.OtherWeek, // made for the raid, and a level of no boss
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "no player can cause it"),
    };
}

/// <summary>What a raid room asks and tells about the raid of the week. The fight, the energy, the drops of the stage and the guild are the room's own.</summary>
internal sealed class WeeklyRaids(RaidBooks books, GameConfig live, IPlayerUnlocks unlocks, PlayerBox box, DropDice dice, TimeProvider clock, ILogger<WeeklyRaids> log) : IRoomRaids
{
    /// <summary>The app shows a text for it in the mailbox. Stored: never rename it.</summary>
    private const string Win = "WeeklyRaid.Win";

    /// <summary>
    /// Also one that is made for the raid while this config has no numbers for it: during a deploy or after a rollback. Else the room of
    /// this server would pay a won fight without it. So a room can say why it is closed, and WonAsync fails and leaves the reward owed.
    /// </summary>
    public bool Has(string raid) => books.Of(live).Has(raid)
        || (live.Tables.RaidTable.TryFindById(raid, out var row) && live.Tables.StageTable.TryFindById(row.Stage, out var stage) && RoomDoor.IsWeekly(live, stage));

    public async Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, string raid, CancellationToken cancel)
    {
        var week = books.Of(live).WeekOf(clock.GetUtcNow());
        if (week.Refused is { } reason) return RaidBooks.CodeOf(reason);
        if (week.Value!.Levels.All(level => level.Raid != raid)) return WeeklyRaidErrorCodes.OtherWeek;
        return await unlocks.WhyClosedAsync(command, Feature.WeeklyRaid, cancel);
    }

    /// <summary>
    /// The one moment that decides which week it is. What comes out is what is fought and what BeginAsync writes down, also when that is
    /// tried again after four o'clock.
    /// </summary>
    public Task<RoomRaidRules> RulesAsync(FightOrder order, CancellationToken cancel)
    {
        var answer = books.Of(live).Begin(order.FightId, order.Raid, [.. order.Fighters.Select(fighter => fighter.Player)], clock.GetUtcNow());
        if (answer.Refused is { } reason) throw new RefusedException(StatusCode.FailedPrecondition, RaidBooks.CodeOf(reason));
        var begin = answer.Value!;
        return Task.FromResult(new RoomRaidRules([.. begin.Rules.Select(rule => rule.Id)], setup => RaidSetup.With(setup, begin.Rules), begin));
    }

    /// <summary>The room has just asked for everybody. Only the host can be asked again in here, and what is open stays open.</summary>
    public async Task BeginAsync(Change change, FightOrder order, RoomRaidRules rules)
    {
        await unlocks.NeedAsync(change, Feature.WeeklyRaid);
        await RaidStore.BeginAsync(change, (RaidBegin)rules.Mine!);
    }

    public Task<RoomRaidReward?> WonAsync(Change change, IChangeRequest request, RoomRaidWin win) => change.MustSucceedAsync(async () =>
    {
        // "paid" of the room is in this same change. So both of these are a fault of ours, and giving nothing is the safe answer.
        var entry = await RaidStore.SettleAsync(change, win.Fight) ?? throw new InvalidOperationException($"Raid fight {win.Fight} of player {change.PlayerId} was never begun, or is paid");
        var state = await RaidStore.LoadAsync(change.Command, change.PlayerId, entry.Week, change.Cancel);
        var answer = books.Of(win.Config).End(state, entry, new(RaidOutcome.Won, Left: false, win.Acted, win.IdleWinsBefore), dice.Below);
        if (answer.Value is not { } end) throw new InvalidOperationException($"The config of raid fight {win.Fight} does not say what it gives: {answer.Refused}");

        await RaidStore.SaveAsync(change, end.After, end.Frame, win.EndedAt);
        return (RoomRaidReward?)new RoomRaidReward
        {
            Full = end.IsFull,
            Halved = end.IsHalved,
            Received = await box.GiveAsync(change, request, Win, [.. end.Gives.Where(line => IsThere(win.Fight, line)).Select(line => Gift.Goods(line.Item, line.Count))]),
            Frame = end.Frame,
            WinsOfWeek = Math.Min(end.After.Wins, books.PlanOf(win.Config).Terms!.FullWinsPerWeek),
            CrystalsOfWeek = (int)end.After.Crystals,
        };
    });

    /// <summary>The fight may have begun with an older config. One thing that is gone must not keep back all the rest.</summary>
    private bool IsThere(Guid fight, Amount line)
    {
        if (WalletItems.IsKnown(live, line.Item)) return true;
        log.LogError("Raid fight {Fight} should give {Count} {Item}, and the config has it no longer", fight, line.Count, line.Item);
        return false;
    }
}
