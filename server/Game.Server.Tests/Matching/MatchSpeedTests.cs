using System.Diagnostics;
using Game.Server.Matching;
using Xunit.Abstractions;
using static Game.Server.Tests.Matching.MatchSamples;

namespace Game.Server.Tests.Matching;

/// <summary>
/// 5,000 people wait, and the round runs every second beside the fights. The time is in the output. It is no limit here: on a
/// busy machine it says more about the others. The limit is on the work, which is the same everywhere.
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
        var rules = crowd is "alike" or "three camps" ? Rules : Rules with { Steps = [new(0, 0, 50)] };
        var maker = Maker(rules);
        var queue = MatchQueue.Empty;
        for (var i = 0; i < People; i++) queue = queue.With(maker, Make(i, chance), i * 12);
        if (crowd == "one said yes")
        {
            queue = queue.Look(maker, 60_000).Queue;
            Assert.Equal(People, queue.Waiting.Count);
            queue = queue.Say(maker, 0, true);
        }

        maker.Round(queue, At(60_000), chance.Next); // the first run compiles
        var best = TimeSpan.MaxValue;
        var leastBusy = TimeSpan.MaxValue;
        MatchRound round = null!;
        for (var i = 0; i < 5; i++)
        {
            var busy = Environment.CpuUsage.TotalTime;
            var from = Stopwatch.GetTimestamp();
            round = maker.Round(queue, At(60_000), chance.Next);
            var took = Stopwatch.GetElapsedTime(from);
            if (took < best) best = took;
            busy = Environment.CpuUsage.TotalTime - busy;
            if (busy < leastBusy) leastBusy = busy;
        }
        output.WriteLine($"{crowd}: {best.TotalMilliseconds:0.0} ms ({leastBusy.TotalMilliseconds:0.0} ms of the processor, with what else ran), {round.Starts.Count} groups, {round.Queue.Waiting.Count} wait on");
        // Everybody once against everybody is always done, and cheap. This is what comes on top.
        var open = queue.At(At(60_000));
        var search = new MatchSearch(rules, ["eu", "us", "asia"], [.. open.Waiting.Values.OrderBy(one => one.Number)], open.Clock, chance.Next);
        search.Run([]);
        Assert.InRange(search.LooksTogether, 0, crowd == "three camps" ? 2_200_000 : 100_000);
        // Also with camps the 4,400 people outside them get their raid.
        if (crowd == "alike") Assert.InRange(round.Queue.Waiting.Count, 0, 100);
        if (crowd == "three camps") Assert.InRange(round.Queue.Waiting.Count, 0, 600);

        Seeker Make(int i, Random chance) => crowd switch
        {
            "alike" => Who(i, 800 + chance.Next(400), chance.Next(People), chance.Next(People))
                .From(("eu", 10 + chance.Next(200)), ("us", 10 + chance.Next(200)), ("asia", 10 + chance.Next(200))),
            // The first 600 are three camps, as large as the longest list of blocked players lets them be. Each has blocked itself, so three find each other, and the fourth never.
            "three camps" => Who(i) with { Blocked = [.. Enumerable.Range(0, People).Where(j => j % 3 == i % 3 && j != i && j < 600).Select(j => (long)j)] },
            "three of each" => Who(i, 1_000 + i / 3),
            _ => Who(i, 1_000 + i).From(("eu", 10), ("us", 10), ("asia", 10)),
        };
    }
}
