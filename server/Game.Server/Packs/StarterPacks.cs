using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Summon;
using Game.Server.Wallet;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Packs;

/// <summary>The Starter Pack, once for each player whatever becomes of it: crystals, materials and a ticket for one unit out of a list.</summary>
public sealed class StarterPacks(GameConfig config, PlayerWallet wallet, PlayerBox box, SummonTerms terms, SummonDice dice, TimeProvider clock) : IOfferGoods
{
    private const string Reason = "Packs.StarterPack";

    public OfferKind Kind => OfferKind.StarterPack;

    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => checked(offer.Gives.Where(IsCrystals).Sum(gain => (long)gain.Count) * pieces);

    /// <summary>Two pieces in one purchase are one too many as well.</summary>
    public async Task<bool> IsOneTooManyAsync(Func<string, NpgsqlCommand> command, int pieces, CancellationToken cancel) =>
        pieces > 1 || await PackRows.StarterAsync(command, cancel) != null;

    public async Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble)
    {
        await PackRows.AddStarterAsync(change, payment, offer.Id);
        if (CrystalsOf(offer, pieces, isDouble) is > 0 and var crystals) await wallet.GivePaidCrystalsAsync(change, request, Reason, crystals);
        await box.GiveAsync(change, request, Reason, [.. offer.Gives.Where(gain => !IsCrystals(gain)).Select(gain => Gift.Goods(gain.Id!, gain.Count))]);
    }

    /// <summary>All the crystals. Materials and a unit that was chosen stay. One ticket has no parts, so it goes only with all of the money.</summary>
    public async Task<long> RefundAsync(Change change, RefundedPurchase purchase)
    {
        await PackRows.TakeBackStarterAsync(change, purchase.Payment, purchase.Share.IsAll);
        return purchase.Crystals;
    }

    public async Task<Received> UseTicketAsync(Change change, IChangeRequest request, string unit)
    {
        var pack = await PackRows.StarterAsync(change.Command, change.Cancel);
        if (pack?.Unit != null) throw Refused(PacksErrorCodes.TicketUsed);
        if (pack is null or { TakenBack: true }) throw Refused(PacksErrorCodes.NoTicket);
        if (!UnitsOf(pack.Offer).Contains(unit, StringComparer.Ordinal)) throw Refused(PacksErrorCodes.NotOffered);
        await PackRows.UseTicketAsync(change, unit, clock.GetUtcNow());
        // As one from a summon, also its first Luck.
        return await box.GiveAsync(change, request, "Packs.UseTicket",
            [Gift.Unit(unit, terms.StartLuckLowest + dice.Below(terms.StartLuckHighest - terms.StartLuckLowest + 1))]);
    }

    /// <summary>Who has none sees what the one for sale would offer.</summary>
    internal TicketInfo ToInfo(StarterRow? pack)
    {
        var offer = pack?.Offer ?? config.Tables.MoneyOfferTable.All.FirstOrDefault(one => one.Kind == Kind && one.Closed == null)?.Id ?? "";
        return new()
        {
            State = pack switch { null => TicketState.None, { Unit: not null } => TicketState.Used, { TakenBack: true } => TicketState.TakenBack, _ => TicketState.Ready },
            Offer = offer,
            Units = UnitsOf(offer),
            Chosen = pack?.Unit,
        };
    }

    /// <summary>An offer never changes what it gives and never leaves the config, a closed one neither (config/schemas/money.schema.json).</summary>
    private string[] UnitsOf(string offer) => config.Tables.MoneyOfferTable.TryFindById(offer, out var its) ? [.. its.ChoiceOf] : [];

    private static bool IsCrystals(Reward gain) => gain is { Kind: RewardKind.Currency, Id: WalletItems.Crystals };

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
