using Game.Config;
using Game.Contracts;
using Game.Server.Shops;
using Game.Server.Summon;

namespace Game.Server.Switches;

/// <summary>Something that can be switched off now.</summary>
/// <param name="End">What players see as its end. Null: none.</param>
public sealed record Switchable(SwitchKey Key, string About, DateTimeOffset? End);

/// <summary>An end that must move, because the thing was off for a while (ruling R52).</summary>
/// <param name="Off">How long in all.</param>
/// <param name="Needed">The earliest end that takes nothing from the players. It grows as long as the thing is off.</param>
/// <param name="Live">What the config says now. Null: it has none any more.</param>
public sealed record EndToMove(SwitchKey Key, TimeSpan Off, DateTimeOffset Needed, DateTimeOffset? Live)
{
    public bool Done => Live >= Needed;
}

/// <summary>What there is to switch, and what follows from it. Reads the live config, no database.</summary>
internal sealed class SwitchBoard(GameConfig config, ShopsOfConfig shops, SummonBook banners, SummonTerms terms)
{
    /// <summary>The first word of the name of a call, and what the founder calls it. Privacy and logins are not here: nothing closes them.</summary>
    public static IReadOnlyDictionary<string, string> Features { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Battles"] = "New battles",
        ["Box"] = "Mailbox, locks and teams",
        ["Daily"] = "Energy, login rewards and missions",
        ["Equipment"] = "Changing and crafting equipment",
        ["Growth"] = "Making units stronger",
        ["Shops"] = "All shops",
        ["Social"] = "Friends",
        ["Summon"] = "All summoning",
    };

    /// <summary>Of events, shops and banners only what players can see now. The name of something later would give it away.</summary>
    public List<Switchable> At(DateTimeOffset now) =>
    [
        new(SwitchKey.All, "The whole game", null),
        .. Features.Select(feature => new Switchable(new(SwitchKinds.Feature, feature.Key), feature.Value, null)),
        .. shops.Events.Pages(now).Select(page => new Switchable(new(SwitchKinds.Event, page.Event.Id), "The event with its stages and its shop", page.Event.End)),
        .. shops.Shops.Open(now).Select(shop => new Switchable(new(SwitchKinds.Shop, shop.Id), "The shop", EndOf(new(SwitchKinds.Shop, shop.Id)) is var end && end < DateTimeOffset.MaxValue ? end : null)),
        .. banners.Open(now).Select(banner => new Switchable(new(SwitchKinds.Banner, banner.Row.Id), "The banner", banner.Terms.EndsAt)),
    ];

    /// <summary>What the live config says. MaxValue: it has no end. Null: there is no such thing.</summary>
    public DateTimeOffset? EndOf(SwitchKey key) => key.Kind switch
    {
        SwitchKinds.Event => Plan(plan => plan.Id == key.Name)?.End,
        SwitchKinds.Shop => Plan(plan => plan.Shop == key.Name) is { } plan ? shops.Events.ShopCloses(plan) : shops.Shops.Shops.FirstOrDefault(shop => shop.Id == key.Name) is { } shop ? shop.Closes ?? DateTimeOffset.MaxValue : null,
        SwitchKinds.Banner => config.Tables.BannerTable.TryFindById(key.Name, out var row) ? terms.Of(row).EndsAt ?? DateTimeOffset.MaxValue : null,
        _ => null,
    };

    /// <summary>
    /// For each thing that had an end when it went off. Each time counts from the end that players saw then, or from the one that
    /// was still owed, whichever is later.
    /// </summary>
    /// <param name="times">The oldest first.</param>
    public List<EndToMove> EndsToMove(IEnumerable<OffTime> times, DateTimeOffset now) =>
    [
        .. times.Where(time => time.ShownEnd != null).GroupBy(time => time.Key).Select(same =>
        {
            var (off, needed) = (TimeSpan.Zero, DateTimeOffset.MinValue);
            foreach (var time in same)
            {
                var lasted = (time.OnAt ?? now) - time.OffAt;
                off += lasted;
                needed = (needed > time.ShownEnd!.Value ? needed : time.ShownEnd.Value) + lasted;
            }
            return new EndToMove(same.Key, off, needed, EndOf(same.Key));
        }),
    ];

    private EventPlan? Plan(Func<EventPlan, bool> which) => shops.Events.Plans.FirstOrDefault(which);
}
