using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Tests.Limits;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static Game.Server.Tests.Data.Waits;

namespace Game.Server.Tests.Data;

/// <summary>What a server with a wrong clock says, and when it may say so. That it changes nothing: ChangeHandlerTests.WrongClockChangesNothing.</summary>
[Collection(ServerTests.Name)]
public sealed partial class ClockTests(PostgresFixture postgres)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    [Fact]
    public async Task OneLineAMinute()
    {
        var world = await World.StartAsync(postgres);
        world.Clock.Off = TimeSpan.FromHours(1);

        await RefusedAsync(5);
        Assert.Equal([1], Counts()); // the alarm does not wait for a minute
        world.Clock.Pass(Minute - TimeSpan.FromSeconds(1));
        Assert.Equal([1], Counts());
        world.Clock.Pass(TimeSpan.FromSeconds(1));
        Assert.Equal([1, 4], Counts());
        await RefusedAsync(2);
        Assert.Equal([1, 4], Counts());

        // The clock is right again. What was refused is still said, and then nothing more.
        world.Clock.Off = TimeSpan.Zero;
        Assert.Equal(12, (await world.Phone.Service<IStepService>().TwoSteps(new())).Rank);
        world.Clock.Pass(Minute);
        Assert.Equal([1, 4, 2], Counts());
        for (var i = 0; i < 5; i++) world.Clock.Pass(Minute);
        Assert.Equal([1, 4, 2], Counts());

        // Wrong once more, and the server stops before the minute is over.
        world.Clock.Off = -TimeSpan.FromHours(1);
        await RefusedAsync(4);
        Assert.Equal([1, 4, 2, 1], Counts());
        await world.DisposeAsync();
        Assert.Equal([1, 4, 2, 1, 3], Counts());

        int[] Counts() => [.. world.Log.Lines.Select(line => Line().Match(line)).Where(line => line.Success).Select(line => int.Parse(line.Groups[1].Value))];

        Task RefusedAsync(int calls) => Task.WhenAll(Enumerable.Range(0, calls).Select(_ =>
            Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, async () => await world.Phone.Service<IStepService>().TwoSteps(new()))));
    }

    /// <summary>The longest change that can be set is over before an answer is so late that it could look like a wrong clock.</summary>
    [Fact]
    public async Task LeastLimit()
    {
        const int longest = 25, least = 30;
        var database = await postgres.NewDatabaseAsync();
        foreach (var (name, value) in new[] { ("MostSecondsApart", least - 1), ("MostSecondsApart", 1), ("MostChangeSeconds", longest + 1), ("MostChangeSeconds", 0) })
        {
            var refused = await Assert.ThrowsAsync<OptionsValidationException>(() => TestServer.StartAsync(database, ($"Game:{name}", $"{value}")));
            Assert.Contains(name, refused.Message);
        }
        await using var server = await TestServer.StartAsync(database, ("Game:MostSecondsApart", $"{least}"), ("Game:MostChangeSeconds", $"{longest}"));
        Assert.Equal(least, server.Services.GetRequiredService<IOptions<ChangeSettings>>().Value.MostSecondsApart);
    }

    /// <summary>
    /// The worst case: the server is so busy that it reads the time of the database long after it came, and even its own
    /// deadline has not told it yet. The app tries again, but nobody is woken for the clock.
    /// </summary>
    [Theory]
    [InlineData(24, false)] // late, but the change goes on: within the limit
    [InlineData(40, true)]
    public async Task ALateAnswerIsNoWrongClock(int seconds, bool tooLate)
    {
        await using var world = await World.StartAsync(postgres, "-c lock_timeout=60s -c statement_timeout=60s", settings: [("Game:MostSecondsApart", "30"), ("Game:MostChangeSeconds", "25")]);
        var hold = await world.HoldAsync("SELECT 1 FROM players FOR UPDATE");
        var call = new Call(world, new());
        await UntilAsync(async () => await world.WaitingAsync() == 1, "it waits for the answer");
        world.Clock.Late = TimeSpan.FromSeconds(seconds);
        await hold.DisposeAsync();

        if (tooLate) await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => call.Answer);
        else Assert.Equal(12, (await call.Answer).Rank);
        Assert.DoesNotContain(world.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
    }

    [GeneratedRegex("^Critical The clock of this server .*: ([0-9]+) $")]
    private static partial Regex Line();
}
