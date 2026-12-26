using Game.Config;

namespace Game.Server.Drops;

/// <summary>What a stage says about its drops besides the tables it always rolls.</summary>
/// <param name="LuckTable">The id of the table that each Luck slot rolls. A stage with drops must have one.</param>
/// <param name="MainItem">The id of the reward that comes for sure after enough clears. Null: the stage has none.</param>
public sealed record StageTerms(string? LuckTable, string? MainItem);

/// <summary>What /config says about drops besides the tables.</summary>
public sealed record DropTerms
{
    public required LuckRules Luck { get; init; }

    public required int MainAfterClears { get; init; }

    /// <summary>For a player whose reward is halved: the chance of each drop slot to stay (ruling R50).</summary>
    public required int HalvedKeepsBp { get; init; }

    public required Func<Stage, StageTerms> Of { get; init; }

    /// <summary>The Luck table and the main item stand at each stage. A stage with drops and without a Luck table keeps the server from starting.</summary>
    /// <exception cref="InvalidOperationException">The config is from before drops.json had rules.</exception>
    public static DropTerms From(GameConfig config) => new()
    {
        Luck = LuckRules.From(config),
        MainAfterClears = LuckRules.RulesOf(config).MainAfterClears,
        HalvedKeepsBp = LuckRules.RulesOf(config).HalvedKeepsBp,
        Of = stage => new(stage.LuckTable, stage.MainItem),
    };
}

/// <summary>
/// From when on players may know a stage. The one answer for everybody: the page of the drops asks it, and whoever lets players
/// into a stage asks it too, so nobody can fight for drops that are not shown. The feature that knows the times of the events
/// registers its own, and that one counts instead of the one below.
/// </summary>
public interface IStageRelease
{
    /// <returns>The smallest value: always. Null: nobody can say. Then nobody may see or enter it, and with drops the server does not start, unless all its events are "closed".</returns>
    DateTimeOffset? OutFrom(GameConfig config, Stage stage);
}

/// <summary>Until something knows the times of the events: a stage of an event has no answer, all others were always there.</summary>
internal sealed class NoEventTimes : IStageRelease
{
    public DateTimeOffset? OutFrom(GameConfig config, Stage stage) =>
        config.Tables.GameEventTable.All.Any(e => e.Has(stage.Id)) ? null : DateTimeOffset.MinValue;
}

/// <summary>The terms of any config: a fight keeps the config that it began with, which may no longer be the live one.</summary>
public sealed record DropTermsOf(Func<GameConfig, DropTerms> Config);

/// <summary>Where the numbers of all rolls come from. See DropTable for what it must do.</summary>
public sealed record DropDice(Func<int, int> Below);
