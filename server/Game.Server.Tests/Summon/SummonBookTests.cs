using Game.Contracts;
using Game.Server.Summon;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Summon.HeroSamples;
using static Game.Server.Tests.Summon.SummonContent;

namespace Game.Server.Tests.Summon;

/// <summary>T-144: who pulled before the banner had one hero.</summary>
[Collection(ServerTests.Name)]
public sealed class SummonBookTests(PostgresFixture postgres)
{
    /// <summary>
    /// Rows as the server wrote them when the best of a limited banner was "Ascended" and half of it somebody else: on the 60th
    /// pull another one came, the next was promised, and 65 more are counted since.
    /// </summary>
    [Fact]
    public async Task OldCounters()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Setting(Files()));
        server.Knobs().Terms[Id] = new(Hours(-1), Hours(24), null);
        var (player, phone) = await server.PlayerAsync(1000);
        using var _1 = phone;
        await ExecuteAsync(server.Database,
            """
            INSERT INTO pulls (player_id, id, request_id, place, banner, banner_version, kind, carry_group, since_best, featured_sure, pulls_before, result, tier, featured, created_at)
            SELECT @me, n, gen_random_uuid(), 1, 'ba_limited_00', 'old', 0, 'limited_units', CASE WHEN n <= 60 THEN n - 1 ELSE n - 61 END, n > 60, n - 1,
                CASE n WHEN 60 THEN 'ub' ELSE 'u4' END, CASE n WHEN 60 THEN 4 ELSE 1 END, false, now() FROM generate_series(1, 125) n;
            INSERT INTO summon_counters VALUES (@me, 0, 'limited_units', 65, true, 125)
            """, ("me", player.Id));

        var info = (await phone.PageAsync(Id)).Info;
        Assert.Equal("since 65, sure True, pulls 125", Show(info.Counters)); // nothing of it is lost
        Assert.Equal((66, 90, true), (info.Next.Pull, info.SureAt, info.Next.FeaturedSure));
        var history = (await phone.PullsAsync(61)).Pulls;
        Assert.Equal(("ub", SummonTier.Ascended, 60L), (history[0].Result.Id, history[0].Result.Tier, history[0].Pull));

        // The 65 count towards the hero: 25 more at the worst, and it is nobody else. The promise is kept with it.
        server.Knobs().Dice = SummonSamples.Unlucky;
        for (var i = 0; i < 2; i++) await phone.PullAsync(Id, multi: true);
        for (var i = 0; i < 2; i++) await phone.PullAsync(Id);
        info = (await phone.PageAsync(Id)).Info;
        Assert.Equal(("since 89, sure True, pulls 149", true), (Show(info.Counters), info.Next.Sure));
        Assert.Equal("uw Star5!", Show((await phone.PullAsync(Id)).Pulls));
        Assert.Equal("since 0, sure False, pulls 150", Show((await phone.PageAsync(Id)).Info.Counters));
        Assert.Equal((90L, true, SummonTier.Star5), (await phone.PullsAsync()).Pulls[0] is var last ? (last.Pull, last.FeaturedSure, last.Result.Tier) : default);

        // Another 5-star hero does not use the count up.
        server.Knobs().Dice = SummonSamples.InTurn(100, 0, 0);
        Assert.Equal("u5 Star5", Show((await phone.PullAsync(Id)).Pulls));
        Assert.Equal("since 1, sure False, pulls 151", Show((await phone.PageAsync(Id)).Info.Counters));
    }
}
