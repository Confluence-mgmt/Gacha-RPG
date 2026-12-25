using System.Diagnostics;
using Game.Server.Matching;
using Xunit.Abstractions;
using static Game.Server.Tests.Matching.MatchSamples;

namespace Game.Server.Tests.Matching;

/// <summary>
/// 5,000 people wait. The round runs every second beside the fights. The limit here is wide, because other tests run at the same
/// time: it finds a search that has become much slower, not a slow machine. The real times are in the output.
/// </summary>
public sealed class MatchSpeedTests(ITestOutputHelper output)
{
    private const int People = 5_000;

    [Theory]
    [InlineData("alike")]
    [InlineData("nobody fits")]
    [InlineData("three of each")]
    [InlineData("three camps")]
    [InlineData("one said yes")]
    public void FiveThousand(string crowd)
    {
        var chance = new Random(1);
        // With a range of 0 nobody fits whose power is another one, and everybody is compared with everybody.
        var maker = crowd is "alike" or "three camps" ? Spec : Maker(Rules with { Steps = [new(0, 0, 50)] });
        var queue = MatchQueue.Empty;
        for (var i = 0; i < People; i++) queue = queue.With(maker, Make(i, chance), i * 12);
        if (crowd == "one said yes")
        {
            queue = queue.Look(maker, 60_000).Queue;
            Assert.Equal(People, queue.Waiting.Count);
            queue = queue.Say(maker, 0, true);
        }

        maker.Round(queue, After(60_000), chance.Next); // the first run compiles
        var best = TimeSpan.MaxValue;
        MatchRound round = null!;
        for (var i = 0; i < 5; i++)
        {
            var from = Stopwatch.GetTimestamp();
            round = maker.Round(queue, After(60_000), chance.Next);
            var took = Stopwatch.GetElapsedTime(from);
            if (took < best) best = took;
        }
        output.WriteLine($"{crowd}: {best.TotalMilliseconds:0.0} ms, {round.Starts.Count} groups, {round.Queue.Waiting.Count} wait on");
        Assert.InRange(best.TotalMilliseconds, 0, 700);
        if (crowd == "alike") Assert.InRange(round.Queue.Waiting.Count, 0, 100);

        Seeker Make(int i, Random chance) => crowd switch
        {
            "alike" => Who(i, 800 + chance.Next(400), chance.Next(People), chance.Next(People))
                .From(("eu", 10 + chance.Next(200)), ("us", 10 + chance.Next(200)), ("asia", 10 + chance.Next(200))),
            // Each camp has blocked itself, so three find each other, and the fourth never.
            "three camps" => Who(i) with { Blocked = [.. Enumerable.Range(0, People).Where(j => j % 3 == i % 3 && j != i && j < 1_500).Select(j => (long)j)] },
            "three of each" => Who(i, 1_000 + i / 3),
            _ => Who(i, 1_000 + i).From(("eu", 10), ("us", 10), ("asia", 10)),
        };
    }
}
