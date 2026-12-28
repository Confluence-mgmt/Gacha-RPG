using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Social;
using Npgsql;

namespace Game.Server.Matching;

/// <summary>Units to borrow: whose they are, who may have them, and how they come into a fight.</summary>
public sealed class MatchGroups(
    NpgsqlDataSource database, ChangeHandler changes, MatchPlan plan, MatchDoor door, AccessTable access, PlayersWho players, ServerConfig server, TimeProvider clock, NameBook names) : IRoomGroups
{
    public async Task<FightOrder> FillAsync(FightOrder order, CancellationToken cancel)
    {
        if (plan.Terms is not { Rules: var rules } || order.Fighters.Count >= rules.Seats) return order;
        var people = new List<Seeker>();
        foreach (var fighter in order.Fighters)
            people.Add(new(NumberOf(fighter.Player), "", new(order.Raid, 1), await door.PowerAsync(fighter.Player, fighter.Units[0], cancel), "", AgeBand.Older, true, new Dictionary<string, int>(), []));
        var match = new Match(0, new(order.Raid, 1), "", "", rules.Seats, people, NumberOf(order.Payer));
        var now = clock.GetUtcNow();
        var crew = new Borrowing(rules).Fill(match, await LendersAsync(order, people, rules, now, cancel), now, RandomNumberGenerator.GetInt32);

        var units = crew.Players.ToDictionary(one => one.Player, one => one.Units);
        var free = Enumerable.Range(0, rules.Seats).Except(order.Fighters.Select(fighter => fighter.Seat));
        return order with
        {
            Fighters = [.. order.Fighters.Select(fighter => fighter with { Units = [.. fighter.Units.Take(units[NumberOf(fighter.Player)])] })],
            Borrowed = [.. crew.Borrowed.Zip(free, (one, seat) => new BorrowedFighter(seat, TagOf(one.ShownName), Copy(JsonSerializer.Deserialize<BattleUnit>(one.Unit)!, seat), one.ShownName[(TagLetters + OwnerLetters)..], Guid.ParseExact(one.ShownName.AsSpan(TagLetters, OwnerLetters), "N")))],
        };
    }

    /// <summary>
    /// After the start and not after the end: a copy of what each of them played with a moment ago, however it goes. Each player by
    /// themselves, one after the other with one connection, and one who fails takes nothing from the others.
    /// </summary>
    public async Task LendAsync(PaidFight fight, CancellationToken cancel)
    {
        if (plan.Terms is not { } terms) return;
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var failed = new List<Exception>();
        foreach (var fighter in fight.Order.Fighters)
        {
            var unit = Copy(fight.Units.First(one => one.PlayerSlot == fighter.Seat && one.UnitSlot == 0), 0);
            var lend = changes.RunForJobAsync($"Matching.Lend.{fight.Order.FightId}", day, fighter.Player, async (change, _) =>
            {
                var now = clock.GetUtcNow();
                var may = access.Ask(Feature.CoopWithStrangers, await players.ReadAsync(change.Command, change.PlayerId, change.Cancel), now).OwnSideIsOpen;
                if (may) await MatchStore.LendAsync(change, unit, MatchDoor.PowerOf(terms.Power, unit), server.LiveHash, now);
                else await MatchStore.TakeBackAsync(change);
                return may;
            }, cancel);
            await ((Task)lend).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (lend.Exception is { } why) failed.Add(why);
        }
        if (failed.Count > 0) throw new AggregateException($"{failed.Count} units of fight {fight.Order.FightId} are not there to borrow", failed);
    }

    private const int TagLetters = 6, OwnerLetters = 32;

    private static int TagOf(string shownName) => int.Parse(shownName.AsSpan(0, TagLetters), CultureInfo.InvariantCulture);

    /// <summary>The rules count with numbers. These are the random part of the id, so two players with the same one do not happen, and where it would matter it is looked at.</summary>
    internal static long NumberOf(Guid player) => BitConverter.ToInt64(player.ToByteArray(), 8);

    /// <summary>Everybody who may meet all of the group today, whatever was true when the unit was saved. The table is asked for both sides of each pair, as at the door of a room.</summary>
    private async Task<IReadOnlyList<RecentPlayer>> LendersAsync(FightOrder order, IReadOnlyList<Seeker> people, MatchRules rules, DateTimeOffset now, CancellationToken cancel)
    {
        Guid[] group = [.. order.Fighters.Select(fighter => fighter.Player)];
        var near = people.Select(one => MatchRules.Near(one.Power, rules.BorrowPowerBp)).ToArray();
        await using var connection = await database.OpenConnectionAsync(cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection);
        var found = await MatchStore.LendersAsync(Command, group, near.Max(one => one.Low), near.Min(one => one.High), server.LiveHash, now.AddMilliseconds(-rules.RecentMs), cancel);
        var who = await players.ReadAsync(Command, [.. group, .. found.Select(one => one.Player)], cancel);
        var open = found.Where(one => group.All(player => access.AskWith(Feature.CoopWithStrangers, who[one.Player], who[player], now).Allows(Feature.CoopWithStrangers))).ToArray();
        var named = await names.ReadAsync(Command, open.Select(one => one.Player), cancel);
        return
        [
            // The rules carry one text for whose it is: the six digits, the owner for the server alone, and behind them the name.
            .. open
                .Select(one => new RecentPlayer(NumberOf(one.Player), FriendReplies.Tag(one.Player).ToString(CultureInfo.InvariantCulture) + one.Player.ToString("N") + named.GetValueOrDefault(one.Player, NameBook.None), AgeBand.Older, one.Power, one.SavedAt, new HashSet<long>(), one.Unit)),
        ];
    }

    /// <summary>Without its place in the box and without its Luck, which belongs to whoever is there.</summary>
    private static BattleUnit Copy(BattleUnit unit, int seat) => new()
    {
        Unit = unit.Unit,
        Tier = unit.Tier,
        MaxHealth = unit.MaxHealth,
        Attack = unit.Attack,
        Defense = unit.Defense,
        Items = unit.Items,
        Worn = unit.Worn,
        Auto = unit.Auto,
        PlayerSlot = seat,
    };
}

/// <summary>What the export shows of 0021_match_lenders.sql, and what becomes of it when an account is deleted.</summary>
internal static class MatchTables
{
    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Removed("match_lenders", "The unit that others may borrow for a raid, as it was in your last one.", ["player_id"],
            PlayerField.Show("unit", "The unit, with its numbers, what it wore and your auto settings for it.").NoName(),
            PlayerField.Show("power", "How strong it is."),
            PlayerField.Hide("config_hash", "A check sum of the rules of the game at that time.").NoName(),
            PlayerField.Show("saved_at", "When you began that raid.")),
    ];
}
