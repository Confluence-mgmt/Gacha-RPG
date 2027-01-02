using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests;

public sealed class StoodWatchTests
{
    private readonly TaskCompletionSource _never = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The test stands at its second await, two calls deep: the watch names the test, both calls and their awaits.</summary>
    [Fact]
    public async Task ItSaysWhereATestStands()
    {
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            using (new StoodWatch(file, TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(500)))
            {
                await Task.Yield();
                await WhenSaidAsync(file, StandsAsync());
            }

            var said = await File.ReadAllTextAsync(file);
            Assert.Contains($"{nameof(StoodWatchTests)}.<{nameof(ItSaysWhereATestStands)}>", said, StringComparison.Ordinal);
            Assert.Contains($"<{nameof(WhenSaidAsync)}>", said, StringComparison.Ordinal);
            Assert.Contains($"<{nameof(StandsAsync)}>", said, StringComparison.Ordinal);
            Assert.DoesNotContain("could not look", said, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>A request that came and has no answer: it says so, and what the network code of both sides waits for. One that has its answer is only among the last ones.</summary>
    [Fact]
    public async Task ItSaysWhichRequestsAServerStillHas()
    {
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await using (var server = await ServerAsync())
            await using (var busy = await ServerAsync())
            {
                using var phone = new HttpClient { BaseAddress = new(server.Urls.Single()) };
                using var others = new HttpClient { BaseAddress = new(busy.Urls.Single()) };
                using (new StoodWatch(file, TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(500))) // ended before it is read, so that no report is half written
                {
                    await phone.GetStringAsync("/quick");
                    for (var i = 0; i < 30; i++) await others.GetStringAsync("/beside"); // other tests run at the same time, each with its server
                    await WhenSaidAsync(file, phone.GetStringAsync("/stands"), "/stands");
                }
            }

            var said = await File.ReadAllTextAsync(file);
            // On a slow machine it speaks before the request is there too. What counts is the first report that has it.
            var open = said.LastIndexOf("have no end yet", said.IndexOf("/stands", StringComparison.Ordinal), StringComparison.Ordinal);
            var (last, network) = (said.IndexOf("The last ones", open, StringComparison.Ordinal), said.IndexOf("of the network code", open, StringComparison.Ordinal));
            Assert.Contains("/stands", said[open..last], StringComparison.Ordinal);
            Assert.DoesNotContain("/quick", said[open..last], StringComparison.Ordinal);
            Assert.Contains("/quick", said[last..network], StringComparison.Ordinal);
            Assert.Contains("System.Net.Http.", said[network..], StringComparison.Ordinal);
            Assert.Contains("Microsoft.AspNetCore.Server.Kestrel.", said[network..], StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task ItIsQuietAboutWhatIsQuick()
    {
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        using (new StoodWatch(file, TimeSpan.FromMilliseconds(20), TimeSpan.FromMinutes(1))) await Task.Delay(300);
        Assert.False(File.Exists(file));
    }

    /// <summary>The guard of scripts/check.d/lib.sh ends the run after five minutes. By then it must be there twice.</summary>
    [Fact]
    public void ItSpeaksBeforeTheGuardEndsTheRun() => Assert.InRange(2 * (StoodWatch.TooLong + StoodWatch.Every), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(4.5));

    private async Task<WebApplication> ServerAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = Path.GetTempPath() }); // not with the settings of the game server
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var server = builder.Build();
        server.MapGet("/quick", () => "");
        server.MapGet("/beside", () => "");
        server.MapGet("/stands", async () => await _never.Task);
        await server.StartAsync();
        return server;
    }

    private async Task StandsAsync() => await _never.Task;

    private async Task WhenSaidAsync(string file, Task stands, string what = nameof(StandsAsync))
    {
        var said = SaidAsync(file, what);
        await await Task.WhenAny(stands, said);
        _never.SetResult();
        await stands;
    }

    private static async Task SaidAsync(string file, string what)
    {
        for (var i = 0; i < 1000 && !(File.Exists(file) && (await File.ReadAllTextAsync(file)).Contains(what, StringComparison.Ordinal)); i++) await Task.Delay(20);
    }
}
