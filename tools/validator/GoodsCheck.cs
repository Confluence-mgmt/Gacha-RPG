namespace Game.Config.Validator;

/// <summary>Where goods come from and what they are for: Luck in drops.json, banners.json, shop.json and events.json.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>Those that players can really pull on.</summary>
    private IEnumerable<Banner> OpenBanners => tables.BannerTable.All.Where(b => b.Closed == null);

    /// <summary>With the units that join every standard banner on their day.</summary>
    private IEnumerable<string> PoolOf(Banner b) => b.Kind != BannerKind.Standard ? b.Pool
        : b.Pool.Union(tables.UnitTable.All.Where(unit => unit.StandardFrom != null).Select(unit => unit.Id), StringComparer.Ordinal);

    private IEnumerable<GameEvent> OpenEvents => tables.GameEventTable.All.Where(e => e.Closed == null);

    /// <summary>The shop of a closed event is closed too.</summary>
    private IEnumerable<ShopRowLine> ShopLines => tables.ShopRowTable.All.Where(shop => !tables.GameEventTable.All.Any(e => e.Closed != null && e.Shop == shop.Id)).SelectMany(shop => shop.Lines);

    [Check]
    private void Goods()
    {
        // The schemas want all three, and without them nobody gets here.
        CheckLuck(config.Drops!.Luck);
        foreach (var unit in tables.UnitTable.All.Where(unit => unit.Farmed))
        {
            if (unit.Starter) Bad("units", unit.Id, "is farmed and a starter, it can be only one: they have other Luck caps");
            if (config.Story?.FirstSession.FreeSummon.Pool.Contains(unit.Id, StringComparer.Ordinal) == true) Bad("units", unit.Id, "is farmed, but the free summon gives it");
            if (unit.StandardFrom != null) Bad("units", unit.Id, "is farmed, but has a standardFrom, and then a banner has it");
            if (tables.BannerTable.All.FirstOrDefault(b => b.Kind != BannerKind.Equipment && (b.Featured == unit.Id || b.Pool.Contains(unit.Id, StringComparer.Ordinal))) is { } banner) Bad("units", unit.Id, $"is farmed, but the banner {banner.Id} has it");
        }
        foreach (var banner in tables.BannerTable.All) CheckOdds(banner);
        CheckHeroes();
        foreach (var group in OpenBanners.GroupBy(b => (b.Kind, b.CarryGroup)).Where(group => group.Select(BestOf).Distinct().Count() > 1))
            Bad("banners", group.Last().Id, $"shares the group {group.Key.CarryGroup} with a banner of another best tier, so pulls on the one would pay for the guarantee of the other");
        foreach (var stage in tables.StageTable.All.Where(stage => stage.MainItem != null && stage.LuckTable is { } luck && stage.Drops.Contains(luck, StringComparer.Ordinal)))
            Bad("stages", stage.Id, $"its luckTable {stage.LuckTable} is one of its drops too, but it has a mainItem. Give the Luck slots a table of their own");
        Shops();
        Events(config.Events!);
    }

    private void CheckLuck(LuckNumbers luck)
    {
        const string Id = "rules.luck";
        foreach (var (before, after) in luck.Steps.Zip(luck.Steps.Skip(1)))
            if (after.Luck <= before.Luck || after.Slots <= before.Slots) Bad("drops", Id, $"the step at {after.Luck} Luck with {after.Slots} slots is not above the one before it");
        if ((long)(luck.Steps[0].Luck - 1) * luck.ChancePerLuckBp > Whole) Bad("drops", Id, $"{luck.ChancePerLuckBp} for each point of Luck is more than 100% before the first step at {luck.Steps[0].Luck}");
        if (luck.SureFrom >= luck.Steps[0].Luck) Bad("drops", Id, $"sureFrom {luck.SureFrom} is not below the first step at {luck.Steps[0].Luck}");
        if (luck.GuestCounts > luck.HostCounts) Bad("drops", Id, $"{luck.GuestCounts} Luck of a guest counts, more than the {luck.HostCounts} of the host");
        if (luck.Steps[^1].Luck > luck.HostCounts) Bad("drops", Id, $"nobody reaches the step at {luck.Steps[^1].Luck}, because {luck.HostCounts} Luck of the host counts at most");
        if (luck.Steps[^1].Slots > luck.RoomSlots) Bad("drops", Id, $"the last step gives {luck.Steps[^1].Slots} slots, and a room has only {luck.RoomSlots}");
        foreach (var stars in Enumerable.Range(3, 3))
            if (luck.Caps.Count(cap => cap.Stars == stars) is not 1 and var count) Bad("drops", Id, $"has {count} caps for {stars} stars, it needs one");
        foreach (var cap in luck.Caps.Where(cap => cap.Farmed > cap.Summoned)) Bad("drops", Id, $"a farmed unit with {cap.Stars} stars gets more Luck than a summoned one");
        if (config.Shops!.UnitLuck > luck.Caps.Min(cap => Math.Min(cap.Farmed, cap.Summoned))) Bad("shop", "rules.unitLuck", $"a bought unit starts with {config.Shops.UnitLuck} Luck, which is above a cap");
        if (luck.StartLowest > luck.StartHighest || luck.StartHighest > luck.Caps.Min(cap => cap.Farmed)) Bad("drops", Id, $"a new unit starts with {luck.StartLowest} to {luck.StartHighest} Luck, which does not rise or is above a cap");
    }

    /// <summary>
    /// Ruling R83: a limited banner sells one hero, first and for sure, never a stronger class. What a closed banner lacks is not
    /// asked for, but what it promises is. A config without the story is only a part of one, and its banners are nobody's.
    /// </summary>
    private void CheckHeroes()
    {
        foreach (var unit in tables.UnitTable.All.Where(unit => unit.StandardFrom != null))
        {
            if (!Moment.TryRead(unit.StandardFrom!, out var from)) Bad("units", unit.Id, $"standardFrom {unit.StandardFrom} is no date");
            else if (from > now && tables.BannerTable.All.FirstOrDefault(b => b.Kind == BannerKind.Standard && b.Pool.Contains(unit.Id, StringComparer.Ordinal)) is { } early)
                Bad("units", unit.Id, $"joins the standard banners only at {unit.StandardFrom}, but {early.Id} has it in its pool already");
        }
        if (config.Story == null) return;

        foreach (var b in tables.BannerTable.All.Where(b => b.Kind != BannerKind.Equipment))
        {
            if (b.RatesBp.Ascended > 0) Bad("banners", b.Id, "promises Ascended. No banner sells a stronger class: every hero comes with 5 stars and is grown");
            if (b.Kind == BannerKind.Limited && b.RatesBp.Hero == 0) Bad("banners", b.Id, "a limited banner of units needs ratesBp.hero, or somebody gets another best one than the one on the banner");
            // Nothing here may turn bad because a day goes by: the server asks all of this at every start.
            var isOver = Moment.TryRead(b.EndsAt ?? "", out var end) && end <= now;
            if (b.Closed == null && b.Kind == BannerKind.Limited && !HasStandard(b)) Bad("banners", b.Id, "needs a standard banner that is open from its first day on and has no end: that is where its hero goes");
            if (b.Closed != null || b.RatesBp.Hero == 0 || b.Featured == null || !tables.UnitTable.TryFindById(b.Featured, out var hero)) continue;
            if (hero.Tier != Tier.Awakened) Bad("banners", b.Id, $"features {hero.Id}, which is {hero.Tier}. The hero of a banner has 5 stars and awakens like all others");
            if (config.Banners is not { } rules) Bad("banners", "rules", "is missing, and with an open limited banner it has to say when its hero comes to the standard banner");
            else if (hero.StandardFrom == null) Bad("banners", b.Id, $"features {hero.Id}, which has no standardFrom. Players are told when it comes to the standard banner");
            else if (b.PromisedFrom == null) Bad("banners", b.Id, $"has no promisedFrom. The standardFrom of {hero.Id}, {hero.StandardFrom}, stands there too and stays when the banner is over, so that it never moves later");
            else if (!Moment.TryRead(b.PromisedFrom, out var promised)) Bad("banners", b.Id, $"promisedFrom {b.PromisedFrom} is no date");
            else if (Moment.TryRead(hero.StandardFrom, out var from) && b.EndsAt != null)
            {
                if (from > promised) Bad("banners", b.Id, $"features {hero.Id}, whose standardFrom {hero.StandardFrom} is later than the {b.PromisedFrom} that players were told");
                // The rules may change after it is over. What it promised does not.
                if (isOver) continue;
                if (from < promised) Bad("banners", b.Id, $"features {hero.Id}, whose standardFrom {hero.StandardFrom} is earlier than its promisedFrom. As long as it is open, players are told the first one, so both are the same");
                var (starts, last) = (Moment.TryRead(b.StartsAt ?? "", out var start) ? start : DateTimeOffset.MinValue, end.AddDays(rules.StandardAfterDays));
                // One that comes back is in the standard banner already. Nor does a banner that ends later than planned take the day back.
                if (from > last) Bad("banners", b.Id, $"features {hero.Id}, whose standardFrom is later than {rules.StandardAfterDays} days after the end, {last:yyyy-MM-dd'T'HH:mm:ss'Z'}");
                else if (from > starts && from < end) Bad("banners", b.Id, $"features {hero.Id}, which comes to the standard banner while this one is still open");
            }
        }
        // The free draw shows what the standard banner has, not whom a limited one sells. Whoever opens the Ascended tier decides anew what it gives.
        if (!AscensionIsClosed || tables.BannerTable.All.All(b => b.Kind != BannerKind.Standard)) return;
        var standard = tables.BannerTable.All.Where(b => b.Kind == BannerKind.Standard).SelectMany(b => b.Pool)
            .Concat(tables.UnitTable.All.Where(unit => Moment.TryRead(unit.StandardFrom ?? "", out var from) && from <= now).Select(unit => unit.Id)).ToHashSet(StringComparer.Ordinal);
        foreach (var id in config.Story.FirstSession.FreeSummon.Pool.Where(id => !standard.Contains(id) && tables.UnitTable.TryFindById(id, out _)))
            Bad("stages", "rules.firstSession.freeSummon", $"{id} is in the pool, but in no standard banner");
    }

    /// <summary>Is there one to which the hero of this limited banner can go? For one that has begun it has to be open now, whichever was there before.</summary>
    private bool HasStandard(Banner limited)
    {
        var first = Moment.TryRead(limited.StartsAt ?? "", out var start) && start > now ? start : now;
        return OpenBanners.Any(b => b is { Kind: BannerKind.Standard, EndsAt: null } && (b.StartsAt == null || Moment.TryRead(b.StartsAt, out var from) && from <= first));
    }

    /// <summary>Beside CheckBanner. What a closed one lacks is the reason why it is closed.</summary>
    private void CheckOdds(Banner b)
    {
        CheckTimes("banners", b.Id, "startsAt", b.StartsAt, "endsAt", b.EndsAt);
        if (b.SoftStepBp > 0 != b.SoftFrom > 0) Bad("banners", b.Id, "the chance rises only with both, softFrom and softStepBp");
        if (b.HardAt == null && b.Kind != BannerKind.Standard) Bad("banners", b.Id, "has no hardAt. Only a standard banner may be without a guarantee");
        if (b.Featured != null && b.Pool.Contains(b.Featured, StringComparer.Ordinal)) Bad("banners", b.Id, $"has {b.Featured} as the featured one and in the pool, so its chance would not be the one shown");
        if (b.Featured != null != b.FeaturedShareBp > 0) Bad("banners", b.Id, "needs both or none of featured and featuredShareBp");
        var rates = new Dictionary<Tier, int> { [Tier.Ascended] = b.RatesBp.Ascended, [Tier.Star5] = b.RatesBp.Star5, [Tier.Star4] = b.RatesBp.Star4, [Tier.Star3] = b.RatesBp.Star3 };
        if (rates.GetValueOrDefault(b.MultiFloor) == 0) Bad("banners", b.Id, $"promises {b.MultiFloor}, which has no chance");
        var kind = b.Kind == BannerKind.Equipment ? RewardKind.Equipment : RewardKind.Unit;
        var pool = PoolOf(b).Where(id => Exists(kind, id)).ToList();
        var (best, isHero) = BestOf(b);
        if (isHero && (b.Kind != BannerKind.Limited || b.FeaturedShareBp != Whole)) Bad("banners", b.Id, "ratesBp.hero is for a limited banner of units with a featuredShareBp of 10000: this line is its featured one and nobody else");
        // A closed one may wait for its hero.
        if (!(isHero && b.Closed != null) && b.Featured != null && Exists(kind, b.Featured) && TierOf(kind, b.Featured) != best) Bad("banners", b.Id, $"features {b.Featured}, which is {TierOf(kind, b.Featured)} and not of the best tier, {best}");
        if (!isHero && b.FeaturedShareBp == Whole && pool.Any(id => TierOf(kind, id) == best)) Bad("banners", b.Id, $"gives only the featured one of the tier {best}, so no other one of it may stand in the pool");
        foreach (var id in pool.Where(id => RateOf(b, kind, id) == 0)) Bad("banners", b.Id, $"{id} is in the pool, but its stars have no chance");
        if (b.Closed != null) return;

        if (b.Kind == BannerKind.Limited)
        {
            if (b.EndsAt == null) Bad("banners", b.Id, "a limited banner needs endsAt. If it is meant to wait, say why in \"closed\"");
            if (!isHero && pool.All(id => TierOf(kind, id) != best)) Bad("banners", b.Id, $"a limited banner needs other {best} units in the pool, for whoever does not get the featured one");
        }
        // Without those who join by a date: the banner has to have somebody on every day before, and the server makes it without them too.
        var there = pool.Where(id => b.Pool.Contains(id, StringComparer.Ordinal)).Select(id => TierOf(kind, id)).Concat(!isHero && b.Featured != null && b.FeaturedShareBp == Whole && Exists(kind, b.Featured) ? [TierOf(kind, b.Featured)] : []).ToHashSet();
        foreach (var (tier, rate) in rates.Where(line => line.Value > 0 && !there.Contains(line.Key))) Bad("banners", b.Id, $"{tier} has a chance of {rate}, but nothing in the pool");
    }

    private void Shops()
    {
        var numbers = config.Shops!;
        foreach (var currency in tables.CurrencyTable.All)
        {
            if (currency.Kind != CurrencyKind.Event && currency.Limit == null) Bad("shop", currency.Id, "limit: is missing");
            if (currency.Kind == CurrencyKind.Event && currency.Limit != null) Bad("shop", currency.Id, "nobody reads the limit of the currency of an event: what is left of it turns into gold");
        }
        long? LimitOf(Reward gain) => gain.Kind switch
        {
            RewardKind.Currency => tables.CurrencyTable.TryFindById(gain.Id ?? "", out var its) ? its.Limit : null,
            RewardKind.Material => tables.MaterialTable.TryFindById(gain.Id ?? "", out var its) ? its.Limit : null,
            _ => null,
        };
        var owners = tables.GameEventTable.All.Where(e => e.Shop != null).ToLookup(e => e.Shop!, StringComparer.Ordinal);
        Once("shop", "shops", tables.ShopRowTable.All.SelectMany(shop => shop.Lines).Select(line => line.Id));
        foreach (var shop in tables.ShopRowTable.All)
        {
            CheckTimes("shop", shop.Id, "opensAt", shop.OpensAt, "closesAt", shop.ClosesAt);
            var ofEvent = owners.Contains(shop.Id);
            if (ofEvent && (shop.OpensAt ?? shop.ClosesAt) != null) Bad("shop", shop.Id, "belongs to an event, and the event says when it is open");
            foreach (var line in shop.Lines)
            {
                CheckPrice("shop", line.Id, "price", line.Price);
                Once("shop", line.Id, line.Price.Select(cost => cost.Id));
                Once("shop", line.Id, line.Gives.Select(gain => gain.Id ?? gain.Kind.ToString()));
                foreach (var gain in line.Gives)
                {
                    if (gain.Kind is RewardKind.UnitPlaces or RewardKind.ItemPlaces)
                    {
                        if (gain.Id != null) Bad("shop", line.Id, "places in the box have no id");
                        var most = gain.Kind == RewardKind.UnitPlaces ? numbers.MostUnitPlaces : numbers.MostItemPlaces;
                        if (gain.Count > most) Bad("shop", line.Id, $"gives {gain.Count} places, and nobody can buy more than {most}");
                        continue;
                    }
                    CheckReward("shop", line.Id, gain);
                    if (LimitOf(gain) is { } held && gain.Count > held) Bad("shop", line.Id, $"gives {gain.Count} {gain.Id}, and nobody can hold more than {held}");
                    if (line.Price.Any(cost => cost.Kind == gain.Kind && cost.Id == gain.Id)) Bad("shop", line.Id, $"gives {gain.Id} and costs it");
                }
                if (line.Stock?.Per == StockPeriod.Event && !ofEvent) Bad("shop", line.Id, "has a stock for the event, but its shop belongs to no event");
                foreach (var good in line.Price.Select(cost => cost.Id).Concat(line.Gives.Select(gain => gain.Id ?? "")))
                    if (tables.CurrencyTable.TryFindById(good, out var found) && found.Kind == CurrencyKind.Event && !owners[shop.Id].Any(e => e.Currency == good))
                        Bad("shop", line.Id, $"{good} is the currency of an event, and this is not the shop of that event");
            }
        }
    }

    private void Events(EventNumbers numbers)
    {
        // What a player spends energy on must be worth more than what is bought with the currency for it.
        foreach (var stage in tables.StageTable.All.Where(s => s.Story != null && s.Energy > 0))
        {
            var gold = stage.Drops.SelectMany(id => tables.DropTable.TryFindById(id, out var drop) ? drop.Entries : [])
                .Where(line => line.Reward.Kind == RewardKind.Currency && tables.CurrencyTable.TryFindById(line.Reward.Id ?? "", out var its) && its.Kind == CurrencyKind.Gold).Sum(line => (long)line.Reward.Count * line.ChanceBp) / Whole;
            if (gold < (long)numbers.GoldWorthPerEnergy * stage.Energy) Bad("events", "rules.goldWorthPerEnergy", $"{numbers.GoldWorthPerEnergy} is more than the {gold} gold of {stage.Id} for {stage.Energy} energy, so an event would be the better place for gold");
        }
        foreach (var e in tables.GameEventTable.All)
        {
            foreach (var own in e.Stages) Need("events", e.Id, tables.StageTable.TryFindById(own.Stage, out _), $"stage \"{own.Stage}\"");
            Once("events", e.Id, e.Stages.Select(own => own.Stage));
            CheckTimes("events", e.Id, "startsAt", e.StartsAt, "endsAt", e.EndsAt);
            if (Moment.TryRead(e.EndsAt ?? "", out var end) && (DateTimeOffset.MaxValue - end).TotalDays < numbers.ShopDays) Bad("events", e.Id, $"endsAt {e.EndsAt} is too late: its shop would never close");
            if (e.Closed == null) CheckEvent(e, numbers);
        }
        // A closed one would close the shop for every day, or that of the event that runs.
        foreach (var e in tables.GameEventTable.All.Where(e => e is { Closed: not null, Shop: not null }))
        {
            if (OpenEvents.FirstOrDefault(other => other.Shop == e.Shop) is { } open) Bad("events", e.Id, $"has the shop {e.Shop}, and so has {open.Id}. A closed event closes its shop");
            else if (tables.ShopRowTable.TryFindById(e.Shop!, out var row) && !row.Lines.Any(line => line.Price.Any(cost => tables.CurrencyTable.TryFindById(cost.Id, out var its) && its.Kind == CurrencyKind.Event)))
                Bad("events", e.Id, $"is closed and names {e.Shop}, a shop for every day, which would be closed with it");
        }
        foreach (var (what, of) in new (string, Func<GameEvent, string?>)[] { ("shop", e => e.Shop), ("currency", e => e.Currency) })
            foreach (var twice in OpenEvents.Where(e => of(e) != null).GroupBy(of, StringComparer.Ordinal).Where(g => g.Count() > 1))
                Bad("events", twice.Last().Id, $"has the {what} {twice.Key}, and so has {twice.First().Id}. Each event needs one of its own");
    }

    private void CheckEvent(GameEvent e, EventNumbers numbers)
    {
        foreach (var (key, there) in new[] { ("template", e.Template != null), ("startsAt", e.StartsAt != null), ("endsAt", e.EndsAt != null), ("shop", e.Shop != null), ("currency", e.Currency != null), ("leftoverGold", e.LeftoverGold != null) })
            if (!there) Bad("events", e.Id, $"{key} is missing. If it is meant to wait, say why in \"closed\"");
        ShopRow? shop = null;
        if (e.Shop != null) Need("events", e.Id, tables.ShopRowTable.TryFindById(e.Shop, out shop), $"shop \"{e.Shop}\"");
        if (e.Currency != null) NeedCurrency("events", e.Id, "currency", e.Currency, CurrencyKind.Event);
        if (e.Unit != null) Need("events", e.Id, Exists(RewardKind.Unit, e.Unit), $"unit \"{e.Unit}\"");
        if (e.Template == EventForm.Unit)
        {
            if (e.Unit == null) Bad("events", e.Id, "a unit event needs a unit");
            if (e.CurrencyPerEnergy != null) Bad("events", e.Id, "currencyPerEnergy is for collection events, a unit event gives its currency only in its own stages");
            if (e.Stages.Any(own => own.Currency == null)) Bad("events", e.Id, "each of its stages needs the currency that one win gives");
            var (levels, bosses) = (e.Stages.Count(own => !own.CoopBoss), e.Stages.Count(own => own.CoopBoss));
            // What is over stays as it was, also when the rules change (ShopContent, EventBook).
            if (!IsOver(e) && (levels, bosses) != (numbers.UnitLevels, numbers.UnitBosses)) Bad("events", e.Id, $"has {levels} levels and {bosses} co-op bosses, the rules say {numbers.UnitLevels} and {numbers.UnitBosses}");
        }
        else if (e.Template == EventForm.Collection)
        {
            if (e.CurrencyPerEnergy == null) Bad("events", e.Id, "a collection event needs currencyPerEnergy");
            if (e.Unit != null || e.Stages.Count > 0) Bad("events", e.Id, "a collection event has no unit and no stages of its own");
            if (shop != null && shop.Lines[^1] is not { Stock: null, Price: [{ } cost], Gives: [{ Kind: RewardKind.Currency, Id: "gold" }] } || shop != null && shop.Lines[^1].Price[0].Id != e.Currency)
                Bad("events", e.Id, $"the last line of {e.Shop} must be gold without end for its currency, so that nothing is left over");
        }
    }

    /// <summary>Those after its last day are no longer compared with the numbers of today.</summary>
    private bool IsOver(GameEvent e) => Moment.TryRead(e.EndsAt ?? "", out var end) && end <= now;

    /// <summary>The tier of the best thing that it gives, and whether that is its hero alone.</summary>
    private static (Tier Tier, bool IsHero) BestOf(Banner b) => b.RatesBp switch
    {
        { Hero: > 0 } => (Tier.Star5, true),
        { Ascended: > 0 } => (Tier.Ascended, false),
        { Star5: > 0 } => (Tier.Star5, false),
        { Star4: > 0 } => (Tier.Star4, false),
        _ => (Tier.Star3, false),
    };

    private void CheckTimes(string file, string id, string from, string? start, string to, string? end)
    {
        var (first, last) = (Read(from, start), Read(to, end));
        if (first >= last) Bad(file, id, $"{to} {end} is not after {from} {start}");

        DateTimeOffset? Read(string key, string? text)
        {
            if (text == null) return null;
            if (Moment.TryRead(text, out var moment)) return moment;
            Bad(file, id, $"{key} {text} is no date");
            return null;
        }
    }

    private Tier TierOf(RewardKind kind, string id) => kind == RewardKind.Unit
        ? PulledAs(tables.UnitTable.FindById(id))
        : tables.EquipmentTable.FindById(id).Stars switch { 5 => Tier.Star5, 4 => Tier.Star4, _ => Tier.Star3 };
}
