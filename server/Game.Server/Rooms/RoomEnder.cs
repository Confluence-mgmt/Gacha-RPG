using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Social;
using Microsoft.Extensions.Options;

namespace Game.Server.Rooms;

/// <summary>
/// The end of a fight, and what everybody gets for it. Each step is a change of its own that works once, however often it is asked
/// for and on whatever server: so the one that made the fight does it, and when that one is gone, any other.
/// </summary>
internal sealed class RoomEnder(
    ChangeHandler changes, RoomStore store, RoomTerms terms, DailyRules daily, ConfigArchive archive, StageLooter looter, IPlayerEnergy energy, IMissionReports missions,
    PlayerFriends friends, IOptions<ServerSettings> settings, TimeProvider clock, ILogger<RoomEnder> log)
{
    /// <summary>Also the reason in the ledger, the box and the mail. Stored: never rename them.</summary>
    private const string End = "Rooms.End", Win = "Rooms.Win";

    /// <summary>In one change of the host: how it ended, who is owed something, and the energy back if it was not won.</summary>
    /// <returns>How it really ended. That can be something else, if another server was first.</returns>
    public Task<SavedFight> EndAsync(FightReport report, CancellationToken cancel) => EndAsync(report, givesBack: true, cancel);

    private async Task<SavedFight> EndAsync(FightReport report, bool givesBack, CancellationToken cancel)
    {
        try
        {
            await changes.RunForJobAsync($"{End}.{report.Fight}.{(givesBack ? "" : "NoEnergy")}", Today, report.Payer, async (change, _) =>
            {
                var saved = await RoomStore.LoadAsync(change, report.Fight);
                if (saved.Result is not null) return false;
                await RoomStore.EndAsync(change, report);
                if (report.Result == RoomEnds.Won || !givesBack) return true;
                // Payments are forgotten after RequestDays (Daily/PlayerEnergy.cs). By then the energy is long full again.
                if (saved.Age < TimeSpan.FromDays(settings.Value.RequestDays) - TimeSpan.FromHours(1)) await energy.GiveBackAsync(change, report.Fight);
                else log.LogError("Room fight {Fight} ends after {Age} as {Result}, too late to give the energy back to {Player}", report.Fight, saved.Age, report.Result, report.Payer);
                return true;
            }, cancel);
        }
        catch (RefusedException e) when (givesBack && e.Message is ErrorCodes.NotFound or DailyErrorCodes.TooMuchEnergy)
        {
            // It can never come back. Without its end the players could never fight again, so it ends all the same, and somebody looks.
            log.LogCritical("The energy for room fight {Fight} does not go back to {Player}: {Code}", report.Fight, report.Payer, e.Message);
            return await EndAsync(report, givesBack: false, cancel);
        }
        return (await store.FindAsync(report.Fight, cancel))!;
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
        return await changes.RunForJobAsync($"{Win}.{fight}", Today, player, async (change, request) =>
        {
            // Again, now that nobody else is at it.
            var me = (await RoomStore.LoadAsync(change, fight)).Players.Single(one => one.Player == player);
            if (me.State == RoomStore.Paid) return RoomStore.Reward(await RoomStore.RewardAsync(change, fight));
            var reward = new RoomReward { Fight = fight, Outcome = RoomEnds.ToOutcome(saved.Result) };
            if (won)
            {
                var calendar = new GameCalendar(daily.DayStartsAtUtcHour, daily.WeekStartsOn);
                var day = calendar.DayOf(endedAt);
                var idle = me.Acted ? 0 : await RoomStore.IdleWinsAsync(change, calendar.StartOf(day), calendar.StartOf(day.AddDays(1)));
                var share = terms.Rules.RewardShareBp(won, left: false, me.Acted, idle);
                (reward.Received, reward.Loot) = await looter.GiveAsync(change, request, Win, new(
                    fight, saved.Stage, config!, saved.Payer,
                    [.. saved.Players.Select(one => new WonSeat(
                        one.Player, [.. saved.Team.Where(unit => unit.PlayerSlot == one.Seat).Select(unit => unit.Luck)], one.Player == player && share < RoomRules.FullBp))]));
                await missions.ReportAsync(change, MissionKinds.CoopWon, at: endedAt);
                await missions.ReportAsync(change, MissionKinds.BossWon, at: endedAt);
            }
            // Fought to its end, won or lost: they have met.
            reward.First = await friends.BattleOverAsync(change, request, [.. saved.Players.Where(one => one.Player != player).Select(one => one.Player)]);
            await RoomStore.PaidAsync(change, fight, reward, won && !me.Acted ? endedAt : null);
            return reward;
        }, cancel);
    }

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
