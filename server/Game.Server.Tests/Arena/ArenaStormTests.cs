using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Arena;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>Much at the same moment, on two servers.</summary>
[Collection(Alone.Name)]
public sealed class ArenaStormTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static ArenaTerms Endless { get; } = ArenaServer.Terms with { Rules = ArenaServer.Rules with { MostLostDefenses = 1_000_000, LowestRating = 0 } };

    /// <summary>
    /// Everybody fights everybody, and the ends come crosswise: two who fight each other finish together, while the job ends what
    /// nobody finishes. No call may fail, and each rating is the sum of all fights of both sides.
    /// Teams that are the same win about one fight in seven, by the dice of the server: that no win comes at all happens about once
    /// in six hundred runs. So the last player defends with u_three, who falls at the first hit, whatever the dice say.
    /// </summary>
    [Fact]
    public async Task FightsCrosswise()
    {
        const int players = 6, rounds = 12, weak = players - 1;
        await using var arena = await ArenaServer.StartAsync(postgres, Endless);
        var all = new List<ArenaPhone>();
        for (var i = 0; i < players; i++)
        {
            var phone = await arena.NewMasterAsync(1_300, Defends(i));
            all.Add(i % 2 == 0 ? phone : phone.On(arena.Second));
            await phone.SetAsync("tries = 1000");
        }
        var played = new ConcurrentBag<(bool Alone, bool AgainstWeak, bool Won, ArenaResult Result)>();
        for (var round = 0; round < rounds; round++)
        {
            // Pairs that attack each other, others in each round.
            var turn = (round % (players - 1)) + 1;
            var fights = await Task.WhenAll(all.Select(async (me, i) =>
            {
                var (alone, rival) = (round % 3 == 0, Against(i, turn));
                var fight = await me.StartAsync(await me.OfferAsync(all[rival]), alone ? ["u_three"] : []);
                return (me, Alone: alone, AgainstWeak: rival == weak, Sent: ArenaPlay.ToTheEnd(fight), Quits: round % 4 == 3 && i % 3 == 0);
            }));
            var ends = fights.Where(one => !one.Quits).SelectMany(one => new[] { one.me, one.me.On(one.me == all[0] ? arena.Second : arena.Server) }.Select(async phone =>
            {
                try
                {
                    Add((await phone.FinishAsync(one.Sent)).Result); // twice, with one request id
                }
                catch (RpcException e) when (e.Status.Detail == ErrorCodes.TryAgain)
                {
                    Add((await phone.FinishAsync(one.Sent)).Result);
                }

                void Add(ArenaResult result) => played.Add((one.Alone, one.AgainstWeak, one.Sent.Won, result));
            })).ToList();
            // Meanwhile others save a new team.
            ends.AddRange(all.Select(async (phone, i) => await phone.DefendAsync(Defends(i))));
            await Task.WhenAll(ends);
            if (fights.Any(one => one.Quits))
            {
                arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.FightMs);
                await Task.WhenAll([arena.Job().RunOnceAsync(default), arena.Job(arena.Second).RunOnceAsync(default), .. all.Select(phone => phone.OpenAsync())]);
            }
        }

        var results = played.Select(one => one.Result).ToArray();
        Assert.DoesNotContain(ArenaResult.Differs, results);
        Assert.Contains(ArenaResult.Won, results);
        Assert.Contains(ArenaResult.Lost, results);
        // Each of the two answers says what the phone saw. The fights that no dice can turn are there, and came out as they must.
        Assert.All(played, one => Assert.Equal(one.Won ? ArenaResult.Won : ArenaResult.Lost, one.Result));
        var (sureWins, sureLosses) = (played.Where(one => !one.Alone && one.AgainstWeak).ToArray(), played.Where(one => one.Alone && !one.AgainstWeak).ToArray());
        Assert.Equal((8, 38), (sureWins.Length, sureLosses.Length));
        Assert.All(sureWins, one => Assert.Equal(ArenaResult.Won, one.Result));
        Assert.All(sureLosses, one => Assert.Equal(ArenaResult.Lost, one.Result));
        Assert.Equal(players * rounds, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_fights WHERE ended_at IS NOT NULL"));
        Assert.True(await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_fights WHERE rating_moved <> 0") > players * rounds / 2);
        Assert.Equal("", await ScalarAsync<string>(arena.Database,
            """
            SELECT coalesce(string_agg(player_id || ': ' || rating || ' and not ' || wanted, ', '), '') FROM (
                SELECT p.player_id, p.rating, 1300 + (SELECT coalesce(sum(rating_moved), 0) FROM arena_fights f WHERE f.player_id = p.player_id)
                    - (SELECT coalesce(sum(rating_moved), 0) FROM arena_fights f WHERE f.rival_id = p.player_id) AS wanted FROM arena_players p) AS sums
            WHERE rating <> wanted
            """));
        Assert.Equal(players, await ScalarAsync<long>(arena.Database, $"SELECT count(*) FROM arena_players WHERE season_fights = {rounds + 1}"));
        Assert.Empty(arena.Faults);

        static string[] Defends(int player) => player == weak ? ["u_three"] : ["u_ace", "u_mate"];

        // In a round nobody has himself, and everybody one of the others.
        static int Against(int me, int turn) => (me ^ turn) < players ? me ^ turn : (me + turn) % players;
    }

    /// <summary>The season turns while everybody fights, opens and asks for lists, and two servers run the job again and again.</summary>
    [Fact]
    public async Task PlayersComeWhileTheSeasonTurns()
    {
        await using var arena = await ArenaServer.StartAsync(postgres, Endless);
        var all = new List<ArenaPhone>();
        for (var i = 0; i < 8; i++)
        {
            var phone = i % 2 == 0 ? await arena.NewMasterAsync(1_300 + (i * 10)) : await arena.NewAsync();
            if (i % 2 == 1) await phone.SetAsync("season_fights = 1, season_wins = 1");
            all.Add(i % 4 < 2 ? phone : phone.On(arena.Second));
        }
        // Two fights are still open when the season ends.
        arena.Now = ArenaSamples.T("2026-04-01 20:46");
        foreach (var i in new[] { 0, 4 }) await all[i].StartAsync(await all[i].OfferAsync(all[2]));
        arena.Now = ArenaSamples.T("2026-04-01 21:00");

        var codes = new ConcurrentBag<string>();
        var stop = false;
        var play = all.Select(async phone =>
        {
            while (!stop)
            {
                foreach (var call in new Func<Task>[] { phone.OpenAsync, phone.FindAsync, async () => await phone.StartAsync(await phone.OfferHouseAsync("soft")) })
                {
                    try { await call(); }
                    catch (RpcException e) { codes.Add(e.Status.Detail); }
                }
            }
        }).ToArray();
        for (var i = 0; i < 8; i++)
        {
            await Task.WhenAll(arena.Job().RunOnceAsync(default), arena.Job(arena.Second).RunOnceAsync(default));
            arena.Now += TimeSpan.FromSeconds(100);
        }
        stop = true;
        await Task.WhenAll(play);

        Assert.Subset(new HashSet<string> { ArenaErrorCodes.SeasonTurns, ArenaErrorCodes.ListStillGood, ArenaErrorCodes.FightOpen, ArenaErrorCodes.NoTries, ArenaErrorCodes.NotOffered }, codes.ToHashSet());
        Assert.Contains(ArenaErrorCodes.SeasonTurns, codes);
        const int season = (2026 * 12) + 2;
        Assert.Equal((8L, 8L, 4L), (
            await ScalarAsync<long>(arena.Database, $"SELECT count(*) FROM arena_paid WHERE season = {season}"),
            await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM mail WHERE reason = 'Arena.Season'"),
            await ScalarAsync<long>(arena.Database, $"SELECT count(*) FROM arena_tables WHERE season = {season}")));
        Assert.Equal(8, await ScalarAsync<long>(arena.Database, $"SELECT count(*) FROM arena_players WHERE season = {season + 1}"));
        // The table is the one after the two lost fights, and nothing moved it since.
        Assert.Equal(0, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid p JOIN arena_tables t USING (season, player_id) WHERE (p.rating, p.place) <> (t.rating, t.place)"));
        Assert.Equal(1_300 + 1_320 + 1_340 + 1_360, await ScalarAsync<long>(arena.Database, "SELECT sum(rating) FROM arena_tables"));
        Assert.Empty(arena.Faults);
    }
}
