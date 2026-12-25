using System.ComponentModel.DataAnnotations;
using Game.Config;

namespace Game.Server.Battles;

/// <summary>The "Battles" section of the settings. What a check may cost this server, not game balance. Measured: README.md.</summary>
public sealed class BattleSettings
{
    /// <summary>Each keeps one core busy. Leave some for everybody else.</summary>
    [Range(1, 256)] public int ReplaysAtOnce { get; set; } = 2;

    /// <summary>Players who may wait for a check. The next one is told to try again.</summary>
    [Range(0, 100_000)] public int ReplaysWaiting { get; set; } = 64;

    [Range(1, 60)] public int ReplayWaitSeconds { get; set; } = 10;

    /// <summary>One check is ended after this. A real one takes a fraction of a second.</summary>
    [Range(1, 60)] public int ReplaySeconds { get; set; } = 5;

    /// <summary>About seven a second for ten minutes. All of them fit into a message.</summary>
    [Range(1, 9_000)] public int MostTaps { get; set; } = 4_000;

    /// <summary>For a config without a time limit. The usual limit of ten minutes is 18,000.</summary>
    [Range(1, 1_000_000)] public int MostTicks { get; set; } = 36_000;
}

/// <summary>What /config will say about battles.</summary>
public sealed record BattleTerms
{
    /// <summary>On top of the time limit of the battle itself.</summary>
    public required TimeSpan ResumeWithin { get; init; }

    /// <summary>The one place to change when the config has it. Ten minutes: spec 23.</summary>
    public static BattleTerms From(GameConfig config) => new() { ResumeWithin = TimeSpan.FromMinutes(10) };
}
