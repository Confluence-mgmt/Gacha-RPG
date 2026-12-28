using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.DirectPulls;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;

namespace Game.Server.Summon;

/// <summary>A banner of the config, ready to roll.</summary>
/// <param name="Version">
/// Worked out from everything that the player is shown: rules, price, times. Not a counted number, so two servers with one
/// config agree, and a config that changes something else leaves open pages alone.
/// </param>
public sealed record OpenBanner(Banner Row, BannerTerms Terms, SummonBanner Rules, string Version)
{
    /// <summary>What sells its pulls for money, the smallest first.</summary>
    public IReadOnlyList<MoneyOffer> Direct { get; init; } = [];

    /// <summary>From when on the featured unit of a limited banner is in the standard banner too. Players are shown it.</summary>
    public DateTimeOffset? StandardFrom { get; init; }

    /// <summary>
    /// Null when players may pull at this moment. One that has not started is refused like one that does not exist, so that
    /// nobody finds out by guessing what is coming.
    /// </summary>
    public RefusedException? RefusalAt(DateTimeOffset now) =>
        now < Terms.StartsAt ? RefusedException.NotFound()
        : now >= Terms.EndsAt ? new(StatusCode.FailedPrecondition, SummonErrorCodes.BannerClosed) : null;
}

/// <summary>Makes the banners of the live config into the rules that roll and show. No database in here.</summary>
public sealed class SummonBook(GameConfig config, SummonTerms terms, ILogger<SummonBook> log)
{
    /// <summary>Those that are open now. One that does not fit together is left out and logged, the others go on.</summary>
    public IReadOnlyList<OpenBanner> Open(DateTimeOffset now)
    {
        var open = new List<OpenBanner>();
        foreach (var row in config.Tables.BannerTable.All.Where(row => row.Closed == null))
        {
            try
            {
                if (Make(row, now) is var banner && banner.RefusalAt(now) is null) open.Add(banner);
            }
            catch (ArgumentException e)
            {
                log.LogCritical(e, "The banner {Banner} does not fit together and stays closed", row.Id);
            }
        }
        return open;
    }

    /// <summary>Refuses with a code when there is no such banner or it is not open now.</summary>
    public OpenBanner Find(string? id, DateTimeOffset now)
    {
        if (id is null) throw RefusedException.BadRequest();
        if (!config.Tables.BannerTable.TryFindById(id, out var row) || row.Closed != null) throw RefusedException.NotFound();
        var banner = Make(row, now);
        return banner.RefusalAt(now) is { } refusal ? throw refusal : banner;
    }

    /// <summary>When each banner opens and ends, also those that are not open.</summary>
    internal BannerTime[] Times => BannerTime.Of(config, terms);

    /// <summary>When a banner opens and ends, open or not. Null: there is no such banner.</summary>
    public BannerTerms? TermsOf(string id) => config.Tables.BannerTable.TryFindById(id, out var row) ? terms.Of(row) : null;

    /// <summary>What a pull or a choice gives. A unit gets its first Luck here.</summary>
    public Gift GiftOf(OpenBanner banner, string id, SummonDice dice) => banner.Row.Kind == BannerKind.Equipment
        ? Gift.Item(id)
        : Gift.Unit(id, terms.StartLuckLowest + dice.Below(terms.StartLuckHighest - terms.StartLuckLowest + 1));

    /// <summary>One that is closed may still lack what it needs, such as units for its pool.</summary>
    /// <exception cref="ArgumentException">One of them must never open.</exception>
    public void Check()
    {
        // Also as they will be when a unit joins them: that day no new config is looked at.
        foreach (var at in config.Tables.UnitTable.All.Select(StandardFrom).OfType<DateTimeOffset>().Append(DateTimeOffset.MinValue).Distinct())
            foreach (var row in config.Tables.BannerTable.All.Where(row => row.Closed == null)) Make(row, at);
    }

    /// <summary>From when on every standard banner has it. Null: never by itself.</summary>
    internal static DateTimeOffset? StandardFrom(Unit unit) => unit.StandardFrom == null ? null : Moment.Read(unit.StandardFrom);

    /// <summary>A standard banner has whoever has joined it by now. From that moment on it is another banner, with another version.</summary>
    private Banner Joined(Banner row, DateTimeOffset now) => row.Kind != BannerKind.Standard ? row
        : row with { Pool = [.. row.Pool.Union(config.Tables.UnitTable.All.Where(unit => StandardFrom(unit) <= now).Select(unit => unit.Id), StringComparer.Ordinal)] };

