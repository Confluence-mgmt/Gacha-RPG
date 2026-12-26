using System.Diagnostics;
using Cysharp.Threading;
using Game.Config;
using Game.Sim;

namespace Game.Server.Rooms;

/// <summary>What /config will say about rooms.</summary>
public sealed record RoomTerms
{
    public required RoomRules Rules { get; init; }

    /// <summary>Arts Chain (13.2): Arts of another player within this time are one link more.</summary>
    public required int ArtsChainMs { get; init; }

    public required int ArtsChainStepBp { get; init; }

    public required int ArtsChainMostBp { get; init; }

    /// <summary>
    /// The one place to change when the config has these (T-055). Where each number comes from: README.md. Only the units are in
    /// combat.json already.
    /// </summary>
    public static RoomTerms From(GameConfig config) => new()
    {
        Rules = new()
        {
            Units = config.Combat.Battle.UnitsPerParty,
            CountdownMs = 3_000,
            HoldSeatMs = 60_000,
            IdleMs = 900_000,
            LeavesPerRoom = 2,
            AutoAfterMs = 3_000,
            MostLagMs = 1_000,
            InputsPerSecond = 5,
            InputsAtOnce = 10,
            Phrases = 18,
            PhraseEveryMs = 1_000,
            IdleWinsInFull = 3,
            IdleShareBp = 5_000,
        },
        ArtsChainMs = 3_000,
        ArtsChainStepBp = 1_000,
        ArtsChainMostBp = 3_000,
    };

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
