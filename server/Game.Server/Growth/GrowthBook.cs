using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Wallet;

namespace Game.Server.Growth;

/// <summary>The rules of growing with the units of one config, and what a screen shows of them. Adds no rule: it only asks UnitGrowth.</summary>
public sealed class GrowthBook
{
    private static readonly ConditionalWeakTable<GameConfig, GrowthBook> Books = [];

    private readonly GrowthTerms terms;
    private readonly Dictionary<string, GrowthUnit> kinds;
    private readonly byte[] rulesText;

    /// <exception cref="ArgumentException">The rules or a unit are broken.</exception>
    public GrowthBook(GrowthTerms terms, GameConfig config)
    {
        this.terms = terms;
        Rules = new(terms.Rules, terms.Luck.Fuse);
        kinds = config.Tables.UnitTable.All.ToDictionary(unit => unit.Id, unit => new GrowthUnit(
            unit.Id, GrowthTerms.TierOf(unit.Tier), GrowthTerms.ElementOf(unit.Element), new(unit.Stats90.Hp, unit.Stats90.Atk, unit.Stats90.Def),
            terms.Fragment(unit), terms.Farmed(unit)), StringComparer.Ordinal);
        foreach (var kind in kinds.Values) Rules.Check(kind);
        // Nobody could have these, and each step that needs one would be refused for ever.
        if (kinds.Count > 0 && UnknownItems(config) is { Count: > 0 } missing)
            throw new ArgumentException($"Units cannot grow fully: the config has no currency or material {string.Join(", ", missing)}", nameof(terms));
        rulesText = JsonSerializer.SerializeToUtf8Bytes(new { terms.Rules, terms.Luck });
    }

    public UnitGrowth Rules { get; }

    /// <summary>One for each config: working out all levels takes a while.</summary>
    public static GrowthBook Of(GameConfig config) => Books.GetValue(config, c => new(GrowthTerms.From(c), c));

    /// <summary>With what the content says about it.</summary>
    public OwnedUnit Owned(BoxUnit unit) => new(
        unit.Id, kinds.GetValueOrDefault(unit.Unit) ?? throw new InvalidOperationException($"A player has the unit \"{unit.Unit}\", which is not in the config"),
        unit.State, unit.Locked, unit.Equipped, unit.InTeam);

    /// <summary>
    /// Stands for what the player saw: the rules, and of each unit its content and how far it has grown. The way of ETag and If-Match
    /// (RFC 9110, 13.1.1). It protects no secret, a wrong one is only refused. Not the lock, the team and what is worn: a duplicate
    /// with one of these is refused with a code of its own.
    /// </summary>
    public string Mark(params OwnedUnit[] units)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(rulesText);
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(units.Select(unit => new { unit.Id, unit.Kind, unit.State })));
        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, 8));
    }

    /// <param name="shown">The unit as the reply shows it.</param>
    public GrowthInfo Show(BoxUnit shown, Func<string, long> held)
    {
        var unit = Owned(shown);
        var state = unit.State;
        var cap = Rules.LevelCapOf(state.Tier);
        return new()
        {
            Unit = shown.ToInfo(),
            Seen = Mark(unit),
            Stats = Show(Rules.StatsOf(unit.Kind, state)),
            LevelCap = cap,
            XpToNextLevel = state.Level < cap ? Rules.XpTo(state, state.Level + 1) : 0,
            XpFromItems = Rules.XpTo(state, Rules.ItemLevelCapOf(state.Tier)),
            MaxBreaks = Rules.MaxBreaksOf(state.Tier),
            MaxLuck = terms.Luck.CapOf(UnitGrowth.StarsOf(state.Tier), unit.Kind.Farmed),
            BoostRoom = Show(Rules.BoostRoom(state)),
            NextTier = NextTier(unit, held),
            Stone = Price(Rules.LimitBreakWithStone(unit, held), held),
            // Asked with a free duplicate that there is not.
            TokensForDuplicate = (int)(Rules.TradeDuplicate(unit, new(unit.Id - 1, unit.Kind, state)).Change?.Gives[0].Count ?? 0),
            MostAtOnce = Rules.MostAtOnce(unit),
            XpItems = [.. terms.Rules.XpItems.Select(item => new XpItemInfo { Item = item.Id, Xp = Rules.XpOf(item, unit.Kind), Have = held(item.Id) })],
            BoostItems = [.. terms.Rules.BoostItems.Select(item => new BoostItemInfo { Item = item.Id, Adds = Show(item.Adds), Have = held(item.Id) })],
        };
    }

    public static StatsInfo Show(UnitStats stats) => new() { Hp = stats.Hp, Atk = stats.Atk, Def = stats.Def };

    /// <summary>Items that a step asks for or gives and that the config does not have.</summary>
    private IReadOnlyList<string> UnknownItems(GameConfig config)
    {
        var rules = terms.Rules;
        var prices = rules.Tiers.SelectMany(tier => tier.Ways).SelectMany(way => way).SelectMany(cost => (IEnumerable<string>)
            (cost.OfUnit ? kinds.Values.Select(kind => kind.Fragment).OfType<string>() : cost.ByElement?.Values ?? [cost.Item!]));
        return [.. rules.XpItems.Select(item => item.Id).Concat(rules.BoostItems.Select(item => item.Id)).Concat([rules.BreakStone, rules.DupeToken]).Concat(prices)
            .Distinct(StringComparer.Ordinal).Where(item => !WalletItems.IsKnown(config, item))];
    }

    private TierStep? NextTier(OwnedUnit unit, Func<string, long> held)
    {
        // Before its cap the rules would only say that the level is too low. So ask about the unit as it will be there.
        var cap = Rules.LevelCapOf(unit.State.Tier);
        if (unit.State.Level < cap) unit = unit with { State = unit.State with { Level = cap, Xp = 0 } };
        foreach (var (call, step) in ((TierCall, Func<OwnedUnit, Func<string, long>, int, GrowthAnswer>)[])
            [(TierCall.Evolve, Rules.Evolve), (TierCall.Awaken, Rules.Awaken), (TierCall.Ascend, Rules.Ascend)])
        {
            var ways = new List<PriceInfo>();
            while (Price(step(unit, held, ways.Count), held) is { } way) ways.Add(way);
            if (ways.Count > 0) return new() { Call = call, Level = cap, Ways = [.. ways] };
        }
        return null;
    }

    /// <summary>Null when it is refused for anything but missing items.</summary>
    private static PriceInfo? Price(GrowthAnswer answer, Func<string, long> held) => answer.Shown is not { } shown ? null : new()
    {
        Needs = [.. shown.Costs.Select(cost => new NeedInfo
        {
            Item = cost.Item,
            Count = cost.Count,
            Have = held(cost.Item),
            Missing = answer.Missing.FirstOrDefault(missing => missing.Item == cost.Item)?.Count ?? 0,
        })],
        StatsAfter = Show(shown.StatsAfter),
    };
}
