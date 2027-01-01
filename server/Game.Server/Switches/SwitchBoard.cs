using Game.Contracts;
using Game.Server.Shops;
using Game.Server.Summon;

namespace Game.Server.Switches;

/// <summary>Something that can be switched off now.</summary>
/// <param name="End">What players see as its end. Null: none.</param>
public sealed record Switchable(SwitchKey Key, string About, DateTimeOffset? End);

/// <summary>An end that players could see.</summary>
/// <param name="Opens">When it opened, if that was after the first moment asked for. Null: it was open then.</param>
public sealed record ShownEnd(SwitchKey Key, DateTimeOffset? Opens, DateTimeOffset End);

/// <summary>An end that must move, because the thing was off for a while (ruling R52).</summary>
/// <param name="Off">How long in all.</param>
/// <param name="Needed">The earliest end that takes nothing from the players. It grows as long as the thing is off.</param>
/// <param name="Live">What the config says now. Null: it has none any more.</param>
public sealed record EndToMove(SwitchKey Key, TimeSpan Off, DateTimeOffset Needed, DateTimeOffset? Live)
{
    public bool Done => Live >= Needed;
}

/// <summary>What there is to switch, and what follows from it. Reads the live config, no database.</summary>
internal sealed class SwitchBoard(ShopsOfConfig shops, SummonBook banners)
{
    /// <summary>The first word of the name of a call or the Feature of its [Switch], and what the founder calls it. WeeklyRaid has no such call, the rooms ask for it (RoomSwitch). Privacy and logins are not here: nothing closes them.</summary>
    public static IReadOnlyDictionary<string, string> Features { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["AccountChoice"] = "Two accounts for one login at Apple or Google: seeing both and changing to the other one",
        ["Arena"] = "The Arena: new fights, teams and opponents",
        ["AutoSettings"] = "What Auto does with each unit: changing it. Fights go on with what was saved",
        ["Battles"] = "New battles",
        ["Box"] = "Mailbox, locks and teams",
        ["Daily"] = "Energy, login rewards and missions",
        ["Equipment"] = "Changing and crafting equipment",
        ["Expedition"] = "Sending heroes away. Chests that are due can be opened once it is on again",
        ["Growth"] = "Making units stronger",
        ["Guilds"] = "Guilds",
        ["Linking"] = "Linking an account to Apple or Google. Signing in on a new phone and locking out a lost one stay open",
        ["Matching"] = "Raids with strangers: the line for them",
        ["Packs"] = "Daily crystals of the Monthly Card and the ticket of the Starter Pack. What was paid waits until it is on again",
        ["PlayerNames"] = "Names of players: choosing and changing one",
        ["Progress"] = "The first session and what it gives",
        ["Purchases"] = "Buying with money: new purchases. What was paid still arrives",
        ["Rooms"] = "Raid rooms: new rooms and new fights",
        ["Selling"] = "Selling equipment, also by itself after a win",
        ["Shops"] = "All shops",
        ["Social"] = "Friends",
        ["Summon"] = "All summoning",
        ["WeeklyRaid"] = "The Weekly Raid alone: new rooms and new fights",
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
        SwitchKinds.Banner => banners.TermsOf(key.Name) is { } its ? its.EndsAt ?? DateTimeOffset.MaxValue : null,
        _ => null,
    };

