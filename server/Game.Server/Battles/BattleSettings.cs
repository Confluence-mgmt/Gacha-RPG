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

    /// <summary>Not less than the time limit in the config, or the server does not start. Ten minutes are 18,000.</summary>
    [Range(1, 1_000_000)] public int MostTicks { get; set; } = 36_000;

    /// <summary>How long an ended battle is kept. More than the seven days in which the database refuses to delete it.</summary>
    [Range(8, 3_650)] public int KeepDays { get; set; } = 30;
}

/// <summary>What /config will say about battles.</summary>
public sealed record BattleTerms
{
    /// <summary>On top of the time limit of the battle itself.</summary>
    public required TimeSpan ResumeWithin { get; init; }

    /// <summary>The fastest that an app plays, as many times the normal speed.</summary>
    public required int FastestSpeed { get; init; }

    /// <summary>One second at normal speed. An app that works needs none of it: it begins after the server's clock did.</summary>
    public required int SlackTicks { get; init; }

    /// <summary>
    /// Replays that one battle may cost, also those that were ended or that nobody waited for. An app needs one. The next finish
    /// ends the battle as CannotCheck.
    /// </summary>
    public required int MostReplays { get; init; }

    /// <summary>
    /// How often in 24 hours the cost comes back for a battle that the server had to look at and that came to no result: it
    /// differs, cannot be checked, or was given up after a replay. Later ones end without a refund.
    /// </summary>
    public required int CheckedRefundsADay { get; init; }

    /// <summary>
    /// Battles without a result that may be begun in an hour. Lost ones do not count. One a minute, which nobody who gives up a
    /// boss again and again gets to: loading alone takes a part of it.
    /// </summary>
    public required int StartsWithoutResultAnHour { get; init; }

    /// <summary>The one place to change when the config has them. Ten minutes: spec 23.</summary>
    public static BattleTerms From(GameConfig config) => new()
    {
        ResumeWithin = TimeSpan.FromMinutes(10),
        FastestSpeed = Math.Max(1, config.Combat.Auto.SoloSpeeds.DefaultIfEmpty(1).Max()),
        SlackTicks = Sim.SimInfo.TicksPerSecond,
        MostReplays = 5,
        CheckedRefundsADay = 5,
        StartsWithoutResultAnHour = 60,
    };

    /// <summary>
    /// XP for each unit of the team. The one place to change when the config has it (T-055): until then a win gives none, as the
    /// config says it nowhere.
    /// </summary>
    public static int UnitXpOf(GameConfig config, Stage stage) => 0;

    /// <summary>The last tick that an app can have played by now.</summary>
    /// <param name="sinceStart">By the clock of the database, like the start.</param>
    public long MostTicksAfter(TimeSpan sinceStart) =>
        (sinceStart.Ticks * Sim.SimInfo.TicksPerSecond * FastestSpeed / TimeSpan.TicksPerSecond) + SlackTicks;
}
