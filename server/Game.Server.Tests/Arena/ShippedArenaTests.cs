using Game.Balance;
using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Growth;
using Game.Server.Box;
using Game.Server.Tests.Battles;
using Game.Sim;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using Xunit.Abstractions;
using ItemAmount = Game.Server.Arena.ItemAmount;

namespace Game.Server.Tests.Arena;

/// <summary>The Arena with the numbers of /config: they arrive where they belong, and they make sense together.</summary>
[Collection(ServerTests.Name)]
public sealed class ShippedArenaTests(PostgresFixture postgres, ITestOutputHelper output)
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
        missions["rules"]!["weekStartsOn"] = "thursday";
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
            WeekStartsOn = DayOfWeek.Thursday,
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
        var last = Shipped.Growth!.Tiers.Single(line => line.Tier == Tier.Awakened);
        var state = new GrowthState(Server.Growth.UnitTier.Awakened, last.LevelCap, 0, last.MaxBreaks, 1, new(0, 0, 0));
        var room = growth.BoostRoom(state);
        var boosts = Terms.Power.Of([new() { MaxHealth = room.Hp, Attack = room.Atk, Defense = room.Def }]) * Terms.Rules.TeamSize;
        var strongest = powers[^1] + boosts;
        for (var power = powers[1]; power <= strongest; power += power / 50)
        {
            var fair = powers.Count(house => house * 10_000 >= power * Terms.Rules.LowestPowerBp && house * 10_000 <= power * Terms.Rules.HighestPowerBp);
            Assert.True(fair >= 3, $"only {fair} fair house teams for the power {power} of {string.Join(", ", powers)}");
        }
    }

    /// <summary>
    /// 12.1 and rulings R63 and R64: 40 to 90 seconds. Between equals of every strength, for an attacker who never opened the
    /// settings of auto, one with everything On and one who plays by hand.
    /// </summary>
    [Fact]
    public void AFightLastsAsLongAsTheSpecSays()
    {
        var (never, on, hand) = (Seconds(Attacker.NewUnits), Seconds(Attacker.AllOn), Seconds(Attacker.ByHand));
        Assert.Equal(on, never); // nobody loses by a setting made for the story
        // One pair of teams may be further away (ruling R63): a team with a healer takes long, one with nobody who heals is soon over, and one number for the damage cannot put that
        // right. Since T-070 both sides heal by rules and get orbs for it, so more of them take long: 34 to 540 s on auto, where it was 30 to 121 s against a defender who used his
        // healing by chance. So on auto one team in five may be over the 150 s, and only the time limit is above it.
        Assert.All(on, one => Assert.InRange(one, 20, Shipped.Combat.Battle.TimeLimitMs / 1_000));
        Assert.InRange(on.Count(one => one > 150), 0, on.Length / 5);
        Assert.All(hand, one => Assert.InRange(one, 20, 250));

        int[] Seconds(Attacker who)
        {
            var seconds = Terms.House.AsParallel().AsOrdered().Select(team => Enumerable.Range(1, 5).Select(seed => Play(team.Units, team.Units, seed, who).Seconds).Order().ElementAt(2)).ToArray();
            var median = seconds.Order().ElementAt(seconds.Length / 2);
            output.WriteLine($"{who}: median {median} s, house_01 to house_21 against themselves: {string.Join(" ", seconds)}");
            Assert.InRange(median, 40, 90);
            return seconds;
        }
    }

    /// <summary>Rulings R63 and R64. Fair pairs, each team as attacker and as defender: few fights end by the time limit, and which team is worth less or more than the others is known.</summary>
    /// <remarks>
    /// Until T-070 every team won as attacker and lost as defender, so none was ever outside 20 to 80%, and this said nothing about a team. Now it does. With the ten heroes of T-134 the list is
    /// less than half as long as it was. What was left was mostly Dorrin and Kaeda. Since T-237 a new unit gives its Arts at once, in the Arena too: now it is Sable, who is too strong there, and Oriel, who is too weak. The ones
    /// that are outside stand here by name. A new one is a mistake; one that is cured has to go from here.
    /// </remarks>
    [Fact]
    public void NoTeamIsUnbeatable()
    {
        List<string> odd = [];
        foreach (var who in new[] { Attacker.NewUnits, Attacker.ByHand })
        {
            var fights = FairFights(who);
            odd.AddRange(Odd(fights).Select(team => $"{who} {team}"));
            var late = fights.Count(fight => fight.Seconds >= Shipped.Combat.Battle.TimeLimitMs / 1_000);
            output.WriteLine($"{who}: {late} of {fights.Length} fights end by the time limit");
            Assert.InRange(late, 0, fights.Length / 100);
        }

        // At one strength, no hero decides it alone: ten teams, each with four of the ten, so that each hero is in four of them, and all of them against each other.
        foreach (var strength in new[] { 6, 13, 20 })
        {
            Dictionary<string, BattleUnit> all = [];
            foreach (var unit in House.OrderBy(team => Math.Abs(Array.IndexOf(House, team) - strength)).SelectMany(team => team.Units)) all.TryAdd(unit.Unit, unit);
            var heroes = all.Keys.Order(StringComparer.Ordinal).ToArray();
            Assert.True(heroes.Length >= 10, string.Join(" ", heroes));
            var teams = heroes.Select((_, first) => new[] { 0, 1, 3, 7 }.Select(next => heroes[(first + next) % heroes.Length]).Order(StringComparer.Ordinal).ToArray()).ToArray();
            var fights = Measure([.. teams.Select(team => (string.Join(" ", team), (IReadOnlyList<BattleUnit>)[.. team.Select((unit, slot) => Placed(all[unit], slot))], 0L))], (_, _) => true, 4, Attacker.NewUnits);
            foreach (var hero in heroes)
            {
                // Of the fights in which only one side has him.
                var his = fights.Where(fight => fight.Attacker.Contains(hero, StringComparison.Ordinal) != fight.Defender.Contains(hero, StringComparison.Ordinal)).ToArray();
                var wins = his.Average(fight => fight.Won == fight.Attacker.Contains(hero, StringComparison.Ordinal) ? 100.0 : 0);
                output.WriteLine($"with {hero}, as strong as {House[strength].Id}: {wins:0.0}%");
                if (wins is < 20 or > 80) odd.Add($"{House[strength].Id} with {hero}");
            }
        }
        Assert.Equal(string.Join("\n", KnownAsOdd), string.Join("\n", odd));

        static BattleUnit Placed(BattleUnit unit, int slot)
        {
            var copy = Assert.Single(ArenaFight.Shown(Shipped, [unit]));
            copy.UnitSlot = slot;
            return copy;
        }

        // Less than 20% or more than 80% of its fights.
        string[] Odd((string Attacker, string Defender, bool Won, int Seconds)[] fights)
        {
            var shares = fights.Select(fight => fight.Attacker).Distinct().Select(team =>
                (Team: team, Wins: fights.Where(fight => fight.Attacker == team || fight.Defender == team).Average(fight => fight.Won == (fight.Attacker == team) ? 100.0 : 0))).ToArray();
            output.WriteLine(string.Join("\n", shares.Select(one => $"{one.Team} wins {one.Wins:0.0}%")));
            return [.. shares.Where(one => one.Wins is < 20 or > 80).Select(one => one.Team)];
        }
    }

    private static readonly string[] KnownAsOdd =
    [
        "NewUnits house_01", "NewUnits house_05", "NewUnits house_06", "NewUnits house_15", "NewUnits house_19",
        "ByHand house_01", "ByHand house_05", "ByHand house_07", "ByHand house_13", "ByHand house_15", "ByHand house_19",
        "house_07 with u05", "house_07 with u10", "house_07 with u15", "house_14 with u05", "house_14 with u15", "house_21 with u02", "house_21 with u05", "house_21 with u15",
    ];

    /// <summary>
    /// Must-hold of T-070, spec 12.1. Between house teams whose power is in the fair range, each as attacker and as defender: who attacks on auto wins 40 to 75%, who plays by hand at most
    /// 90%, and the median fight lasts 40 to 90 s. "On", "Boss only" and the settings of a new unit are one and the same fight here (ruling R64).
    /// The choice of Arts is held to the same limits where both sides made it. Who alone saves for the cheapest Arts wins less, 35%: that choice is worse in these teams, at every damage that keeps the length.
    /// </summary>
    [Fact]
    public void AFairFightIsOpen()
    {
        foreach (var team in Terms.House)
            Assert.Single(new[] { Attacker.NewUnits, Attacker.AllOn, Attacker.AllBossOnly }.Select(who => Begin(team.Units, team.Units, 1, who).Fingerprint).Distinct());
        Look("on auto", FairFights(Attacker.NewUnits), 40, 75);
        Look("by hand", FairFights(Attacker.ByHand), 0, 90);
        foreach (var arts in Enum.GetValues<Sim.AutoArts>()) Look($"both with {arts}", Measure(House, IsFair, 3, Attacker.NewUnits, arts), 40, 75);

        void Look(string who, (string, string, bool Won, int Seconds)[] fights, int least, int most)
        {
            var wins = fights.Average(fight => fight.Won ? 100.0 : 0);
            var median = fights.Select(fight => fight.Seconds).Order().ElementAt(fights.Length / 2);
            output.WriteLine($"{who}: the attacker wins {wins:0.0}% of {fights.Length} fair fights, median {median} s");
            Assert.InRange(wins, least, most);
            Assert.InRange(median, 40, 90);
        }
    }

    private static readonly (string Id, IReadOnlyList<BattleUnit> Units, long Power)[] House = [.. Terms.House.Select(team => (team.Id, team.Units, Terms.Power.Of(team.Units)))];

    // Two tests look at the same fights.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Attacker, Lazy<(string Attacker, string Defender, bool Won, int Seconds)[]>> Fair = [];

    private static (string Attacker, string Defender, bool Won, int Seconds)[] FairFights(Attacker who) => Fair.GetOrAdd(who, _ => new(() => Measure(House, IsFair, 3, who))).Value;

    private static bool IsFair((string Id, IReadOnlyList<BattleUnit> Units, long Power) one, (string Id, IReadOnlyList<BattleUnit> Units, long Power) other) =>
        other.Power * 10_000 >= one.Power * Terms.Rules.LowestPowerBp && other.Power * 10_000 <= one.Power * Terms.Rules.HighestPowerBp;

    private static (string Attacker, string Defender, bool Won, int Seconds)[] Measure(
        (string Id, IReadOnlyList<BattleUnit> Units, long Power)[] teams, Func<(string Id, IReadOnlyList<BattleUnit> Units, long Power), (string Id, IReadOnlyList<BattleUnit> Units, long Power), bool> meet, int times, Attacker who,
        Sim.AutoArts? arts = null) =>
        [.. (from one in teams from other in teams where one.Id != other.Id && meet(one, other) from seed in Enumerable.Range(1, times) select (one, other, seed)).AsParallel().AsOrdered().Select(fight =>
        {
            var (won, seconds) = Play(fight.one.Units, fight.other.Units, fight.seed, who, arts);
            return (fight.one.Id, fight.other.Id, won, seconds);
        })];

    /// <summary>Who holds the phone of the attacker. NewUnits: on auto, with the settings that a new unit has.</summary>
    private enum Attacker { NewUnits, AllOn, AllBossOnly, ByHand }

    /// <param name="arts">Both sides chose these. Null: those of a new unit.</param>
    private static Server.Battles.Beginning Begin(IReadOnlyList<BattleUnit> attackers, IReadOnlyList<BattleUnit> defenders, int seed, Attacker who, Sim.AutoArts? arts = null)
    {
        var (mine, theirs) = (ArenaFight.Shown(Shipped, attackers), ArenaFight.Shown(Shipped, defenders));
        if (who != Attacker.NewUnits)
            foreach (var unit in mine) unit.Auto = new() { Modes = [.. Enumerable.Repeat((int)(who switch { Attacker.AllOn => AutoMode.On, Attacker.AllBossOnly => AutoMode.BossOnly, _ => AutoMode.Off }), 5)] };
        if (arts != null)
            foreach (var unit in mine.Concat(theirs)) unit.Auto!.Arts = (int)arts;
        return ArenaFight.Begin(Shipped, mine, theirs, Terms.DamageBp, Terms.HealingBp, (ulong)seed);
    }

    private static (bool Won, int Seconds) Play(IReadOnlyList<BattleUnit> attackers, IReadOnlyList<BattleUnit> defenders, int seed, Attacker who, Sim.AutoArts? arts = null)
    {
        var beginning = Begin(attackers, defenders, seed, who, arts);
        var (battle, hands, taps) = (beginning.Create(), new CarefulPlayer(Shipped, beginning.Setup), new List<BattleInput>());
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            if (who == Attacker.ByHand) hands.Look(battle.State, taps);
            battle.Step(taps.ToArray());
        }
        return (battle.State.Outcome == BattleOutcome.Victory, battle.State.Tick / SimInfo.TicksPerSecond);
    }

    /// <summary>The server with /config: the Arena is open, a player alone in it finds five teams of ours, fights one and gets medals.</summary>
    [Fact]
    public async Task ThePlayerWhoIsAloneCanPlay()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log,
            Wiring.RealSeamsFeature.Setting); // with the real numbers of the units, or no level would make anybody strong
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
        Assert.All(list, one => Assert.NotNull(one.House));
        // As many as EverybodyFindsFairHouseTeams promises.
        var fair = list.Where(one => !one.TooWeak).ToArray();
        Assert.InRange(fair.Length, 3, 5);
        var weakest = fair.MinBy(one => one.Power)!;
        // The dice of a fair fight can fall either way. This is about what a win does, so the player is far stronger by now: as strong as anybody can be at the launch.
        await PostgresFixture.ExecuteAsync(server.Database, "UPDATE units SET tier = @awakened, level = 90, breaks = 5 WHERE player_id = @me", ("awakened", (short)Server.Growth.UnitTier.Awakened), ("me", player.Id));
        var fight = await arena.StartArena(new() { RequestId = Guid.NewGuid(), OpponentId = weakest.Id, Units = [.. units.Values], SimVersion = Sim.SimInfo.Version, ConfigHash = server.Services.GetRequiredService<Game.Server.Configs.ServerConfig>().LiveHash.ToString() });
        var done = await arena.FinishArena(ArenaPlay.ToTheEnd(fight, ("", TestConfig.QuietFolder)));
        Assert.Equal(ArenaResult.Won, done.Result);
        Assert.Equal(4L, await PostgresFixture.ScalarAsync<long>(server.Database, "SELECT amount FROM wallet WHERE player_id = @me AND item = 'arena_medal'", ("me", player.Id)));
    }
}
