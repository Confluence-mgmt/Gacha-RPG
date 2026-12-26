using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Growth;
using Game.Server.Box;
using Game.Server.Tests.Battles;
using Game.Sim;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using ItemAmount = Game.Server.Arena.ItemAmount;

namespace Game.Server.Tests.Arena;

/// <summary>The Arena with the numbers of /config: they arrive where they belong, and they make sense together.</summary>
[Collection(ServerTests.Name)]
public sealed class ShippedArenaTests(PostgresFixture postgres)
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(TestConfig.Shipped);

    private static readonly ArenaTerms Terms = ArenaTerms.From(Shipped).Terms!;

    /// <summary>Each key gets a value of its own, so that two swapped wires show.</summary>
    [Fact]
    public void EachValueGoesWhereItBelongs()
    {
        var stages = ConfigLoader.Parse(TestConfig.Shipped, "stages");
        stages["rules"]!["unlocks"]!.Single(row => (string?)row["feature"] == "arena")["rank"] = 77;
        var missions = ConfigLoader.Parse(TestConfig.Shipped, "missions");
        missions["rules"]!["dayStartsAtUtcHour"] = 9;
        var arena = JObject.Parse("""
            { "rules": { "teamSize": 11, "storedTries": 12, "tryRegenMs": 13, "fightMs": 14, "beginnerWins": 15, "damageBp": 16, "healingBp": 17, "startRating": 18, "lowestRating": 19, "ratingStep": 20, "listSize": 21,
                "listRestMs": 22, "sameOpponentRestMs": 5000000023, "mostIdleDays": 24, "mostLostDefenses": 25, "lostDefenseRestMs": 26, "lowestPowerBp": 27, "highestPowerBp": 28, "ratingRange": 29, "seasonMinWins": 30,
                "ranksLostPerSeason": 31, "ratingKeptBp": 32, "power": { "hpBp": 33, "atkBp": 34, "defBp": 35 } },
              "ranks": [{ "id": "low", "badges": 36, "first": [{ "kind": "currency", "id": "a", "count": 37 }], "season": [{ "kind": "material", "id": "b", "count": 38 }] }],
              "wins": { "beginner": [{ "kind": "currency", "id": "c", "count": 39 }], "fighter": [{ "kind": "currency", "id": "d", "count": 40 }], "master": [{ "kind": "currency", "id": "e", "count": 41 }],
                "house": [{ "kind": "currency", "id": "f", "count": 42 }], "weak": [{ "kind": "currency", "id": "g", "count": 43 }] },
              "firstMaster": [{ "kind": "currency", "id": "h", "count": 44 }], "beginnerSeason": [{ "kind": "currency", "id": "i", "count": 45 }],
              "places": [{ "upTo": 46, "minRating": 47, "gives": [{ "kind": "currency", "id": "j", "count": 48 }] }, { "minRating": 49, "gives": [] }],
              "expected": [{ "from": 50, "winsBp": 51 }],
              "house": [{ "id": "us", "units": [{ "unit": "u01", "tier": "awakened", "level": 90, "breaks": 0, "items": [null, { "id": "eq_worn_tuning_fork", "level": 10, "breaks": 2 }, null] }] }] }
            """);
        var made = ArenaTerms.From(ConfigLoader.Load(TestConfig.Shipped.With("stages", stages.ToString()).With("missions", missions.ToString()).With("arena", arena.ToString()))).Terms!;
        Assert.Equivalent(new ArenaRules
        {
            UnlockRank = 77,
            DayStartsAtUtcHour = 9,
            TeamSize = 11,
            StoredTries = 12,
            TryRegenMs = 13,
            FightMs = 14,
            BeginnerWins = 15,
            StartRating = 18,
            LowestRating = 19,
            RatingStep = 20,
            ListSize = 21,
            ListRestMs = 22,
            SameOpponentRestMs = 5_000_000_023,
            MostIdleDays = 24,
            MostLostDefenses = 25,
            LostDefenseRestMs = 26,
            LowestPowerBp = 27,
            HighestPowerBp = 28,
            RatingRange = 29,
            SeasonMinWins = 30,
            RanksLostPerSeason = 31,
            RatingKeptBp = 32,
            Ranks = [new("low", 36, [new("a", 37)], [new("b", 38)])],
            BeginnerWinReward = [new("c", 39)],
            FighterWinReward = [new("d", 40)],
            MasterWinReward = [new("e", 41)],
            HouseWinReward = [new("f", 42)],
            WeakWinReward = [new("g", 43)],
            FirstMasterReward = [new("h", 44)],
            BeginnerSeasonReward = [new("i", 45)],
            Places = [new(46, 47, [new("j", 48)]), new(int.MaxValue, 49, [])],
            Expected = [new(50, 51)],
        }, made.Rules, strict: true);
        Assert.Equal((new PowerRules(33, 34, 35), 16, 17), (made.Power, made.DamageBp, made.HealingBp));
        var unit = Assert.Single(Assert.Single(made.House, team => team.Id == "us").Units);
        // Level 90 without a break is what units.json says, and an item on its last level what equipment.json says.
        Assert.Equal(("u01", (int)Tier.Awakened, 6_000L, 3_145L, 2_200L, 0, 0), (unit.Unit, unit.Tier, unit.MaxHealth, unit.Attack, unit.Defense, unit.PlayerSlot, unit.UnitSlot));
        Assert.Equal((null, "eq_worn_tuning_fork", null), (unit.Items[0], unit.Items[1], unit.Items[2]));
        Assert.NotNull(unit.Worn[1]);
    }

    /// <summary>From somebody who just reached the Arena up to the strongest there can be: enough fair teams of ours, also when no other player is there.</summary>
    [Fact]
    public void EverybodyFindsFairHouseTeams()
    {
        long[] powers = [.. Terms.House.Select(team => Terms.Power.Of(team.Units))];
        Assert.Equal(powers.Order(), powers);
        // The best team with everything: the last level, all breaks, all boosts, the best items.
        var growth = GrowthBook.Of(Shipped).Rules;
        var last = Shipped.Growth!.Tiers.Single(line => line.Tier == Tier.Ascended);
        var state = new GrowthState(Server.Growth.UnitTier.Ascended, last.LevelCap, 0, last.MaxBreaks, 1, new(0, 0, 0));
        var room = growth.BoostRoom(state);
        var boosts = Terms.Power.Of([new() { MaxHealth = room.Hp, Attack = room.Atk, Defense = room.Def }]) * Terms.Rules.TeamSize;
        var strongest = powers[^1] + boosts;
        for (var power = powers[1]; power <= strongest; power += power / 50)
        {
            var fair = powers.Count(house => house * 10_000 >= power * Terms.Rules.LowestPowerBp && house * 10_000 <= power * Terms.Rules.HighestPowerBp);
            Assert.True(fair >= 3, $"only {fair} fair house teams for the power {power} of {string.Join(", ", powers)}");
        }
    }

    /// <summary>12.1: 40 to 90 seconds. Between equals, both on auto, of every strength.</summary>
    [Fact]
    public void AFightLastsAsLongAsTheSpecSays()
    {
        var seconds = Terms.House.Select(team => (team.Id, Seconds: Enumerable.Range(1, 5).Select(seed => Play(team.Units, (ulong)seed)).Order().ElementAt(2))).ToArray();
        Assert.True(Array.TrueForAll(seconds, one => one.Seconds is >= 40 and <= 90), string.Join("\n", seconds));

        static int Play(IReadOnlyList<BattleUnit> team, ulong seed)
        {
            var battle = ArenaFight.Begin(Shipped, team, team, Terms.DamageBp, Terms.HealingBp, seed).Create();
            while (battle.State.Outcome == BattleOutcome.Running) battle.Step([]);
            return battle.State.Tick / SimInfo.TicksPerSecond;
        }
    }

    /// <summary>The server with /config: the Arena is open, a player alone in it finds five teams of ours, fights one and gets medals.</summary>
    [Fact]
    public async Task ThePlayerWhoIsAloneCanPlay()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        Assert.DoesNotContain(log.Lines, line => line.Contains("Arena is closed", StringComparison.Ordinal));
        var player = await server.NewPlayerAsync();
        await PostgresFixture.ExecuteAsync(server.Database, "UPDATE players SET rank = 10 WHERE id = @me", ("me", player.Id));
        await Box.BoxSamples.ChangeAsync(server, player.Id, (box, change, request) => box.GiveAsync(change, request, "Test.New", [Gift.Unit("u01", 1), Gift.Unit("u04", 1), Gift.Unit("u05", 1)]));
        await PostgresFixture.ExecuteAsync(server.Database, "UPDATE units SET level = 40 WHERE player_id = @me", ("me", player.Id));
        var units = await BattleSamples.IdsAsync(server, player.Id, "units", "unit");
        using var phone = server.Connect(player.Token);
        var arena = phone.Service<IArenaService>();
        await arena.OpenArena(new() { RequestId = Guid.NewGuid() });
        await arena.SetDefense(new() { RequestId = Guid.NewGuid(), Units = [.. units.Values] });
        var list = (await arena.FindOpponents(new() { RequestId = Guid.NewGuid() })).Now.Opponents;
        Assert.Equal(5, list.Length);
        Assert.All(list, one => Assert.True(one is { House: not null, TooWeak: false }));
        var weakest = list.MinBy(one => one.Power)!;
        var fight = await arena.StartArena(new() { RequestId = Guid.NewGuid(), OpponentId = weakest.Id, Units = [.. units.Values], ConfigHash = server.Services.GetRequiredService<Game.Server.Configs.ServerConfig>().LiveHash.ToString() });
        var done = await arena.FinishArena(ArenaPlay.ToTheEnd(fight, ("", TestConfig.QuietFolder)));
        Assert.Equal(ArenaResult.Won, done.Result);
        Assert.Equal(4L, await PostgresFixture.ScalarAsync<long>(server.Database, "SELECT amount FROM wallet WHERE player_id = @me AND item = 'arena_medal'", ("me", player.Id)));
    }
}
