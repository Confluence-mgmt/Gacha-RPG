using System.Runtime.CompilerServices;
using Game.Config;

namespace Game.Server.Summon;

/// <summary>When one banner opens and ends. Null: always was open, never ends.</summary>
/// <param name="Standard">From when on its hero is in the standard banner too. Null: nothing was said, as in rows from before it.</param>
/// <param name="Hero">Whom that is about. Null: as above.</param>
public sealed record BannerTime(string Id, DateTimeOffset? Starts, DateTimeOffset? Ends, DateTimeOffset? Standard = null, string? Hero = null)
{
    public static BannerTime[] Of(GameConfig config, SummonTerms terms) =>
        [.. config.Tables.BannerTable.All.Select(row => (row.Id, Its: terms.Of(row))).Select(banner => new BannerTime(banner.Id, banner.Its.StartsAt, banner.Its.EndsAt, HeroOf(config, banner.Id)?.From, HeroOf(config, banner.Id)?.Id)).OrderBy(banner => banner.Id, StringComparer.Ordinal)];

    private static (string Id, DateTimeOffset From)? HeroOf(GameConfig config, string banner) =>
        config.Tables.BannerTable.FindById(banner) is { Kind: BannerKind.Limited, Featured: { } id } && config.Tables.UnitTable.TryFindById(id, out var hero) && SummonBook.StandardFrom(hero) is { } from ? (id, from) : null;

    /// <summary>
    /// A banner that has begun was shown to players, with its end. That end never moves earlier, only later (ruling R52). In an
    /// emergency the admin page switches the banner off. One that never had an end promised none.
    /// The day on which its hero comes to the standard banner is after the end. So the row of such a banner stays for ever, and each config
    /// that goes live is held to all days that were ever told, by nothing but the one before it.
    /// </summary>
    /// <exception cref="ArgumentException">The new times take something back.</exception>
    public static void CheckFollow(IReadOnlyCollection<BannerTime> times, IEnumerable<BannerTime> before, DateTimeOffset now)
    {
        foreach (var old in before.Where(old => !(now < old.Starts) && (now < old.Ends || old.Standard != null)))
        {
            var isOpen = now < old.Ends;
            if (times.FirstOrDefault(time => time.Id == old.Id) is not { } banner)
                throw Broken(isOpen ? "players have seen its end, and it is gone before that" : "it is over, but it is gone, and with it the day on which its hero comes to the standard banner");
            if (now < banner.Starts) throw Broken(isOpen ? "it is open, and would close until a later start" : "it is over, and would wait until a later start. Give a new one a row of its own");
            if (isOpen && banner.Ends < old.Ends) throw Broken("players have seen its end, which may only move later");
            if (old.Standard != null && !(banner.Standard <= old.Standard)) throw Broken("players have seen when its hero comes to the standard banner, which may only move earlier");
            if (old is { Standard: not null, Hero: not null } && banner.Hero != old.Hero) throw Broken($"it promised {old.Hero} to the standard banner, and now has another hero");

            ArgumentException Broken(string problem) => new($"banner {old.Id}: {problem}", nameof(times));
        }
    }
}

/// <summary>
/// Which banners a call sees. A config that goes live while the server runs, and has a broken banner or takes back an end that
/// players have seen, changes no banner: those before it stay, and the log says so. Shops/ShopShelf.cs does the same for events.
/// </summary>
public sealed class BannerShelf(TimeProvider clock, ILogger<SummonBook> log)
{
    private sealed record Shown(GameConfig Config, SummonTerms Terms);

    private readonly Lock gate = new();
    private readonly ConditionalWeakTable<GameConfig, SummonBook> known = [];
    private Shown? newest;

    /// <exception cref="ArgumentException">The first config has a broken banner, so the server must not start.</exception>
    public SummonBook Of(GameConfig config, SummonTerms terms)
    {
        lock (gate)
        {
            if (known.TryGetValue(config, out var found)) return found;
            var book = new SummonBook(config, terms, log);
            try
            {
                book.Check();
                if (newest != null) BannerTime.CheckFollow(BannerTime.Of(config, terms), BannerTime.Of(newest.Config, newest.Terms), clock.GetUtcNow());
                newest = new(config, terms);
            }
            catch (ArgumentException e) when (newest != null)
            {
                log.LogCritical(e, "The banners of config {Version} do not go live, those before it stay: {Problem}", config.Version, e.Message);
                book = new(newest.Config, newest.Terms, log);
            }
            known.Add(config, book);
            return book;
        }
    }
}
