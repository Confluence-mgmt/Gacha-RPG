using Game.Config;
using Game.Server.Daily;

namespace Game.Server.Privacy;

/// <summary>
/// What /config says about age, countries, limits and deleting. A value that is missing closes what needs it: everybody is a
/// child, no country allows anything, nothing is raised. Never a number of our own in its place.
/// </summary>
public sealed record PrivacyTerms
{
    /// <summary>Null: the age question cannot be answered, and everybody counts as a child.</summary>
    public AgeLimits? Ages { get; init; }

    /// <summary>A feature without a row is closed for everybody.</summary>
    public IReadOnlyList<AccessRow> Rows { get; init; } = [];

    public IReadOnlyList<RegionRule> Countries { get; init; } = [];

    /// <summary>So long a country goes on counting. Null: countries are not saved, and count as unknown.</summary>
    public TimeSpan? CountryCounts { get; init; }

    /// <summary>Null: a limit can only be lowered.</summary>
    public TimeSpan? RaiseWait { get; init; }

    /// <summary>Null: an account can only be deleted at once.</summary>
    public TimeSpan? DeletionWait { get; init; }

    /// <summary>So much longer for a payment that is under way. Null: no purchase may start.</summary>
    public TimeSpan? PaymentWait { get; init; }

    /// <summary>One export in this time, and it is kept as long. Null: none.</summary>
    public TimeSpan? ExportEvery { get; init; }

    /// <summary>So long the age band of a deleted account holds for the same device. Null: for ever.</summary>
    public TimeSpan? DeviceRemembers { get; init; }

    /// <summary>So long a login that was taken off still opens its account (Linking/README.md). Null: none can be taken off.</summary>
    public TimeSpan? LinkWayBack { get; init; }

    public required GameCalendar Calendar { get; init; }

    /// <summary>All of it stands in regions.json. A row that is closed there is none here. A version from before a value closes what needs it.</summary>
    public static PrivacyTerms From(GameConfig config, DailyRules daily)
    {
        var terms = new PrivacyTerms
        {
            Ages = AgesOf(config),
            Countries = [.. config.Tables.RegionTable.All.Select(region => new RegionRule(region.Id, region.PaidRandomItems))],
            Calendar = new(daily.DayStartsAtUtcHour, daily.WeekStartsOn),
        };
        return config.Privacy is not { } privacy ? terms : terms with
        {
            Rows = [.. privacy.Access.Where(row => row.Closed is null).Select(row => new AccessRow(Enum.Parse<Feature>(row.Feature.ToString()), Enum.Parse<AgeBand>(row.From.ToString())))],
            CountryCounts = TimeSpan.FromDays(privacy.CountryCountsDays),
            RaiseWait = TimeSpan.FromDays(privacy.RaiseWaitDays),
            DeletionWait = TimeSpan.FromDays(privacy.DeletionWaitDays),
            PaymentWait = TimeSpan.FromDays(privacy.PaymentWaitDays),
            ExportEvery = TimeSpan.FromHours(privacy.ExportEveryHours),
            DeviceRemembers = TimeSpan.FromDays(privacy.DeviceRemembersDays),
            LinkWayBack = privacy.LinkWayBackDays > 0 ? TimeSpan.FromDays(privacy.LinkWayBackDays) : null, // a version from before it has none
        };
    }

    /// <summary>Null: the version is from before the ages.</summary>
    internal static AgeLimits? AgesOf(GameConfig config) => config.Ages is not { } ages ? null
        : new() { YoungTeenFrom = ages.YoungTeenFrom, OldTeenFrom = ages.OldTeenFrom, AdultFrom = ages.AdultFrom, Oldest = ages.Oldest };

    /// <summary>One line for each value that is not there, and what stays closed because of it.</summary>
    public IEnumerable<string> Missing()
    {
        if (Ages == null) yield return "the ages of the bands: nobody can answer the age question, and everybody counts as a child";
        var closed = Enum.GetValues<Feature>().Except([Feature.Unnamed, Feature.FreePull, .. Rows.Select(row => row.Feature)]).ToArray();
        if (closed.Length > 0) yield return $"the youngest band of {string.Join(", ", closed).ToLowerInvariant()}: closed for everybody";
        if (Countries.Count == 0) yield return "the rows of regions.json: nothing random can be bought in any country";
        if (CountryCounts == null) yield return "how long a country goes on counting: no country is saved, so nothing random can be bought";
        if (RaiseWait == null) yield return "the wait for a higher spending limit: a limit can only be lowered";
        if (DeletionWait == null) yield return "the wait before an account is deleted: it can only be deleted at once";
        if (PaymentWait == null) yield return "the extra time for a payment under way: a deletion could not wait for it, so nothing can be bought";
        if (ExportEvery == null) yield return "how often an export can be made: nobody can make one";
        if (DeviceRemembers == null) yield return "how long a device remembers the band of a deleted account: it is never forgotten";
        if (LinkWayBack == null) yield return "how long a login that was taken off opens its account: none can be taken off";
    }
}

/// <summary>The books of one version of the terms. Made at the start once, so that nonsense in the config stops the server.</summary>
public sealed class PrivacyRules
{
    private static readonly TimeSpan NeverUsed = TimeSpan.FromDays(1);

    public PrivacyRules(PrivacyTerms terms)
    {
        Terms = terms;
        Age = terms.Ages == null ? null : new(terms.Ages);
        Regions = new(terms.Countries, terms.CountryCounts ?? NeverUsed); // without it no state is ever saved, so nothing is allowed
        // Without the time to wait for a payment, a player would pay for an account that is gone.
        Access = new([.. terms.Rows.Where(row => row.Feature is not (Feature.Purchase or Feature.PaidPull) || terms.PaymentWait != null)], Regions);
        Spending = new(terms.RaiseWait ?? NeverUsed, terms.Calendar); // without it nobody may ask for a raise
        Deletion = new(terms.DeletionWait ?? NeverUsed, terms.PaymentWait ?? TimeSpan.Zero); // without it only "at once" is offered
        if (terms.ExportEvery <= TimeSpan.Zero) throw new ArgumentException("an export at any time", nameof(terms));
        if (terms.DeviceRemembers <= TimeSpan.Zero) throw new ArgumentException("a device remembers nothing", nameof(terms));
        if (terms.LinkWayBack <= TimeSpan.Zero) throw new ArgumentException("no way back for a login that was taken off", nameof(terms));
    }

    public PrivacyTerms Terms { get; }

    /// <summary>Null: the config has no ages.</summary>
    public AgeBook? Age { get; }

    public RegionBook Regions { get; }

    public AccessTable Access { get; }

    public SpendingBook Spending { get; }

    public DeletionBook Deletion { get; }
}
