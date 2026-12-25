using System.Diagnostics;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Hosting;
using Game.Sim;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace Game.Server.Tests.Battles;

/// <summary>Nobody can hold up the server with replays.</summary>
public sealed class ReplayTests(ITestOutputHelper output)
{
    private static readonly BattleInfo Info = new()
    {
        Stage = "st_rats",
        Seed = 0xFEDC_BA98_7654_3210,
        Units = [new() { Unit = "u_ace", MaxHealth = 9_000, Attack = 3_000, Defense = 500, Items = [null, "eq_shield", null] }, new() { Unit = "u_mate", MaxHealth = 7_000, Attack = 2_000, Defense = 300, UnitSlot = 1 }],
    };

    [Fact]
    public async Task OnlySoManyAtOnce()
    {
        using var room = Room(new() { ReplaysAtOnce = 2, ReplaysWaiting = 1 });
        using var go = new ManualResetEventSlim();
        var (running, most) = (0, 0);
        int Work(CancellationToken stop)
        {
            Assert.False(Thread.CurrentThread.IsThreadPoolThread); // or a few slow ones would keep the calls waiting
            InterlockedMax(ref most, Interlocked.Increment(ref running));
            go.Wait(stop);
            return Interlocked.Decrement(ref running);
        }

        var three = Enumerable.Range(0, 3).Select(_ => room.RunAsync(Work, default)).ToArray();
        await BusyAsync(() => room.RunAsync(Work, default)); // two run and one waits: the fourth is told at once
        go.Set();
        await Task.WhenAll(three);

        Assert.Equal(2, most);
        Assert.Equal(5, await room.RunAsync(_ => 5, default)); // and there is room again
    }

    [Fact]
    public async Task NobodyWaitsForEver()
    {
        using var room = Room(new() { ReplaysAtOnce = 1, ReplaysWaiting = 5, ReplayWaitSeconds = 1, ReplaySeconds = 30 });
        using var go = new ManualResetEventSlim();
        var slow = room.RunAsync(stop => { go.Wait(stop); return 1; }, default);
        await BusyAsync(() => room.RunAsync(_ => 2, default));
        go.Set();
        Assert.Equal(1, await slow);
    }

