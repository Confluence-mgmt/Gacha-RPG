using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Ranks;
using Game.Server.Selling;
using Game.Server.Shops;
using Game.Server.Social;
using Microsoft.Extensions.Options;

namespace Game.Server.Rooms;

/// <summary>
/// The end of a fight, and what everybody gets for it. Each step works once, however often it is asked for and on whatever server: so
/// the one that made the fight does it, and when that one is gone, any other. No step waits for a player that it is not about.
/// </summary>
public sealed class RoomEnder(
    RoomJob job, ChangeHandler changes, RoomStore store, RoomDoor door, RoomTerms terms, DailyRules daily, ConfigArchive archive, StageLooter looter, EventEarnings events, StageXpOf stageXp, TeamXp units, AutoSeller seller, IPlayerRanks ranks, IPlayerEnergy energy,
    IMissionReports missions, PlayerFriends friends, PlayerGuild guild, IOptions<ServerSettings> settings, TimeProvider clock, ILogger<RoomEnder> log, EntryNames names)
{
    /// <summary>Also the reason in the ledger, the box and the mail. Stored: never rename them.</summary>
    private const string Back = "Rooms.Back", Win = "Rooms.Win";

    /// <summary>How it ended, and who is owed something for it. It is about everybody in the fight, so it is in the change of none of them.</summary>
    /// <returns>How it really ended. That can be something else, if another server was first.</returns>
    public async Task<SavedFight> EndAsync(FightReport report, CancellationToken cancel)
    {
        await job.EndAsync(report, silent: null, cancel);
        return await store.FindAsync(report.Fight, cancel) ?? throw new InvalidOperationException($"Room fight {report.Fight} is not there");
    }

    /// <summary>In one change of the payer: the energy of a fight that was not won.</summary>
    public async Task GiveBackAsync(Guid fight, Guid payer, CancellationToken cancel)
    {
        if (await store.FindAsync(fight, cancel) is not { OwesEnergy: true } saved || saved.Payer != payer) return;
        // Payments are forgotten after RequestDays (Daily/PlayerEnergy.cs). By then the energy is long full again.
        if (saved.Age >= TimeSpan.FromDays(settings.Value.RequestDays) - TimeSpan.FromHours(1))
        {
            log.LogCritical("Room fight {Fight} is {Age} old, too late to give the energy back to {Player}", fight, saved.Age, payer);
            await SaveAsync("Late", _ => Task.FromResult(0));
            return;
        }
        try
        {
            await SaveAsync("", async change => (await energy.GiveBackAsync(change, fight)).Points);
        }
        catch (RefusedException e) when (e.Message is ErrorCodes.NotFound or DailyErrorCodes.TooMuchEnergy)
        {
            // It can never come back. So the player is told of none, nobody tries for ever, and somebody looks.
            log.LogCritical("The energy for room fight {Fight} does not go back to {Player}: {Code}", fight, payer, e.Message);
            await SaveAsync("Never", _ => Task.FromResult(0));
        }

        Task<int> SaveAsync(string how, Func<Change, Task<int>> give) => changes.RunForJobAsync($"{Back}{how}.{fight}", Today, payer, async (change, _) =>
        {
            var now = await RoomStore.LoadAsync(change, fight); // again, now that nobody else is at it
            if (!now.OwesEnergy) return now.EnergyBack ?? 0;
            var points = await give(change);
            await RoomStore.GaveBackAsync(change, fight, points);
            return points;
        }, cancel);
    }

    /// <summary>In one change of this player: everything for one fight. Only what the server wrote down counts.</summary>
    /// <returns>Null: there is nothing for this player. A second time: the same again.</returns>
    /// <exception cref="ConfigGoneException">Nobody can say what it gives. It stays owed.</exception>
    public async Task<RoomReward?> PayAsync(Guid fight, Guid player, CancellationToken cancel)
    {
        if (await store.FindAsync(fight, cancel) is not { EndedAt: { } endedAt } saved || saved.Players.All(one => one.Player != player || one.State is not (RoomStore.Owed or RoomStore.Paid)))
            return null;
        var won = saved.Result == RoomEnds.Won;
        var config = won ? await archive.GetAsync(saved.Config, cancel) : null; // before the change: it may have to read and check a lot
        var paid = await changes.RunForJobAsync($"{Win}.{fight}", Today, player, async (change, request) =>
        {
            // Again, now that nobody else is at it.
            var me = (await RoomStore.LoadAsync(change, fight)).Players.Single(one => one.Player == player);
            if (me.State == RoomStore.Paid) return RoomStore.Reward(await RoomStore.RewardAsync(change, fight));
            var reward = new RoomReward
            {
                Fight = fight,
                Outcome = RoomEnds.ToOutcome(saved.Result),
                Praises = [.. saved.Players.Where(one => one.Praise is not null).Select(one => new RoomPraise { Seat = one.Seat, Tag = FriendReplies.Tag(one.Player), Kind = one.Praise!.Value.Kind, Amount = one.Praise.Value.Amount })],
            };
            if (won)
            {
                var calendar = new GameCalendar(daily.DayStartsAtUtcHour, daily.WeekStartsOn);
                var day = calendar.DayOf(endedAt);
                var idle = me.Acted ? 0 : await RoomStore.IdleWinsAsync(change, calendar.StartOf(day), calendar.StartOf(day.AddDays(1)));
                var share = terms.Rules.RewardShareBp(won, left: false, me.Acted, idle);
                var roll = await looter.RollAsync(change, new(
                    fight, saved.Stage, config!, saved.Payer,
                    [.. saved.Players.Select(one => new WonSeat(
                        one.Player, [.. saved.Team.Where(unit => unit.PlayerSlot == one.Seat).Select(unit => unit.Luck)], one.Player == player && share < RoomRules.FullBp))]));
                // After the drops, as in a battle (the order of the tables), and before anything that looks at the units.
                var unitXp = (long)stageXp.Units(config!, config!.Tables.StageTable.FindById(saved.Stage)) * share / RoomRules.FullBp;
                reward.Units = await units.GiveAsync(change, request, Win, saved.Team.Where(unit => unit.PlayerSlot == me.Seat), (int)unitXp);
                var earned = Share(await events.WonAsync(change, fight), share);
                reward.Loot = roll.Loot;
                (reward.Received, reward.Sold) = await seller.PlaceAsync(change, request, Win, config!, saved.Stage, roll.Gifts, [.. earned]); // by the choice of this player, and nothing comes twice
                await missions.ReportAsync(change, MissionKinds.CoopWon, at: endedAt);
                await missions.ReportAsync(change, MissionKinds.BossWon, at: endedAt);
                // All the energy of the stage counts for everybody (R57), and the stage is the one of the start.
                reward.Rank = await ranks.EarnAsync(change, config!.Tables.StageTable.FindById(saved.Stage).Energy, share);
                if (me.Acted) await guild.WonAsync(change, fight);
                if (door.OwnerOf(saved.Raid) is { } owner) reward.Raid = await owner.WonAsync(change, request, new(fight, saved.Raid, config!, endedAt, me.Acted, idle, share < RoomRules.FullBp));
            }
            // Fought to its end, won or lost: they have met.
            reward.First = await friends.BattleOverAsync(change, request, [.. saved.Players.Where(one => one.Player != player && one.State != RoomStore.Gone).Select(one => one.Player)]);
            await RoomStore.PaidAsync(change, fight, reward, won && !me.Acted ? endedAt : null);
            return reward;
        }, cancel);
        try
        {
            return await names.AddAsync(player, paid, cancel);
        }
        catch (Exception e) when (!cancel.IsCancellationRequested)
        {
            // It is saved, and nobody sends it again: without the names it is worth as much.
            log.LogError(e, "The reward of room fight {Fight} for {Player} is paid and sent without the names of the others: they could not be read", fight, player);
            return paid;
        }
    }

    /// <summary>The currency of events, which is always counted, cut like all the rest of a win of somebody who did nothing (R50): rounded down.</summary>
    private static IEnumerable<Gift> Share(IEnumerable<Gift> gifts, int shareBp) =>
        gifts.Select(gift => Gift.Goods(gift.Id, gift.Count * shareBp / RoomRules.FullBp));

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
