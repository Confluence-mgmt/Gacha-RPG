using System.Diagnostics.CodeAnalysis;
using Game.Contracts;
using Game.Server.Rooms;
using Game.Sim;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>After a fight each player is praised for the one thing that they did best (spec 13.2), and the server worked it out.</summary>
[Collection(ServerTests.Name)]
public sealed class PraiseTests(PostgresFixture postgres)
{
    /// <summary>
    /// The real server, a won and a lost fight, one player who did nothing and one who left: each of the others has exactly one praise, all read the
    /// same ones, and the amounts are those of the fight as the phones saw it.
    /// </summary>
    [Theory]
    [InlineData("r_rats", RoomOutcome.Won)]
    [InlineData("r_giant", RoomOutcome.Lost)]
    public async Task OneEach(string raid, RoomOutcome outcome)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        await server.RoomAsync(raid, players);
        await server.FightAsync(players);
        var info = players[0].Fight!;
        await players[1].TapAsync();
        await server.ToTheEndAsync(players);

        var praises = players[0].Reward!.Praises;
        Assert.Equal(outcome, players[0].Reward!.Outcome);
        Assert.Equal(players.Select(one => (one.Me.Number, one.Tag)).Order(), praises.Select(one => (one.Seat, one.Tag)));
        Assert.Equal(2, praises.Select(one => one.Kind).Distinct().Count()); // nobody heals or breaks here: damage, and holding out
        foreach (var player in players)
        {
            Assert.Null(player.Wrong);
            Assert.Equal(praises.Select(Text), player.Reward!.Praises.Select(Text));
        }
        // For whoever was away it stands in the database, the same.
        Assert.Equal(praises.Select(Text), (await players[2].LastAsync())!.Reward!.Praises.Select(Text));
        Assert.Equal(praises.Select(Text), await SavedAsync(server, info.Fight));
        var seen = Seen(players[0], info);
        Assert.All(praises, one => Assert.Equal(seen[one.Seat][(int)one.Kind], one.Amount));