    private OpenBanner Make(Banner row, DateTimeOffset now)
    {
        row = Joined(row, now);
        var its = terms.Of(row);
        var standardFrom = row.Kind == BannerKind.Limited && row.Featured != null && config.Tables.UnitTable.TryFindById(row.Featured, out var hero) ? StandardFrom(hero) : null;
        Need(its.StartsAt is not { } start || its.EndsAt is not { } end || start < end, "ends before it starts");
        Need(row.CrystalsSingle > 0 && row.CrystalsMulti > 0, "costs nothing");

        var rates = new (PullTier Tier, int Bp)[] { (PullTier.Star3, row.RatesBp.Star3), (PullTier.Star4, row.RatesBp.Star4), (PullTier.Star5, row.RatesBp.Star5), (PullTier.Ascended, row.RatesBp.Ascended), (PullTier.Hero, row.RatesBp.Hero) }
            .Where(rate => rate.Bp != 0).ToArray();
        var pool = row.Pool.ToLookup(id => TierOf(row, id));
        Need(pool.All(tier => rates.Any(rate => rate.Tier == tier.Key)), "has something in its pool that can never come");
        Need(rates.Length > 0, "has no chances");
        // The best tier is what it would come as. A 5-star unit at the chance of an Ascended one would be shown as one.
        Need(row.Featured is null || TierOf(row, row.Featured) == ShownAs(rates[^1].Tier), "features something that is not of its best tier");
        // One counter for two meanings of "the best one": pulls on the cheap one would pay for the guarantee of the other.
        Need(config.Tables.BannerTable.All.Where(other => (other.Kind, other.CarryGroup) == (row.Kind, row.CarryGroup)).All(other => BestOf(other) == BestOf(row)),
            $"shares the group {row.CarryGroup} with a banner of another best tier");

        var rules = new SummonRules
        {
            Id = row.Id,
            Tiers = [.. rates.Select(rate => new TierLine(rate.Tier, rate.Bp, [.. pool[rate.Tier]]))],
            Featured = row.Featured,
            FeaturedShareBp = row.FeaturedShareBp,
            SoftFrom = row.SoftFrom,
            SoftStepBp = row.SoftStepBp,
            HardAt = row.HardAt,
            MultiCount = row.MultiCount,
            MultiFloor = Pulled(row.MultiFloor) ?? throw new ArgumentException($"{row.Id}: promises {row.MultiFloor}, which is grown and not pulled"),
            ChoiceAfter = its.ChoiceAfter,
        };
        var direct = DirectOffers.Of(config, row);
        return new(row, its, new(rules), VersionOf(row, its, rules, standardFrom, direct)) { StandardFrom = standardFrom, Direct = direct };

        void Need([DoesNotReturnIf(false)] bool good, string problem)
        {
            if (!good) throw new ArgumentException($"{row.Id}: {problem}");
        }
    }

    private static string VersionOf(Banner row, BannerTerms its, SummonRules rules, DateTimeOffset? standardFrom, IEnumerable<MoneyOffer> direct)
    {
        var shown = JsonSerializer.SerializeToUtf8Bytes(new
        {
            rules,
            row.Kind,
            row.CarryGroup,
            row.CrystalsSingle,
            row.CrystalsMulti,
            Direct = direct.Select(offer => new { offer.Id, offer.UsCents }),
            Starts = its.StartsAt?.ToUnixTimeMilliseconds(),
            Ends = its.EndsAt?.ToUnixTimeMilliseconds(),
            Standard = standardFrom?.ToUnixTimeMilliseconds(),
        });
        return Convert.ToHexStringLower(SHA256.HashData(shown).AsSpan(0, 8));
    }

    /// <summary>What a player gets on that line: the hero of a banner is a unit of 5 stars like others.</summary>
    internal static PullTier ShownAs(PullTier tier) => tier == PullTier.Hero ? PullTier.Star5 : tier;

    private static PullTier? BestOf(Banner row) => row.RatesBp switch
    {
        { Hero: > 0 } => PullTier.Hero,
        { Ascended: > 0 } => PullTier.Ascended,
        { Star5: > 0 } => PullTier.Star5,
        { Star4: > 0 } => PullTier.Star4,
        _ => PullTier.Star3,
    };

    private PullTier TierOf(Banner banner, string id)
    {
        if (banner.Kind != BannerKind.Equipment)
            return config.Tables.UnitTable.TryFindById(id, out var unit) ? Pulled(unit.Tier) ?? PullTier.Star5 : throw Unknown();
        if (!config.Tables.EquipmentTable.TryFindById(id, out var item)) throw Unknown();
        return item.Stars switch { 5 => PullTier.Star5, 4 => PullTier.Star4, 3 => PullTier.Star3, _ => throw Unknown() };

        ArgumentException Unknown() => new($"{banner.Id}: cannot pull \"{WalletItems.ForText(id)}\"");
    }

    /// <summary>Null for awakened: it is grown. Such a unit is pulled with 5 stars.</summary>
    private static PullTier? Pulled(Tier tier) => tier switch
    {
        Tier.Star3 => PullTier.Star3,
        Tier.Star4 => PullTier.Star4,
        Tier.Star5 => PullTier.Star5,
        Tier.Ascended => PullTier.Ascended,
        _ => null,
    };
}
