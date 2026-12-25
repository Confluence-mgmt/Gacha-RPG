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
[Collection(Alone.Name)]
public sealed class ReplayTests(ITestOutputHelper output)
{
    private static readonly BattleInfo Info = new()
    {
        Stage = "st_rats",
        Seed = 0xFEDC_BA98_7654_3210,
        Units = [new() { Unit = "u_ace", Tier = 2, MaxHealth = 9_000, Attack = 3_000, Defense = 500, Items = [null, "eq_shield", null] }, new() { Unit = "u_mate", Tier = 2, MaxHealth = 7_000, Attack = 2_000, Defense = 300, UnitSlot = 1 }],
    };

    [Fact]
    public async Task OnlySoManyAtOnce()
    {
        using var room = Room(new() { ReplaysAtOnce = 2, ReplaysWaiting = 1 });
        using var go = new ManualResetEventSlim();
        var (running, most) = (0, 0);
        string Work(CancellationToken stop)
        {
            Assert.False(Thread.CurrentThread.IsThreadPoolThread); // or a few slow ones would keep the calls waiting
            InterlockedMax(ref most, Interlocked.Increment(ref running));
            go.Wait(stop);
            return "" + Interlocked.Decrement(ref running);
        }

        var three = Enumerable.Range(0, 3).Select(_ => room.RunAsync(Work, default)).ToArray();
        await BusyAsync(() => room.RunAsync(Work, default)); // two run and one waits: the fourth is told at once
        while (Volatile.Read(ref running) < 2) await Task.Delay(5); // a thread may need a moment to begin
        go.Set();
        await Task.WhenAll(three);

        Assert.Equal(2, most);
        Assert.Equal("5", await room.RunAsync(_ => "5", default)); // and there is room again
    }

