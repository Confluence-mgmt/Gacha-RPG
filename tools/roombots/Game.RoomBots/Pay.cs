using System.Text.Json;
using Game.Contracts;
using Game.Server.Hosting;
using MessagePack;
using Npgsql;

namespace Game.RoomBots;

/// <summary>One seat of a fight, as the database has it.</summary>
/// <param name="Units">Ids in the box, those that this player brought.</param>
/// <param name="HasDrops">There is a row for it in drop_clears.</param>
public sealed record SavedSeat(Guid Player, long[] Units, string State, bool? Acted, RoomReward? Reward, bool HasDrops);

/// <param name="Result">Null: open.</param>
public sealed record SavedFight(Guid Fight, string? Result, int? Ticks, ulong? Hash)
{
    public string Stage { get; init; } = "";
    public DateTimeOffset EndedAt { get; init; }
    public Guid Payer { get; init; }
    public int Paid { get; init; }

    /// <summary>Energy. Null: none yet.</summary>
    public int? Back { get; init; }

    public SavedSeat[] Seats { get; init; } = [];
}

/// <summary>What one player has when the run is over.</summary>
/// <param name="RankXp">Since the last rank, as the server keeps it.</param>
public sealed record Purse(Guid Player, long Energy, int Rank, long RankXp, IReadOnlyDictionary<long, (int Level, long Xp)> Units);

/// <summary>What a win of a stage is worth, from the config.</summary>
public sealed record Prize(int Energy, int UnitXp, int RankXp);

/// <param name="Stages">By their ids.</param>
/// <param name="Ranks">The XP from each rank to the next, from rank 1 on.</param>
public sealed record Prizes(IReadOnlyDictionary<string, Prize> Stages, IReadOnlyList<long> Ranks);

/// <summary>Everything about rooms that the database has after a run, the rooms before the measurement too: only then the sums are right.</summary>
public sealed record Ledger(IReadOnlyList<SavedFight> Fights, IReadOnlyList<Purse> Players);

/// <summary>
/// What a room pays, judged by the database after the run. Who won has drops, rank XP and unit XP, once. Who did nothing gets half of it from the fourth win of a day on (13.4). Who left has nothing. The host has the
/// energy of a fight that was not won back, and paid for all others. Then the sums: what each player has is what they began with and what these fights say, and not one point more.
/// </summary>
public static class Pay
{
    /// <summary>With these <see cref="People"/> sends everybody off. One level under the highest, so that XP counts.</summary>
    public const int Energy = 1_000_000;

    /// <summary>13.4, "3 per day", and the start of a day in section 23.</summary>
    private const int IdleWinsInFull = 3, DayStartsAt = 4;

    private const string Won = "won", Lost = "lost", Cancelled = "cancelled", IsPaid = "paid", Nothing = "none";

    public static IEnumerable<string> WhatIsWrong(Ledger ledger, Prizes prizes, int level)
    {
        var (energy, rank, xp) = (new Dictionary<Guid, long>(), new Dictionary<Guid, long>(), new Dictionary<long, long>());
        var idle = new Dictionary<(Guid, DateTime), int>();
        foreach (var fight in ledger.Fights.OrderBy(fight => fight.EndedAt))
        {
            var prize = prizes.Stages[fight.Stage];
            if (fight.Paid != prize.Energy) yield return $"fight {fight.Fight} cost {fight.Paid} energy, and the stage says {prize.Energy}";
            int? back = fight.Result is Lost or Cancelled ? fight.Paid : null;
            if (fight.Back != back) yield return $"fight {fight.Fight} is {fight.Result}, and {fight.Back?.ToString() ?? "no"} energy came back, not {back?.ToString() ?? "none"}";
            Add(energy, fight.Payer, (fight.Back ?? 0) - fight.Paid);

            foreach (var seat in fight.Seats)
            {
                var name = $"fight {fight.Fight}, {fight.Result}, player {seat.Player}";
                if (seat.State is not (IsPaid or Nothing)) yield return $"{name} is still {seat.State}";
                if ((seat.State == IsPaid) != (seat.Reward is not null)) yield return $"{name} is {seat.State} {(seat.Reward is null ? "without" : "with")} a reward";
                var hasWon = seat.State == IsPaid && fight.Result == Won;
                if (seat.HasDrops != hasWon) yield return $"{name} is {seat.State} and has {(seat.HasDrops ? "" : "no ")}drops";
                if (seat.Reward is not { } reward) continue;
                if (reward.Fight != fight.Fight || reward.Outcome != (hasWon ? RoomOutcome.Won : RoomOutcome.Lost)) yield return $"{name} has the reward of fight {reward.Fight}, {reward.Outcome}";
                if (!hasWon)
                {
                    if (reward.Rank is not null || reward.Loot.Own.Length + reward.Loot.Luck.Length + reward.Units.Length + reward.Received.Lines.Length > 0) yield return $"{name} got something for a defeat";
                    continue;
                }
                var isHalf = false;
                if (seat.Acted == false)
                {
                    var today = (seat.Player, fight.EndedAt.UtcDateTime.AddHours(-DayStartsAt).Date);
                    var before = idle.GetValueOrDefault(today);
                    (isHalf, idle[today]) = (before >= IdleWinsInFull, before + 1);
                }
                var share = isHalf ? 2 : 1;
                if (reward.Loot.Halved != isHalf) yield return $"{name} did {(seat.Acted == false ? "nothing" : "something")}, and the drops are {(isHalf ? "not " : "")}halved";
                if (reward.Rank?.Gained != prize.RankXp / share) yield return $"{name} got {reward.Rank?.Gained ?? 0} rank XP, not {prize.RankXp / share}";
                if (!isHalf && reward.Loot.Own.Length == 0) yield return $"{name} got no drops of their own"; // the stage always gives souls and gold
                if (reward.Units.Length != seat.Units.Length) yield return $"{name} brought {seat.Units.Length} units, and {reward.Units.Length} got XP";
                Add(rank, seat.Player, prize.RankXp / share);
                foreach (var unit in seat.Units) Add(xp, unit, prize.UnitXp / share);
            }
        }
        foreach (var purse in ledger.Players)
        {
            if (Energy + energy.GetValueOrDefault(purse.Player) is var points && purse.Energy != points) yield return $"player {purse.Player} has {purse.Energy} energy, not {points}";
            if (rank.GetValueOrDefault(purse.Player) is var earned && prizes.Ranks.Take(purse.Rank - 1).Sum() + purse.RankXp is var has && has != earned) yield return $"player {purse.Player} has {has} rank XP with rank {purse.Rank}, not {earned}";
            foreach (var (id, unit) in purse.Units)
                if (xp.GetValueOrDefault(id) is var got && (unit.Level == level ? unit.Xp != got : got == 0)) yield return $"unit {id} of player {purse.Player} is at level {unit.Level} with {unit.Xp} XP, and it got {got} at level {level}";
        }

        static void Add<TKey>(Dictionary<TKey, long> all, TKey key, long more) where TKey : notnull => all[key] = all.GetValueOrDefault(key) + more;
    }

