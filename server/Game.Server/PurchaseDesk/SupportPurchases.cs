using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Grpc.Core;
using Npgsql;

namespace Game.Server.PurchaseDesks;

/// <summary>What support does with purchases. Each has its line in the log, a refused one too. No call of a player leads here.</summary>
internal sealed class SupportPurchases(
    NpgsqlDataSource database, ChangeHandler changes, SeenPurchases purchases, Stores stores, PurchaseDesk desk, ClosingJob closings, RefundJob refunds, StoreMoments moments, AdminJob job, TimeProvider clock,
    ILogger<SupportPurchases> log)
{
    public const int LongestOrder = 64;

    /// <summary>Google's order numbers begin with it, also on the receipt.</summary>
    private const string OfGoogle = "GPA.";

    /// <summary>By the number on a receipt. Only the store knows which purchase that is, and what was typed goes into no log.</summary>
    public async Task<(string? Refused, IReadOnlyList<SeenPurchase> Found)> FindAsync(AdminWho who, string? typed, CancellationToken cancel)
    {
        var order = typed?.Trim().ToUpperInvariant() ?? "";
        var (refused, found) = IsOrder(order) ? await LookAsync(order, cancel) : ("bad_order", []);
        if (refused != null) await job.RecordAsync(who, new("purchase.find", refused));
        foreach (var one in found) await job.RecordAsync(who, new("purchase.find", Player: one.Player) { About = one.Id });
        return (refused, found);
    }

    /// <summary>
    /// Gives a held purchase to the account that it is held for, through the same booking as any other: the store is asked anew, the first
    /// double, the monthly count and the word to the store are as always, and so are age and country.
    /// </summary>
    /// <returns>Why not, or null and how many crystals it gave.</returns>
    public async Task<(string? Refused, long Crystals)> GiveAsync(AdminWho who, Guid purchase)
    {
        const string Action = "purchase.give";
        SeenPurchase? held = null;
        try
        {
            held = await purchases.FindAsync(purchase, CancellationToken.None) ?? throw new NotGivenException("no_purchase");
            if (held.Step != PaymentStep.Held) throw new NotGivenException("not_held");
            if (held.Why == WhyHeld.AccountGone) throw new NotGivenException("no_player");
            var asked = await moments.NowAsync(CancellationToken.None);
            var says = await AskAsync((await purchases.KeyAsync(purchase, CancellationToken.None))!); // before the change, which may ask nobody outside
            if (says.State != StoreState.Paid) throw new NotGivenException("held_not_paid");
            // As when a phone brings it: kept before the booking, so that no crash gives the whole of what was partly paid back.
            await refunds.HearAsync(says, asked, always: false, CancellationToken.None);

            var isFirst = false;
            var crystals = await changes.RunForJobAsync($"Admin.GivePurchase.{purchase}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), held.Player, async (change, request) =>
            {
                isFirst = true;
                if (await PurchaseRows.PaymentAsync(change.Command, says.Key, change.Cancel) is not { Step: PaymentStep.Held }) throw new NotGivenException("not_held");
                var receipt = await desk.BookAsync(change, null, request, says, bySupport: true);
                // Thrown, so that nothing of it stays: it is held as before.
                if (receipt.Outcome != PurchaseOutcome.Given) throw new NotGivenException(WhyNot((await PurchaseRows.PaymentAsync(change.Command, says.Key, change.Cancel))?.Why));
                await AdminJob.NoteAsync(change.Command, who, new(Action, Player: held.Player) { About = purchase }, change.Cancel);
                return receipt.Crystals;
            }, CancellationToken.None);
            if (!isFirst) throw new NotGivenException("not_held"); // the answer of somebody who was faster
            closings.Wake();
            refunds.Wake();
            return (null, crystals);
        }
        catch (NotGivenException e)
        {
            return await RefuseAsync(e.Why);
        }
        catch (RefusedException e)
        {
            return await RefuseAsync(e.Status == StatusCode.FailedPrecondition && held is { Sandbox: true } ? "held_sandbox" : "try_again");
        }

        async Task<(string?, long)> RefuseAsync(string why)
        {
            await job.RecordAsync(who, new(Action, why, held?.Player) { About = held?.Id });
            return (why, 0);
        }
    }

    /// <summary>From now on what this account buys in the sandbox counts, without money.</summary>
    public Task<string?> MarkAsync(AdminWho who, Guid? player) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "tester.mark";
        // The player's lock first, or a deletion of the account at this moment would leave the mark behind.
        if (player is not { } tester || !await NameDesks.HoldAsync(command, tester, cancel)) return new(Action, "no_player");
        await using var mark = command("INSERT INTO purchase_testers (player_id) VALUES (@player) ON CONFLICT DO NOTHING");
        mark.Parameters.AddWithValue("player", tester);
        return new(Action, await mark.ExecuteNonQueryAsync(cancel) == 1 ? "" : "tester_already", tester);
    });

    /// <summary>What was given before stays.</summary>
    public Task<string?> EndAsync(AdminWho who, Guid player) => job.ActAsync(who, async (command, cancel) =>
    {
        await using var end = command("DELETE FROM purchase_testers WHERE player_id = @player");
        end.Parameters.AddWithValue("player", player);
        return await end.ExecuteNonQueryAsync(cancel) == 1 ? new("tester.end", Player: player) : new("tester.end", "no_tester");
    });

    public async Task<IReadOnlyList<(Guid Player, DateTimeOffset MarkedAt)>> TestersAsync(CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT player_id, marked_at FROM purchase_testers ORDER BY marked_at DESC, player_id");
        var testers = new List<(Guid, DateTimeOffset)>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) testers.Add((row.GetGuid(0), row.GetFieldValue<DateTimeOffset>(1)));
        return testers;
    }

    private async Task<(string? Refused, IReadOnlyList<SeenPurchase> Found)> LookAsync(string order, CancellationToken cancel)
    {
        IReadOnlyList<StoreKey> keys;
        var name = order.StartsWith(OfGoogle, StringComparison.Ordinal) ? PurchaseStore.Google : PurchaseStore.Apple;
        try
        {
            keys = await stores.AskAsync(name, (store, limit) => store.FindOrderAsync(order, limit), cancel);
        }
        catch (StoreAwayException e)
        {
            log.LogWarning(e, "{Store} could not be asked about an order number", name);
            return ("store_away", []);
        }
        if (keys.Count == 0) return ("no_order", []);
        var found = new List<SeenPurchase>();
        foreach (var key in keys)
            if (await purchases.FindAsync(key, cancel) is { } one) found.Add(one);
        return (found.Count == 0 ? "order_not_here" : null, found);
    }

    private async Task<StorePurchase> AskAsync(StoreKey key)
    {
        try
        {
            var says = await stores.AskAsync(key.Store, (store, limit) => store.CheckKnownAsync(key, limit), CancellationToken.None) ?? throw new NotGivenException("held_not_paid");
            return says.Key == key && says.IsSane(key.Store) ? says : throw new StoreAwayException($"{key.Store} said something that makes no sense");
        }
        catch (StoreAwayException e)
        {
            log.LogWarning(e, "{Store} could not be asked about a held purchase, so it was not given", key.Store);
            throw new NotGivenException("store_away");
        }
    }

    /// <summary>Not "." and "..": in an address those are steps.</summary>
    private static bool IsOrder(string order) => order.Length is > 0 and <= LongestOrder && order.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-') && order.Any(char.IsAsciiLetterOrDigit);

    private static string WhyNot(WhyHeld? why) => why switch
    {
        WhyHeld.AccountGone => "no_player",
        WhyHeld.NoGoods => "held_no_goods",
        WhyHeld.NotAllowed => "held_not_allowed",
        WhyHeld.NotKnownYet => "held_not_known",
        WhyHeld.OnlyOnce => "held_only_once",
        _ => "held_product",
    };

    /// <param name="why">A word of the log.</param>
    private sealed class NotGivenException(string why) : Exception
    {
        public string Why => why;
    }
}