    /// <summary>
    /// The ends that players could see at some moment between these two, of everything that this switch closes. An event closes
    /// its shop too. A feature that is not here closes nothing that has an end.
    /// </summary>
    public List<ShownEnd> EndsIn(SwitchKey key, DateTimeOffset from, DateTimeOffset until)
    {
        var events = shops.Events.Plans.Select(plan => new ShownEnd(new(SwitchKinds.Event, plan.Id), plan.Start, plan.End)).ToArray();
        var allShops = Known(shops.Shops.Shops.Select(shop => (new SwitchKey(SwitchKinds.Shop, shop.Id), shop.Opens, EndOf(new(SwitchKinds.Shop, shop.Id)))));
        var allBanners = Known(banners.Times.Select(banner => (new SwitchKey(SwitchKinds.Banner, banner.Id), banner.Starts, banner.Ends)));
        IEnumerable<ShownEnd> closed = key switch
        {
            { Kind: SwitchKinds.All } => [.. events, .. allShops, .. allBanners],
            { Kind: SwitchKinds.Feature, Name: "Battles" or Rooms.RoomSwitch.Feature } => events,
            { Kind: SwitchKinds.Feature, Name: "Shops" } => allShops,
            { Kind: SwitchKinds.Feature, Name: "Summon" } => allBanners,
            { Kind: SwitchKinds.Event } => [.. events.Where(one => one.Key == key), .. allShops.Where(one => one.Key.Name == Plan(plan => plan.Id == key.Name)?.Shop)],
            _ => allShops.Concat(allBanners).Where(one => one.Key == key),
        };
        return [.. closed.Where(one => !(until < one.Opens) && from < one.End).Select(one => one.Opens > from ? one : one with { Opens = null })];

        static ShownEnd[] Known(IEnumerable<(SwitchKey Key, DateTimeOffset? Opens, DateTimeOffset? End)> all) =>
            [.. all.Where(one => one.End < DateTimeOffset.MaxValue).Select(one => new ShownEnd(one.Key, one.Opens, one.End!.Value))];
    }

    /// <summary>
    /// For each thing that had an end while it was off. Each time counts from the end that players saw then, or from the one that
    /// was still owed, whichever is later. A time in which two switches closed it counts once.
    /// </summary>
    public List<EndToMove> EndsToMove(IEnumerable<OffTime> times, DateTimeOffset now)
    {
        var all = times.Where(time => time.ShownEnd != null).GroupBy(time => time.Key).ToDictionary(same => same.Key, same =>
        {
            var (off, needed, counted) = (TimeSpan.Zero, DateTimeOffset.MinValue, DateTimeOffset.MinValue);
            foreach (var time in same.OrderBy(time => time.OffAt))
            {
                var (from, until) = (counted > time.OffAt ? counted : time.OffAt, time.OnAt ?? now);
                var lasted = until > from ? until - from : TimeSpan.Zero;
                if (until > counted) counted = until;
                off += lasted;
                needed = (needed > time.ShownEnd!.Value ? needed : time.ShownEnd.Value) + lasted;
            }
            return new EndToMove(same.Key, off, FullMinute(needed), EndOf(same.Key));
        });
        // The shop of an event has no end of its own in the config. Often the new end of the event is enough for it.
        return [.. all.Values.Where(end => EventOf(end.Key) is not { } plan
            || !(all.TryGetValue(new(SwitchKinds.Event, plan.Id), out var its) && shops.Events.ShopCloses(plan with { End = its.Needed }) >= end.Needed))];
    }

    /// <summary>For the shop of an event: which one, and where the end of that must move. Null: it is no such shop.</summary>
    public (string Event, DateTimeOffset Needed)? Through(EndToMove end) =>
        EventOf(end.Key) is { } plan ? (plan.Id, end.Needed - (shops.Events.ShopCloses(plan) - plan.End)) : null;

    /// <summary>Up, because the founder types what the page shows, and nobody likes to type seconds.</summary>
    private static DateTimeOffset FullMinute(DateTimeOffset time) => time.Ticks % TimeSpan.TicksPerMinute is > 0 and var over ? time.AddTicks(TimeSpan.TicksPerMinute - over) : time;

    private EventPlan? EventOf(SwitchKey key) => key.Kind == SwitchKinds.Shop ? Plan(plan => plan.Shop == key.Name) : null;

    private EventPlan? Plan(Func<EventPlan, bool> which) => shops.Events.Plans.FirstOrDefault(which);
}
