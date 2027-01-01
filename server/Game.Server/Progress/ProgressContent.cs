using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Game.Config;
using Game.Server.Summon;
using Game.Server.Wallet;

namespace Game.Server.Progress;

/// <summary>What a stage of the config is for.</summary>
public enum StageUse
{
    /// <summary>Nobody can enter it.</summary>
    Nobody,
    Story,
    Daily,
    /// <summary>One with a boss that is none of the others.</summary>
    GiantBoss,
    Event,
    /// <summary>A room can begin it. Whether one player alone can too, <see cref="StageEntry"/> says: a giant, but not the Weekly Raid.</summary>
    Raid,
}

/// <summary>The rules with what one config says, proved to fit it.</summary>
public sealed class ProgressContent
{
    private readonly GameConfig config;

    /// <exception cref="ArgumentException">All is there, and something is wrong.</exception>
    public ProgressContent(GameConfig config, ProgressTerms terms)
    {
        this.config = config;
        Missing = terms.Missing();
        // What is there is checked also when something else is missing, so that whoever writes the config hears of it at once.
        var stages = terms.Story is null ? null : new StageBook(terms.Story);
        foreach (var stage in terms.Story ?? [])
        {
            NeedStage(stage.Id);
            foreach (var line in stage.First ?? []) Need(WalletItems.IsKnown(config, line.Item), $"{stage.Id}: the first win gives \"{line.Item}\", which is no currency or material");
            foreach (var goal in stage.Goals)
            {
                Need(goal.Need is { Most: >= 0 } need && Enum.IsDefined(need.Count), $"{stage.Id}: nothing says when the goal {goal.Id} is met");
                foreach (var line in goal.Gets) Need(WalletItems.IsKnown(config, line.Item), $"{stage.Id}: the goal {goal.Id} gives \"{line.Item}\", which is no currency or material");
            }
        }
        var daily = terms is { Daily: { } days, Week: { } week } ? new DailyStages(days, week, terms.Calendar) : null;
        foreach (var stage in terms.Daily ?? []) NeedStage(stage.Id);
        var unlocks = terms.Unlocks is null || stages is null ? null : new UnlockBook(terms.Unlocks, stages);
        foreach (var id in terms.Starters ?? []) Need(config.Tables.UnitTable.TryFindById(id, out _), $"the starter {id} is no unit");
        if (terms.FreeBanner is { } banner)
        {
            _ = new FirstSummon(new(banner, terms.Redraws ?? 0));
            foreach (var line in banner.Tiers)
                foreach (var id in line.Pool)
                    Need(config.Tables.UnitTable.TryFindById(id, out var unit) && PulledAs(unit.Tier) == line.Tier, $"{banner.Id}: {id} is no unit that is pulled as {line.Tier}");
        }
        if (Missing.Count > 0) return;

        Session = new(new(terms.Starters!, new(terms.FreeBanner!, terms.Redraws!.Value), terms.FirstStages!, terms.LaterStages!), stages!);
        Book = new(stages!, daily!, unlocks!, Session);
        (Stages, Daily, Unlocks) = (stages, daily, unlocks);

        void NeedStage(string id)
        {
            Need(config.Tables.StageTable.TryFindById(id, out _), $"there is no stage {id}");
            // They have times. Then the next goal of a player could be a stage that is not out yet.
            Need(!IsOfEvent(id) && !IsOfRaid(id), $"{id} cannot be of the story or a daily stage, and of an event or a raid");
        }

        static void Need([DoesNotReturnIf(false)] bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem);
        }
    }

    /// <summary>Closed for everybody.</summary>
    /// <param name="problem">What is wrong with the config.</param>
    internal ProgressContent(GameConfig config, Exception problem) => (this.config, Missing, Problem) = (config, [], problem);

    /// <summary>What the config does not say yet.</summary>
    public IReadOnlyList<string> Missing { get; }

    /// <summary>Null: the config is good, as far as it goes.</summary>
    public Exception? Problem { get; }

    /// <summary>Null: closed, because something is missing or wrong. Like all below.</summary>
    [MemberNotNullWhen(true, nameof(Book), nameof(Session), nameof(Stages), nameof(Daily), nameof(Unlocks))]
    public bool IsOpen => Book is not null;

    public ProgressBook? Book { get; }

    public FirstSession? Session { get; }

    public StageBook? Stages { get; }

    public DailyStages? Daily { get; }

    public UnlockBook? Unlocks { get; }

    public StageUse UseOf(Stage stage) =>
        Stages?.Find(stage.Id) is not null ? StageUse.Story
        : Daily?.Has(stage.Id) == true ? StageUse.Daily
        : IsOfRaid(stage.Id) ? StageUse.Raid
        : IsOfEvent(stage.Id) ? StageUse.Event
        : HasBoss(stage) ? StageUse.GiantBoss : StageUse.Nobody;

    /// <summary>Whether this config has all units of the last draw.</summary>
    public bool Knows(FirstSummonState summon) => summon.Drawn.All(unit => config.Tables.UnitTable.TryFindById(unit.Id, out _));

    private static bool HasBoss(Stage stage) => stage.Waves.Any(wave => wave.Enemies.Any(spawn => spawn.Boss is not null));

    private bool IsOfEvent(string id) => config.Tables.GameEventTable.All.Any(one => one.Has(id));

    private bool IsOfRaid(string id) => config.Tables.RaidTable.All.Any(raid => raid.Stage == id);

    /// <summary>As SummonBook has it for the other banners: an awakened one is pulled with 5 stars.</summary>
    internal static PullTier PulledAs(Tier tier) => tier == Tier.Awakened ? PullTier.Star5 : Enum.Parse<PullTier>(tier.ToString());
}

/// <summary>One for each config. A broken one that goes live under players closes the story and stops nothing else.</summary>
public sealed class ProgressContents(ProgressTermsOf terms, ILogger<ProgressContents> log)
{
    private readonly ConditionalWeakTable<GameConfig, ProgressContent> all = [];

    public ProgressContent Of(GameConfig config) => all.GetValue(config, c =>
    {
        try
        {
            return new(c, terms.Config(c));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            log.LogCritical(e, "The config of the story does not fit together. The story is closed for everybody");
            return new(c, e);
        }
    });
}
