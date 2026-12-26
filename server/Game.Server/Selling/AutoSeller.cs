using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Switches;
using Game.Server.Wallet;

namespace Game.Server.Selling;

/// <summary>
/// Puts what a won battle or a won room brought where it belongs, and sells the copies that the player wants sold (ruling R61). Whoever gives
/// anything else, such as the mail, a shop or a goal, calls PlayerBox and never this. So nothing of theirs can be sold by itself.
/// </summary>
public sealed class AutoSeller(GameConfig live, SellingTerms terms, DropBook book, PlayerBox box, PlayerWallet wallet)
{
    /// <summary>The reason in the ledger. Stored: never rename it.</summary>
    private const string Sold = "Selling.Auto";

    /// <param name="reason">Of what is not sold: a fixed name, best the name of the call.</param>
    /// <param name="config">The one that the fight began with.</param>
    /// <param name="stage">Its id there.</param>
    /// <param name="drops">What the stage dropped: StageRoll.Gifts, as they are. All of them can be given with the live config.</param>
    /// <param name="rewards">What else comes with the win. Never sold.</param>
    /// <returns>Both for the reply. Sold is null when nothing was. Received.Balances already hold the gold.</returns>
    public Task<(Received Received, AutoSold? Sold)> PlaceAsync(
        Change change, IChangeRequest request, string reason, GameConfig config, string stage, IReadOnlyCollection<Gift> drops, IReadOnlyCollection<Gift> rewards) =>
        change.MustSucceedAsync(async () =>
        {
            var kinds = await KindsToSellAsync(change, config, stage, drops);
            Gift[] sale = [.. drops.Where(gift => IsNew(gift) && kinds.Contains(gift.Id))];
            if (sale.Length == 0) return (await box.GiveAsync(change, request, reason, [.. drops, .. rewards]), (AutoSold?)null);

            AutoSoldLine[] lines = [.. sale.GroupBy(gift => gift.Id, StringComparer.Ordinal).Select(same =>
            {
                var (stars, count) = (StarsOf(same.Key), checked((int)same.Sum(gift => gift.Count)));
                return new AutoSoldLine { Item = same.Key, Stars = stars, Count = count, Gold = (long)terms.GoldFor(stars) * count };
            })];
            var sold = new AutoSold { Items = lines, Gold = lines.Sum(line => line.Gold) };
            var paid = await wallet.GiveAsync(change, request, Sold, new Amount(WalletItems.Gold, sold.Gold));
            var received = await box.GiveAsync(change, request, reason, [.. drops.Where(gift => !IsNew(gift) || !kinds.Contains(gift.Id)), .. rewards]);
            // The box came last, so where both name something it is right.
            received.Balances.Items = [.. received.Balances.Items, .. paid.Items.Where(own => received.Balances.Items.All(its => its.Item != own.Item))];
            return (received, sold);
        });

    /// <summary>Off for whoever never chose.</summary>
    internal static async Task<AutoSell> ChoiceAsync(Source source)
    {
        await using var read = source.Command("SELECT three_stars, four_stars FROM selling_choices WHERE player_id = @me");
        await using var row = await read.ExecuteReaderAsync(source.Cancel);
        return await row.ReadAsync(source.Cancel) ? new() { ThreeStars = row.GetBoolean(0), FourStars = row.GetBoolean(1) } : new();
    }

    /// <summary>The ids of the items whose copies are sold in this win.</summary>
    private async Task<HashSet<string>> KindsToSellAsync(Change change, GameConfig config, string stage, IReadOnlyCollection<Gift> drops)
    {
        // What drops in an event is there for a while only.
        if (IsOfAnEvent(config, stage) || IsOfAnEvent(live, stage)) return [];
        // The main item comes for sure after enough clears. Nobody can see on it whether this one did, so none of them is sold.
        var main = book.TermsOf(config).Of(config.Tables.StageTable.FindById(stage)).MainItem;
        string[] kinds = [.. drops.Where(gift => IsNew(gift) && gift.Id != main && StarsOf(gift.Id) is 3 or 4).Select(gift => gift.Id).Distinct(StringComparer.Ordinal)];
        if (kinds.Length == 0) return [];

        var choice = await ChoiceAsync(new(change.Command, change.Cancel));
        kinds = [.. kinds.Where(kind => StarsOf(kind) == 3 ? choice.ThreeStars : choice.FourStars)];
        if (kinds.Length == 0) return [];
        // The end of a fight stays open whatever is switched off. The selling in it does not, and then the items just come.
        if (await SwitchStore.FirstAsync(change.Command, [SwitchKey.All, new(SwitchKinds.Feature, "Selling")], change.Cancel) is not null) return [];

        // What the box has before this win. A kind that is new comes, also when it drops twice at once.
        await using var read = change.Command("SELECT DISTINCT item FROM equipment WHERE player_id = @me AND item = ANY(@kinds)");
        read.Parameters.AddWithValue("kinds", kinds);
        var has = new HashSet<string>(StringComparer.Ordinal);
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        while (await row.ReadAsync(change.Cancel)) has.Add(row.GetString(0));
        return has;
    }

    /// <summary>An item as it drops, with nothing done to it.</summary>
    private static bool IsNew(Gift gift) => gift is { Kind: GiftKind.Item, Count: > 0, Level: 1, Breaks: 0 };

    private int StarsOf(string item) => live.Tables.EquipmentTable.FindById(item).Stars;

    private static bool IsOfAnEvent(GameConfig config, string stage) => config.Tables.GameEventTable.All.Any(one => one.Stages.Contains(stage, StringComparer.Ordinal));
}