    /// <summary>Some of it comes a moment after the end of a fight, so this waits a little. What is owed after that is a fault.</summary>
    public static async Task<Ledger> ReadAsync(string database)
    {
        await using var source = NpgsqlDataSource.Create(database);
        for (var i = 0; i < 20 && await IsOwedAsync(); i++) await Task.Delay(500);
        return new(await FightsAsync(), await PlayersAsync());

        async Task<bool> IsOwedAsync()
        {
            await using var ask = source.CreateCommand("SELECT EXISTS (SELECT FROM room_fighters WHERE state = 'owed') OR EXISTS (SELECT FROM room_fights WHERE result <> 'won' AND energy_back IS NULL)");
            return (bool)(await ask.ExecuteScalarAsync())!;
        }

        async Task<IReadOnlyList<SavedFight>> FightsAsync()
        {
            var seats = new Dictionary<Guid, List<(Guid Player, int Seat, string State, bool? Acted, RoomReward? Reward, bool HasDrops)>>();
            await using (var read = source.CreateCommand("SELECT fight_id, player_id, seat::integer, state, acted, reward, EXISTS (SELECT FROM drop_clears d WHERE d.fight_id = p.fight_id AND d.player_id = p.player_id) FROM room_fighters p"))
            await using (var row = await read.ExecuteReaderAsync())
                while (await row.ReadAsync())
                {
                    if (!seats.TryGetValue(row.GetGuid(0), out var own)) seats[row.GetGuid(0)] = own = [];
                    own.Add((row.GetGuid(1), row.GetInt32(2), row.GetString(3), row.IsDBNull(4) ? null : row.GetBoolean(4), row.IsDBNull(5) ? null : MessagePackSerializer.Deserialize<RoomReward>(row.GetFieldValue<byte[]>(5), Wire.Options), row.GetBoolean(6)));
                }
            var fights = new List<SavedFight>();
            await using (var read = source.CreateCommand("SELECT id, result, ticks, end_hash, stage, coalesce(ended_at, now()), payer_id, paid, energy_back, team::text FROM room_fights"))
            await using (var row = await read.ExecuteReaderAsync())
                while (await row.ReadAsync())
                {
                    var team = JsonSerializer.Deserialize<BattleUnit[]>(row.GetString(9))!;
                    fights.Add(new(row.GetGuid(0), row.IsDBNull(1) ? null : row.GetString(1), row.IsDBNull(2) ? null : row.GetInt32(2), row.IsDBNull(3) ? null : unchecked((ulong)row.GetInt64(3)))
                    {
                        Stage = row.GetString(4),
                        EndedAt = row.GetFieldValue<DateTimeOffset>(5),
                        Payer = row.GetGuid(6),
                        Paid = row.GetInt32(7),
                        Back = row.IsDBNull(8) ? null : row.GetInt32(8),
                        Seats = [.. seats.GetValueOrDefault(row.GetGuid(0), []).Select(seat =>
                            new SavedSeat(seat.Player, [.. team.Where(unit => unit.PlayerSlot == seat.Seat).Select(unit => unit.Id)], seat.State, seat.Acted, seat.Reward, seat.HasDrops))],
                    });
                }
            return fights;
        }

        async Task<IReadOnlyList<Purse>> PlayersAsync()
        {
            var units = new Dictionary<Guid, Dictionary<long, (int, long)>>();
            await using (var read = source.CreateCommand("SELECT player_id, id, level::integer, xp::bigint FROM units"))
            await using (var row = await read.ExecuteReaderAsync())
                while (await row.ReadAsync())
                {
                    if (!units.TryGetValue(row.GetGuid(0), out var own)) units[row.GetGuid(0)] = own = [];
                    own[row.GetInt64(1)] = (row.GetInt32(2), row.GetInt64(3));
                }
            var players = new List<Purse>();
            await using (var read = source.CreateCommand("SELECT e.player_id, e.points::bigint, p.rank::integer, coalesce(r.xp, 0) FROM energy e JOIN players p ON p.id = e.player_id LEFT JOIN rank_xp r ON r.player_id = e.player_id"))
            await using (var row = await read.ExecuteReaderAsync())
                while (await row.ReadAsync()) players.Add(new(row.GetGuid(0), row.GetInt64(1), row.GetInt32(2), row.GetInt64(3), units.GetValueOrDefault(row.GetGuid(0), [])));
            return players;
        }
    }
}