    [Fact]
    public async Task AReplayThatTakesTooLongIsEnded()
    {
        using var room = Room(new() { ReplaysAtOnce = 1, ReplaySeconds = 1 });
        var config = BattleSamples.Load(BattleSamples.Content);
        var (played, clock) = (0, Stopwatch.StartNew());
        await BusyAsync(() => room.RunAsync(stop =>
        {
            while (true)
            {
                Replay.Run(Replay.Begin(config, Info.Stage, Info.Units, Info.Seed), [], 100_000, stop);
                played++;
            }
#pragma warning disable CS0162 // the compiler wants to know what it would return
            return 0;
#pragma warning restore CS0162
        }, default));
        Assert.True(played > 0);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0.9, 10); // asked for one, the rest is for a machine that is busy
        Assert.Equal(3, await room.RunAsync(_ => 3, default)); // its place is free
    }

    [Fact]
    public async Task OnePlayerHasOnePlace()
    {
        using var room = Room(new());
        var (me, other) = (Guid.NewGuid(), Guid.NewGuid());
        var first = await room.ForPlayerAsync(me, default);
        var waiting = Enumerable.Range(0, 4).Select(_ => room.ForPlayerAsync(me, default).AsTask()).ToArray();
        var refused = await Assert.ThrowsAsync<RefusedException>(async () => await room.ForPlayerAsync(me, default));
        Assert.Equal((StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests), (refused.Status, refused.Message));
        Assert.All(waiting, one => Assert.False(one.IsCompleted));
        (await room.ForPlayerAsync(other, default)).Dispose(); // others are not held up

        first.Dispose();
        foreach (var one in waiting) (await one).Dispose();
    }

    /// <summary>It stops at the tick the phone named, however long the battle would go on.</summary>
    [Fact]
    public void StopsAtTheLastTickAsked()
    {
        var replayed = Replay.Run(Replay.Begin(BattleSamples.Load(BattleSamples.Content), Info.Stage, Info.Units, Info.Seed), [new(31, 0, 0, InputAction.Skill)], 30, default);
        Assert.Equal((BattleOutcome.Running, 30, 0), (replayed.Outcome, replayed.Ticks, replayed.Taps));
    }

    /// <summary>IBattleService tells the app so. If it changes in the sim, every app that leaves them out gets "differs".</summary>
    [Fact]
    public void RefusedTapsMayBeLeftOut()
    {
        var config = BattleSamples.Load(BattleSamples.Content);
        var played = Info.Play();
        BattleInput[] inputs = [.. played.Taps.Select(tap => Replay.ToSim(tap, 0))];
        var battle = Replay.Begin(config, Info.Stage, Info.Units, Info.Seed);
        var taken = new List<BattleInput>();
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            BattleInput[] now = [.. inputs.Where(input => input.Tick == battle.State.Tick + 1)];
            battle.Step(now);
            var refused = Enumerable.Range(0, battle.Events.Count).Select(i => battle.Events[i]).Where(one => one.Type == BattleEventType.InputRejected).Select(one => (one.Source, (int)one.Amount)).ToList();
            taken.AddRange(now.Where(input => !refused.Contains((input.UnitSlot, (int)input.Action))));
        }
        Assert.InRange(taken.Count, 1, inputs.Length - 1);
        var replayed = Replay.Run(Replay.Begin(config, Info.Stage, Info.Units, Info.Seed), [.. taken], played.Ticks, default);
        Assert.Equal((played.Won, played.Ticks, played.EndHash), (replayed.Outcome == BattleOutcome.Victory, replayed.Ticks, replayed.Hash));
    }

    /// <summary>Writes down how many replays one core does in a second. README.md has the numbers.</summary>
    [Theory]
    [InlineData("st_rats", 1)]
    [InlineData("st_giant", 100_000)] // nobody can fall, so it goes on until the time is over
    public void ReplaysInASecond(string stage, int health)
    {
        var config = BattleSamples.Load(BattleSamples.Content);
        BattleInfo info = new() { Stage = stage, Seed = Info.Seed, Units = [.. Info.Units.Select(unit => new BattleUnit { Unit = unit.Unit, MaxHealth = unit.MaxHealth * health, Attack = unit.Attack, Defense = unit.Defense, Items = unit.Items, UnitSlot = unit.UnitSlot })] };
        var played = info.Play();
        BattleInput[] inputs = [.. played.Taps.Select(tap => Replay.ToSim(tap, 0))];
        var (clock, count) = (Stopwatch.StartNew(), 0);
        while (clock.ElapsedMilliseconds < 1_500)
        {
            var replayed = Replay.Run(Replay.Begin(config, info.Stage, info.Units, info.Seed), inputs, played.Ticks, default);
            Assert.Equal((played.Ticks, played.EndHash, played.Taps.Length), (replayed.Ticks, replayed.Hash, replayed.Taps));
            count++;
        }
        output.WriteLine($"{count / clock.Elapsed.TotalSeconds:F1} replays a second of a battle of {played.Ticks} ticks, {played.Taps.Length} taps, won {played.Won}");
    }

    /// <summary>The tests of the calls get a seed from the server, so the sample battle has to be won with any.</summary>
    [Fact]
    public void TheSampleBattleIsWonWithEverySeed()
    {
        for (var seed = 1UL; seed <= 200; seed++)
        {
            BattleInfo info = new() { Stage = Info.Stage, Seed = seed * 0x9E37_79B9_7F4A, Units = [new() { Unit = "u_ace", MaxHealth = 9_700, Attack = 3_011, Defense = 473, Items = [null, "eq_shield", null] }, new() { Unit = "u_mate", MaxHealth = 7_500, Attack = 2_400, Defense = 300, UnitSlot = 1 }] };
            var played = info.Play();
            Assert.True(played.Won && played.Taps.Any(tap => tap.Tick > 20 && tap.Action == (int)InputAction.Skill), $"seed {info.Seed}: tick {played.Ticks}");
        }
    }

    private static ReplayRoom Room(BattleSettings settings) => new(Options.Create(settings), NullLogger<ReplayRoom>.Instance);

    private static async Task BusyAsync(Func<Task> call)
    {
        var refused = await Assert.ThrowsAsync<RefusedException>(call);
        Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain), (refused.Status, refused.Message));
    }

    private static void InterlockedMax(ref int target, int value)
    {
        for (var seen = target; seen < value; seen = target) Interlocked.CompareExchange(ref target, value, seen);
    }
}
