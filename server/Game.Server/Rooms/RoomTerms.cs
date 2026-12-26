using System.Diagnostics;
using Cysharp.Threading;
using Game.Config;
using Game.Sim;

namespace Game.Server.Rooms;

/// <summary>What /config says about rooms.</summary>
public sealed record RoomTerms
{
    public required RoomRules Rules { get; init; }

    /// <summary>Arts Chain (13.2): Arts of another player within this time are one link more.</summary>
    public required int ArtsChainMs { get; init; }

    public required int ArtsChainStepBp { get; init; }

    public required int ArtsChainMostBp { get; init; }

    /// <summary>All of it stands in rooms.json, and the units in combat.json.</summary>
    /// <exception cref="InvalidOperationException">The version is from before these numbers.</exception>
    public static RoomTerms From(GameConfig config)
    {
        var rooms = config.Rooms ?? throw new InvalidOperationException($"version {config.Version} is from before rooms.json");
        return new()
        {
            Rules = new()
            {
                Units = config.Combat.Battle.UnitsPerParty,
                CountdownMs = rooms.CountdownMs,
                HoldSeatMs = rooms.HoldSeatMs,
                IdleMs = rooms.IdleMs,
                LeavesPerRoom = rooms.LeavesPerRoom,
                AutoAfterMs = rooms.AutoAfterMs,
                MostLagMs = rooms.MostLagMs,
                InputsPerSecond = rooms.InputsPerSecond,
                InputsAtOnce = rooms.InputsAtOnce,
                Phrases = rooms.Phrases,
                PhraseEveryMs = rooms.PhraseEveryMs,
                IdleWinsInFull = rooms.IdleWinsInFull,
                IdleShareBp = rooms.IdleShareBp,
            },
            ArtsChainMs = rooms.ArtsChainMs,
            ArtsChainStepBp = rooms.ArtsChainStepBp,
            ArtsChainMostBp = rooms.ArtsChainMostBp,
        };
    }

    /// <summary>With Arts Chain, unless the config has brought its own numbers along by now: then those count.</summary>
    public BattleConfig With(BattleConfig rules) => rules.Flow.ArtsChainTicks != 0 ? rules : rules with
    {
        Flow = rules.Flow with
        {
            ArtsChainTicks = ArtsChainMs * SimInfo.TicksPerSecond / 1000,
            ArtsChainStepBp = ArtsChainStepBp,
            ArtsChainMaxBp = ArtsChainMostBp,
        },
    };
}

/// <summary>The terms of the live config.</summary>
public sealed record RoomTermsOf(Func<GameConfig, RoomTerms> Config);

/// <summary>
/// Milliseconds that only ever go up. Not the time of day: when that one is put right, a room must neither jump nor stand still.
/// </summary>
public sealed record RoomClock(Func<long> Now)
{
    /// <summary>For measuring how long a tick took, in units of Stopwatch.</summary>
    public Func<long> Stamp { get; init; } = Stopwatch.GetTimestamp;

    public Func<TimeSpan, CancellationToken, Task> Wait { get; init; } = Task.Delay;
}

/// <summary>How long the loops needed for their last round on average, in milliseconds.</summary>
public sealed record RoomLoad(Func<double> Ms)
{
    public static RoomLoad Of(ILogicLooperPool loops) => new(() => loops.Loopers.Average(loop => loop.LastProcessingDuration.TotalMilliseconds));
}
