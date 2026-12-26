using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Daily;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Switches;
using Npgsql;

namespace Game.Server.Matching;

/// <summary>Why somebody may not wait any more.</summary>
public sealed record MatchNo(string Code, SwitchedOff? Off = null);

/// <summary>Everything about one player that is known when joining, and that the server itself has looked up.</summary>
public sealed record MatchEntry(int Power, RoomChoice Choice, IReadOnlyCollection<Guid> Blocked);

/// <summary>What the database says now about everybody who waits.</summary>
/// <param name="No">Whoever has to go, by player.</param>
/// <param name="Blocks">Among those who wait.</param>
public sealed record MatchNews(IReadOnlyDictionary<Guid, MatchNo> No, ILookup<Guid, Guid> Blocks);

/// <summary>Who may look for strangers, for what, and with which units. Reads only.</summary>
public sealed class MatchDoor(
    NpgsqlDataSource database, MatchPlan plan, RoomDoor door, RoomStarter starter, RoomStore store, Fighters fighters, GameConfig config,
    AccessTable access, PlayersWho players, DailyStore daily, DailyBook book, TimeProvider clock)
{
    /// <summary>In SwitchBoard.Features.</summary>
    public const string Feature = "Matching";

    /// <summary>
    /// The same questions as at the door of a room, for this player alone. The age first, then what is unlocked: door.WhyLockedAsync
    /// asks Progress/ for raids with others and for this kind of raid, and the feature that has the raid.
    /// </summary>
    /// <remarks>One connection after the other, never two at once: with a full pool each join would wait for the second one of another.</remarks>
    /// <returns>What to join with, or why not. "MustGo": then a wait from before is over too. Only the age does that: any other no is about this raid or these units, and the wait may be for others.</returns>
    /// <exception cref="RefusedException">The units are not this player's, or cannot fight together.</exception>
    public async Task<(MatchEntry? Entry, MatchNo? No, bool MustGo)> LookAsync(Guid player, string raid, long[] units, BattleAuto?[] auto, CancellationToken cancel)
    {
        if (await door.WhyAloneAsync(player, cancel) is { } alone) return (null, new(alone), true);
        if (await door.WhyLockedAsync(player, raid, cancel) is { } locked) return (null, new(locked), false);
        if (await WhyOffAsync(raid, cancel) is { } off) return (null, off, false);
        var choice = await starter.LookAsync(player, units, auto, cancel);

        var power = await PowerAsync(player, units[0], cancel);
        await using var connection = await database.OpenConnectionAsync(cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection) { Parameters = { new("me", player) } };
        var state = await daily.LookAsync(Command, cancel);
        var cost = book.Energy.CostOf(EnergyUse.Battle, door.StageOf(raid)?.Energy ?? 0, state.MadeAt, state.Now);
        if (book.Energy.Look(book.EnergyOf(state), state.Rank, state.Now).Points < cost) return (null, new(MatchingErrorCodes.NotEnoughEnergy), false);
        var blocked = await MatchStore.BlocksAsync(Command, [player], null, cancel);
        return (new(power, choice, [.. blocked[player]]), null, false);
    }

    /// <summary>A few questions for all of them together, once a round. What is unlocked stays unlocked, and the start of the fight asks everything once more.</summary>
    public async Task<MatchNews> NewsAsync(IReadOnlyDictionary<Guid, string> raids, CancellationToken cancel)
    {
        var no = new Dictionary<Guid, MatchNo>();
        foreach (var raid in raids.GroupBy(one => one.Value, one => one.Key, StringComparer.Ordinal))
        {
            var why = door.StageOf(raid.Key) is null ? new(RoomsErrorCodes.RaidClosed) : await WhyOffAsync(raid.Key, cancel);
            if (why is not null) foreach (var player in raid) no[player] = why;
        }
        await using var connection = await database.OpenConnectionAsync(cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection);
        var now = clock.GetUtcNow();
        foreach (var (player, who) in await players.ReadAsync(Command, [.. raids.Keys], cancel))
            if (access.Ask(Privacy.Feature.CoopWithStrangers, who, now) is { OwnSideIsOpen: false } closed) no[player] = new(PlayerAccess.Refusal(closed.Refused!.Value).Message);
        return new(no, await MatchStore.BlocksAsync(Command, [.. raids.Keys], [.. raids.Keys], cancel));
    }

    /// <summary>By the unit that always comes along, with all that it wears.</summary>
    public async Task<int> PowerAsync(Guid player, long unit, CancellationToken cancel)
    {
        var (units, items) = await store.BoxAsync(player, [unit], withItems: true, cancel);
        return units.Count == 0 ? throw new RefusedException(Grpc.Core.StatusCode.FailedPrecondition, RoomsErrorCodes.ChooseUnits)
            : PowerOf(plan.Terms!.Power, fighters.Make(config, units[0], items, null, 0, 0));
    }

    internal static int PowerOf(PowerRules rules, BattleUnit unit) => (int)Math.Min(int.MaxValue, rules.Of([unit]));

    private async Task<MatchNo?> WhyOffAsync(string raid, CancellationToken cancel)
    {
        SwitchKey[] keys = [SwitchKey.All, new(SwitchKinds.Feature, Feature)];
        if (await SwitchStore.FirstAsync(database.CreateCommand, keys, cancel) is { } off) return No(new(SwitchesService.Show(off)));
        try
        {
            await door.CheckSwitchAsync(raid, cancel);
            return null;
        }
        catch (RoomIsOffException e)
        {
            return No(e);
        }

        static MatchNo No(RoomIsOffException e) => new(e.Message, e.Off);
    }
}