        // It is written once. The older guard of the row would refuse this first, so it steps aside.
        await ExecuteAsync(server.Server.Database, "ALTER TABLE room_fighters DISABLE TRIGGER guard_room_fighter");
        foreach (var change in new[] { "praise_amount = praise_amount + 1", "praise = 'Company'", "praise = NULL, praise_amount = NULL" })
            Assert.Contains("is given once", (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(server.Server.Database, "UPDATE room_fighters SET " + change))).MessageText, StringComparison.Ordinal);
    }

    /// <summary>Whoever left on purpose gets none, and neither does anybody after a fight that never was.</summary>
    [Fact]
    public async Task NoneForWhoeverLeftOrForNoFight()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await server.PassAsync(300);
        await players[1].DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.ToTheEndAsync(players[0]);
        Assert.Equal(players[0].Tag, Assert.Single(players[0].Reward!.Praises).Tag);
        Assert.Equal(1L, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fighters WHERE praise IS NOT NULL"));
    }

    /// <summary>By the part of the team's work, not by the size of the number: ten million of damage are not better than all the healing there was.</summary>
    [Fact]
    public void ByThePartOfTheWhole()
    {
        var did = new Dictionary<int, long[]> { [0] = Did(damage: 10_000_000, healing: 3), [1] = Did(damage: 4_000_000, healing: 500), [2] = Did(damage: 6_000_000, breaking: 80) };
        Assert.Equal([new(RoomPraiseKind.Damage, 10_000_000), new(RoomPraiseKind.Healing, 500), new(RoomPraiseKind.Breaking, 80)], Of(did, 0, 1, 2));

        // Both are the best at the same thing. The second one hears what comes next.
        did = new() { [0] = Did(damage: 90, breaking: 10), [1] = Did(damage: 10, breaking: 90), [2] = Did(damage: 80, enduring: 1), [3] = Did() };
        Assert.Equal([new(RoomPraiseKind.Damage, 90), new(RoomPraiseKind.Breaking, 90), new(RoomPraiseKind.Enduring, 1), new(RoomPraiseKind.Company, 0)], Of(did, 0, 1, 2, 3));

        // There is nothing else to say about them.
        did = new() { [0] = Did(damage: 50), [1] = Did(damage: 60) };
        Assert.Equal([new(RoomPraiseKind.Damage, 50), new(RoomPraiseKind.Damage, 60)], Of(did, 0, 1));

        // A borrowed unit did most of the damage: then it is not what this player did best. Nobody praises the unit itself.
        did = new() { [0] = Did(damage: 10, enduring: 60), [1] = Did(damage: 90, enduring: 40) };
        Assert.Equal([new(RoomPraiseKind.Enduring, 60)], Of(did, 0));

        // As far as numbers go.
        did = new() { [0] = Did(damage: long.MaxValue), [1] = Did(damage: long.MaxValue - 1, healing: 1) };
        Assert.Equal([new(RoomPraiseKind.Damage, long.MaxValue), new(RoomPraiseKind.Healing, 1)], Of(did, 0, 1));
    }

    /// <summary>Whatever they did: one each, never a thing that somebody did not do, the same whatever the order, and nothing twice while there is something else.</summary>
    [Fact]
    [SuppressMessage("Security", "CA5394", Justification = "A test")]
    public void WhateverTheyDid()
    {
        var dice = new Random(191);
        for (var i = 0; i < 20_000; i++)
        {
            var seats = Enumerable.Range(0, dice.Next(1, 5)).ToArray();
            var did = seats.ToDictionary(seat => seat, _ => Enumerable.Range(0, Praises.Kinds).Select(kind => kind == 0 ? 0L : dice.Next(3) * (long)dice.Next(5)).ToArray());
            var given = Praises.Of(did, seats);
            Assert.Equal(seats, given.Keys.Order());
            Assert.All(given, one => Assert.Equal(did[one.Key][(int)one.Value.Kind], one.Value.Amount));
            Assert.All(given, one => Assert.Equal(did[one.Key].All(amount => amount == 0), one.Value.Kind == RoomPraiseKind.Company));
            Assert.Equal(given.OrderBy(one => one.Key), Praises.Of(did.Reverse().ToDictionary(), [.. seats.Reverse()]).OrderBy(one => one.Key));
            foreach (var twice in given.Where(one => one.Value.Kind != RoomPraiseKind.Company).GroupBy(one => one.Value.Kind).Where(same => same.Count() > 1))
                Assert.True(twice.Count(one => Enumerable.Range(1, Praises.Kinds - 1).Any(kind => did[one.Key][kind] > 0 && given.Values.All(all => (int)all.Kind != kind))) <= 1); // the one who was the best at it
        }
    }

    /// <summary>The sim's own events: healing of the team, what somebody took for others, the bar that broke. And health is counted only as far as it was there.</summary>
    [Fact]
    public void WhatCounts()
    {
        var order = RoomSamples.Order(4);
        var plain = RoomSamples.Setup(order, AutoMode.On, health: 400_000);
        var heal = new EffectConfig { Id = 9_001, Kind = EffectKind.Heal, Target = EffectTarget.AllAllies, Amount = 40, DurationTicks = SimInfo.Forever };
        var cover = new EffectConfig { Id = 9_003, Kind = EffectKind.Cover, Target = EffectTarget.AllAllies, ChanceBp = 10_000, Amount = 10_000, DurationTicks = SimInfo.Forever };
        var setup = plain with { Players = [.. plain.Players.Select((unit, i) => i switch { 1 => unit with { Unit = unit.Unit with { Passives = [heal] } }, 2 => unit with { Unit = unit.Unit with { Passives = [cover] } }, _ => unit })] };
        var fight = new RaidFight(RoomSamples.Spec, RoomSamples.Rules, setup, 5);
        while (!fight.IsOver) fight.Step();
        var praise = fight.PraiseOf([0, 1, 2, 3]);
        Assert.Equal(RoomPraiseKind.Healing, praise[1].Kind);
        Assert.Equal(RoomPraiseKind.Covering, praise[2].Kind);
        Assert.Equal(4, praise.Values.Select(one => one.Kind).Distinct().Count());
        Assert.All(praise.Values, one => Assert.True(one.Amount > 0));
    }

    /// <summary>
    /// The seat beside him goes at once, as the seat of a borrowed unit does, and auto wins the fight with its far stronger unit. Without them in the
    /// whole his little damage would be all of it, and he would be praised for that.
    /// </summary>
    [Fact]
    public void WhoeverIsGoneStillCountsForTheWhole()
    {
        var order = RoomSamples.Order(4);
        var plain = RoomSamples.Setup(order, AutoMode.On, health: 400_000);
        var setup = plain with { Players = [.. plain.Players.Select((unit, i) => i == 0 ? unit : unit with { Unit = unit.Unit with { Attack = unit.Unit.Attack * 50 } })] };
        var fight = new RaidFight(RoomSamples.Spec, RoomSamples.Rules, setup, 5);
        foreach (var gone in new[] { 1, 2, 3 }) fight.Leave(gone);
        while (!fight.IsOver) fight.Step();
        Assert.True(fight.DamageOf(0) > 0);
        Assert.NotEqual(RoomPraiseKind.Damage, Assert.Single(fight.PraiseOf([0, 1, 2, 3])).Value.Kind);
    }

    /// <summary>What a phone sees of the fight, counted in the plainest way.</summary>
    private static Dictionary<int, long[]> Seen(RoomPlayer phone, RoomFightInfo info)
    {
        var did = info.Units.Select(unit => unit.PlayerSlot).Distinct().ToDictionary(seat => seat, _ => new long[Praises.Kinds]);
        var units = phone.Battle!.State.Units;
        var team = phone.Battle.State.PlayerCount;
        var health = units.ToDictionary(unit => unit.Index, unit => unit.MaxHealth);
        foreach (var one in phone.Events)
        {
            var (by, to) = (one.Source >= 0 && one.Source < team ? units[one.Source].Setup.PlayerSlot : -1, one.Target >= 0 && one.Target < team ? units[one.Target].Setup.PlayerSlot : -1);
            if (one.Type == BattleEventType.ArtsChained) did[by][(int)RoomPraiseKind.Chaining]++;
            if (one.Type == BattleEventType.BreakDamaged && by >= 0 && to < 0) did[by][(int)RoomPraiseKind.Breaking] += one.Amount;
            if (one.Type == BattleEventType.Healed)
            {
                health[one.Target] += one.Amount;
                if (by >= 0 && to >= 0) did[by][(int)RoomPraiseKind.Healing] += one.Amount;
            }
            if (one.Type is not (BattleEventType.Hit or BattleEventType.DamageOverTime)) continue;
            var lost = Math.Min(health[one.Target], one.Amount);
            health[one.Target] -= lost;
            if (to >= 0) did[to][(int)RoomPraiseKind.Enduring] += lost;
            else if (by >= 0) did[by][(int)RoomPraiseKind.Damage] += lost;
        }
        return did;
    }

    private static async Task<string[]> SavedAsync(RoomServer server, Guid fight) => (await ScalarAsync<string>(server.Server.Database,
        "SELECT string_agg(seat || ' ' || praise || ' ' || praise_amount, ',' ORDER BY seat) FROM room_fighters WHERE fight_id = @fight", ("fight", fight))).Split(',');

    private static string Text(RoomPraise one) => $"{one.Seat} {one.Kind} {one.Amount}";

    private static Praise[] Of(Dictionary<int, long[]> did, params int[] seats) => [.. Praises.Of(did, seats).OrderBy(one => one.Key).Select(one => one.Value)];

    private static long[] Did(long damage = 0, long healing = 0, long breaking = 0, long enduring = 0)
    {
        var did = new long[Praises.Kinds];
        (did[(int)RoomPraiseKind.Damage], did[(int)RoomPraiseKind.Healing], did[(int)RoomPraiseKind.Breaking], did[(int)RoomPraiseKind.Enduring]) = (damage, healing, breaking, enduring);
        return did;
    }
}
