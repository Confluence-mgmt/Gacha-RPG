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

    private async Task StandsAsync() => await _never.Task;

    private async Task WhenSaidAsync(string file, Task stands)
    {
        var said = SaidAsync(file);
        await await Task.WhenAny(stands, said);
        _never.SetResult();
        await stands;
    }

    private static async Task SaidAsync(string file)
    {
        for (var i = 0; i < 1000 && !(File.Exists(file) && (await File.ReadAllTextAsync(file)).Contains(nameof(StandsAsync), StringComparison.Ordinal)); i++) await Task.Delay(20);
    }
}