    [Fact]
    public async Task NobodyWaitsForEver()
    {
        using var room = Room(new() { ReplaysAtOnce = 1, ReplaysWaiting = 5, ReplayWaitSeconds = 1, ReplaySeconds = 30 });
        using var go = new ManualResetEventSlim();
        var slow = room.RunAsync(stop => { go.Wait(stop); return "1"; }, default);
        await BusyAsync(() => room.RunAsync(_ => "2", default));
        go.Set();
        Assert.Equal("1", await slow);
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
                Replay.Run(Replay.Begin(config, Info.Stage, Info.Units, Info.Seed).Create(), [], 100_000, stop);
                played++;
            }
#pragma warning disable CS0162 // the compiler wants to know what it would return
            return "";
#pragma warning restore CS0162
        }, default));
        Assert.True(played > 0);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0.9, 10); // asked for one, the rest is for a machine that is busy
        Assert.Equal("3", await room.RunAsync(_ => "3", default)); // its place is free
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
        var replayed = Replay.Run(Replay.Begin(BattleSamples.Load(BattleSamples.Content), Info.Stage, Info.Units, Info.Seed).Create(), [new(31, 0, 0, InputAction.Skill)], 30, default);
        Assert.Equal((BattleOutcome.Running, 30, 0), (replayed.Outcome, replayed.Ticks, replayed.Taps));
    }

    /// <summary>IBattleService tells the app so. If it changes in the sim, every app that leaves them out gets "differs".</summary>
    [Fact]
    public void RefusedTapsMayBeLeftOut()
    {
        var config = BattleSamples.Load(BattleSamples.Content);
        var played = Info.Play();
        BattleInput[] inputs = [.. played.Taps.Select(tap => Replay.ToSim(tap, 0))];
        var battle = Replay.Begin(config, Info.Stage, Info.Units, Info.Seed).Create();
        var taken = new List<BattleInput>();
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            BattleInput[] now = [.. inputs.Where(input => input.Tick == battle.State.Tick + 1)];
            battle.Step(now);
            var refused = Enumerable.Range(0, battle.Events.Count).Select(i => battle.Events[i]).Where(one => one.Type == BattleEventType.InputRejected).Select(one => (one.Source, (int)one.Amount)).ToList();
            taken.AddRange(now.Where(input => !refused.Contains((input.UnitSlot, (int)input.Action))));
        }
        Assert.InRange(taken.Count, 1, inputs.Length - 1);
        var replayed = Replay.Run(Replay.Begin(config, Info.Stage, Info.Units, Info.Seed).Create(), [.. taken], played.Ticks, default);
        Assert.Equal((played.Won, played.Ticks, played.EndHash), (replayed.Outcome == BattleOutcome.Victory, replayed.Ticks, replayed.Hash));
    }

    /// <summary>The copy that a player has fights, and not the unit as it can become: true_arts comes with awakening.</summary>
    [Fact]
    public void ACopyFightsAtItsOwnTier()
    {
        Assert.Equal(Enum.GetNames<Game.Config.Tier>(), Enum.GetNames<Game.Server.Growth.UnitTier>()); // BattleUnit.Tier is both
        var config = BattleSamples.Load(BattleSamples.Content);
        foreach (var (tier, has) in new[] { (2, false), (3, true) })
        {
            var unit = Replay.Begin(config, Info.Stage, [new() { Unit = "u_ace", Tier = tier, MaxHealth = 9_000, Attack = 3_000, Defense = 500, Items = [null, null, null] }], 1).Setup.Players[0].Unit;
            Assert.Equal(has, unit.ActionIn(ActionSlot.TrueArts) is not null);
        }
    }

    /// <summary>The shield that u_ace wears heals, in the replay of the server as on the phone.</summary>
    [Fact]
    public void AWornItemWorks()
    {
        var played = Info.Play();
        BattleInput[] inputs = [.. played.Taps.Select(tap => Replay.ToSim(tap, 0))];
        var item = Assert.Single(inputs, input => input.Action == InputAction.Equip2 && input.Tick == 95);
        long Healed(BattleInput[] taps)
        {
            var (battle, healed) = (Replay.Begin(BattleSamples.Load(BattleSamples.Content), Info.Stage, Info.Units, Info.Seed).Create(), 0L);
            while (battle.State.Tick < 120)
            {
                battle.Step([.. taps.Where(input => input.Tick == battle.State.Tick + 1)]);
                healed += Enumerable.Range(0, battle.Events.Count).Select(i => battle.Events[i]).Where(one => one.Type == BattleEventType.Healed && one.Source == 0).Sum(one => one.Amount);
            }
            return healed;
        }
        Assert.True(Healed(inputs) > 0);
        Assert.Equal(0, Healed([.. inputs.Where(input => !input.Equals(item))]));
    }

    /// <summary>A unit that was stood up again has fallen all the same, and an enemy is no unit of the player.</summary>
    [Fact]
    public void FallsAreCountedOverTheWholeBattle()
    {
        var config = BattleSamples.Load(BattleSamples.Content);
        Assert.Equal(new[] { 0, 0 }, Run(Info.Stage, setup => setup).Falls); // both rats fell
        Assert.Equal(new[] { 1, 1 }, Run("st_giant", setup => setup).Falls);

        // Its skill stands the other one up, and it lives for ever itself.
        var revive = new EffectConfig { Id = 900, Kind = Sim.EffectKind.Revive, Target = Sim.EffectTarget.OtherAllies, RateBp = 5_000 };
        var replayed = Run("st_giant", setup => setup with
        {
            Players = [setup.Players[0], setup.Players[1] with { Unit = setup.Players[1].Unit with
            {
                MaxHealth = 900_000_000_000,
                Actions = [.. setup.Players[1].Unit.Actions.Select(action => action.Slot == ActionSlot.Skill ? action with { Effects = [revive] } : action)],
            } }],
        });
        Assert.InRange(replayed.Falls[0], 2, 100);
        Assert.Equal(0, replayed.Falls[1]);

        Replayed Run(string stage, Func<BattleSetup, BattleSetup> change)
        {
            var begin = Replay.Begin(config, stage, Info.Units, Info.Seed);
            BattleInput[] taps = [.. Enumerable.Range(1, 5_999).Select(tick => new BattleInput(tick, 0, tick % 2, InputAction.Skill))];
            return Replay.Run((begin with { Setup = change(begin.Setup) }).Create(), taps, 6_000, default);
        }
    }

    /// <summary>Writes down how many replays one core does in a second. README.md has the numbers.</summary>
    [Fact]
    public void ReplaysInASecond()
    {
        Measure("small", BattleSamples.Content, Info);
        var worst = Measure("worst", WorstFight.Content, WorstFight.Info);
        Assert.True(worst.Won);
        Assert.InRange(worst.Ticks, 14_000, 18_000); // or it would measure something else
    }

    private FinishBattleRequest Measure(string name, (string Name, string Value) content, BattleInfo info)
    {
        var config = BattleSamples.Load(content);
        var played = info.Play(content);
        BattleInput[] inputs = [.. played.Taps.Select(tap => Replay.ToSim(tap, 0))];
        var (clock, count) = (Stopwatch.StartNew(), 0);
        while (count < 3 || clock.ElapsedMilliseconds < 1_500)
        {
            var replayed = Replay.Run(Replay.Begin(config, info.Stage, info.Units, info.Seed).Create(), inputs, played.Ticks, default);
            Assert.Equal((played.Ticks, played.EndHash, played.Taps.Length), (replayed.Ticks, replayed.Hash, replayed.Taps));
            count++;
        }
        output.WriteLine($"{name}: {count / clock.Elapsed.TotalSeconds:F1} replays a second, {clock.ElapsedMilliseconds / count} ms each, {played.Ticks} ticks, {played.Taps.Length} taps, won {played.Won}");
        return played;
    }

    /// <summary>The tests of the calls get a seed from the server, so the sample battle has to be won with any.</summary>
    [Fact]
    public void TheSampleBattleIsWonWithEverySeed()
    {
        for (var seed = 1UL; seed <= 200; seed++)
        {
            BattleInfo info = new() { Stage = Info.Stage, Seed = seed * 0x9E37_79B9_7F4A, Units = [new() { Unit = "u_ace", Tier = 2, MaxHealth = 9_700, Attack = 3_011, Defense = 473, Items = [null, "eq_shield", null] }, new() { Unit = "u_mate", Tier = 2, MaxHealth = 7_500, Attack = 2_400, Defense = 300, UnitSlot = 1 }] };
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
