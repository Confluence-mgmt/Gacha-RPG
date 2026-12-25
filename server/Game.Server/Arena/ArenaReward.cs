using Game.Config;
using Game.Contracts;
using Game.Server.Box;

namespace Game.Server.Arena;

/// <summary>From an amount of the rules to a gift of the box. An id of a unit or a piece of equipment gives that.</summary>
internal static class ArenaReward
{
    public static Gift[] Gifts(GameConfig config, IEnumerable<ItemAmount> amounts) => [.. amounts.Select(line =>
        config.Tables.EquipmentTable.TryFindById(line.Item, out _) ? Gift.Item(line.Item, checked((int)line.Count)) : Gift.Goods(line.Item, line.Count))];

    public static ItemCount[] Counts(IEnumerable<ItemAmount> amounts) => [.. amounts.Select(line => new ItemCount { Item = line.Item, Count = line.Count })];

    /// <exception cref="ArgumentException">The config does not know one of them.</exception>
    public static void Check(GameConfig config, ArenaRules rules)
    {
        IEnumerable<IReadOnlyList<ItemAmount>> all =
        [
            rules.BeginnerWinReward, rules.FighterWinReward, rules.MasterWinReward, rules.HouseWinReward, rules.WeakWinReward, rules.FirstMasterReward, rules.BeginnerSeasonReward,
            .. rules.Ranks.SelectMany(rank => new[] { rank.FirstReward, rank.SeasonReward }), .. rules.Places.Select(line => line.Reward),
        ];
        foreach (var gift in all.SelectMany(list => Gifts(config, list)))
            if (gift.Problem(config) is { } problem) throw new ArgumentException($"The Arena gives something that it cannot give: {problem}");
    }
}
