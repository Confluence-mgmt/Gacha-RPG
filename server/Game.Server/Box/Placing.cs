using Game.Config;
using Game.Contracts;
using Game.Server.Wallet;

namespace Game.Server.Box;

/// <summary>One thing, or one line of goods, and where it goes.</summary>
/// <param name="As">Never GoodsInMail here: goods always fit.</param>
/// <param name="Tokens">When it is a duplicate that becomes tokens.</param>
/// <param name="FromMail">The mail that is being claimed. Null: it is given directly.</param>
internal sealed record Placed(Gift Gift, ReceivedAs As, int Tokens, long? FromMail);

/// <summary>
/// Decides what goes into the box, what into the mail and what becomes tokens. No database in here. Read under the player's
/// lock what there is, then ask once for everything that is given: it counts the places down as it goes.
/// </summary>
/// <param name="unitsFree">Below zero when the places were made fewer later.</param>
/// <param name="mostBreaks">For each kind of unit in the box, the breaks of the copy that has most.</param>
/// <param name="held">For Claim: how much there is of each of the goods.</param>
internal sealed class Placing(
    GameConfig config, BoxRules rules, int unitsFree, int itemsFree, IReadOnlyDictionary<string, int> mostBreaks, IReadOnlyDictionary<string, long>? held = null)
{
    private Dictionary<string, long> goods = new(held ?? new Dictionary<string, long>(), StringComparer.Ordinal);

    /// <summary>What does not fit goes to the mail.</summary>
    public List<Placed> Give(IEnumerable<Gift> gifts) => Place(gifts, null);

    /// <summary>All of it, or null and nothing is counted.</summary>
    public List<Placed>? Claim(IEnumerable<Gift> gifts, long mail)
    {
        var before = (unitsFree, itemsFree, goods);
        var placed = Place(gifts, mail);
        if (!placed.Exists(p => p.As is ReceivedAs.UnitInMail or ReceivedAs.ItemInMail) && CountGoods(placed)) return placed;
        (unitsFree, itemsFree, goods) = before;
        return null;
    }

    /// <summary>False when a balance would become more than can be counted. The wallet would then refuse all mails together.</summary>
    private bool CountGoods(List<Placed> placed)
    {
        goods = new(goods, StringComparer.Ordinal);
        foreach (var amount in Amounts(rules, placed))
        {
            var has = goods.GetValueOrDefault(amount.Item);
            if (has > long.MaxValue - amount.Count) return false;
            goods[amount.Item] = has + amount.Count;
        }
        return true;
    }

    /// <summary>What the wallet has to give for these.</summary>
    public static IEnumerable<Amount> Amounts(BoxRules rules, List<Placed> placed) =>
    [
        .. placed.Where(p => p.As == ReceivedAs.Goods).Select(p => new Amount(p.Gift.Id, p.Gift.Count)),
        .. placed.Where(p => p.As == ReceivedAs.UnitAsTokens).Select(p => new Amount(rules.DupeToken, p.Tokens)),
    ];

    private List<Placed> Place(IEnumerable<Gift> gifts, long? mail)
    {
        var placed = new List<Placed>();
        foreach (var gift in gifts.Where(gift => gift.Count > 0))
        {
            if (gift.Kind == GiftKind.Goods) placed.Add(new(gift, ReceivedAs.Goods, 0, mail));
            else if (gift.Kind == GiftKind.Unit) placed.Add(PlaceUnit(gift, mail));
            else
            {
                var one = Gift.Item(gift.Id, 1, new(gift.Level, gift.Breaks));
                for (var i = 0; i < gift.Count; i++)
                    placed.Add(new(one, Fits(ref itemsFree) ? ReceivedAs.Item : ReceivedAs.ItemInMail, 0, mail));
            }
        }
        return placed;
    }

    /// <summary>Tokens as soon as one copy has every break it can ever have. They need no place.</summary>
    private Placed PlaceUnit(Gift gift, long? mail)
    {
        if (mostBreaks.TryGetValue(gift.Id, out var breaks))
        {
            var type = config.Tables.UnitTable.FindById(gift.Id).Tier;
            var line = rules.Duplicates.Single(line => line.Type == type);
            if (breaks >= line.LastBreak) return new(gift, ReceivedAs.UnitAsTokens, line.Tokens, mail);
        }
        return new(gift, Fits(ref unitsFree) ? ReceivedAs.Unit : ReceivedAs.UnitInMail, 0, mail);
    }

    private static bool Fits(ref int free)
    {
        if (free <= 0) return false;
        free--;
        return true;
    }
}
