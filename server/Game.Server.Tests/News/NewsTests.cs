using Game.Config.Validator;
using Game.Contracts;
using Game.Server.Tests.Daily;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests.News;

[Collection(ServerTests.Name)]
public sealed class NewsTests(PostgresFixture postgres)
{
    private const string Rows = """
        { "news": [
          { "id": "old", "kind": "new", "startsAt": "2026-12-01T04:00:00Z", "endsAt": "2027-02-01T04:00:00Z", "title": "Old", "text": "Still there.", "picture": "skies" },
          { "id": "event", "kind": "event", "startsAt": "2027-01-04T04:00:00Z", "endsAt": "2027-01-18T04:00:00Z", "title": "For {name:item.gold}", "text": "One.\nTwo.", "picture": "siege", "place": "exploring" }
        ] }
        """;

    /// <summary>Done when 1: what stands in the file reaches the phone, from its first moment to its last. Another file, and there are other news: no new app.</summary>
    [Fact]
    public async Task FromTheConfig()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), TestConfig.With(("news", Rows)));
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        var clock = server.Services.GetRequiredService<DailyKnobs>();
        var (start, end) = (At("2027-01-04T04:00:00Z"), At("2027-01-18T04:00:00Z"));
        var tick = TimeSpan.FromMilliseconds(1);
        foreach (var (now, there) in new (DateTimeOffset, string[])[]
        {
            (At("2026-12-01T04:00:00Z") - tick, []), (start - tick, ["old"]), (start, ["event", "old"]), (end - tick, ["event", "old"]), (end, ["old"]), (At("2027-02-01T04:00:00Z"), []),
        })
        {
            clock.Now = now;
            var reply = await phone.Service<INewsService>().GetNews();
            Assert.Equal(now.ToUnixTimeMilliseconds(), reply.NowMs);
            Assert.Equal(there, reply.News.Select(one => one.Id));
        }

        clock.Now = start;
        var news = (await phone.Service<INewsService>().GetNews()).News[0];
        Assert.Equal(("event", "For {name:item.gold}", "One.\nTwo.", "siege", "exploring"), (news.Kind, news.Title, news.Text, news.Picture, news.Place));
        Assert.Equal((start.ToUnixTimeMilliseconds(), end.ToUnixTimeMilliseconds()), (news.StartsAtMs, news.EndsAtMs));
        Assert.Null((await phone.Service<INewsService>().GetNews()).News[1].Place);

        await using var later = await TestServer.StartAsync(server.Database, TestConfig.With(("news", """{ "news": [] }""")));
        using var again = later.Connect((await later.NewPlayerAsync()).Token);
        Assert.Empty((await again.Service<INewsService>().GetNews()).News);
    }

    /// <summary>A server does not start with news that could lead a player out of the game.</summary>
    [Fact]
    public async Task ALinkNeverGoesLive()
    {
        var database = await postgres.NewDatabaseAsync();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, TestConfig.With(("news", Rows.Replace("Still there.", "See https://example.com", StringComparison.Ordinal)))));
        Assert.Contains("news", e.Message);
        Assert.Contains("old", e.Message);
    }

    /// <summary>A version from before the file stays readable, for its battles.</summary>
    [Fact]
    public void AnOldVersionHasNone() => Assert.Empty(Game.Config.ConfigLoader.Load(TestConfig.Shipped.With("news", null)).Tables.NewsItemTable.All);

    private static DateTimeOffset At(string moment) => Game.Config.Moment.Read(moment);
}
