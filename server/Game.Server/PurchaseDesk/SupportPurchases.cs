using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Grpc.Core;
using Npgsql;

namespace Game.Server.PurchaseDesks;

/// <param name="Pulled">So many pulls were made for it.</param>
/// <param name="PartIsBack">The store had paid a part back before. That share goes right after.</param>
internal sealed record GivenPurchase(long Crystals, int Pulled, bool PartIsBack);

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
    /// <returns>Why not, or null and what became of it.</returns>
    public async Task<(string? Refused, GivenPurchase? Given)> GiveAsync(AdminWho who, Guid purchase)
    {
        const string Action = "purchase.give";
        SeenPurchase? held = null;
        try
        {
            held = await purchases.FindAsync(purchase, CancellationToken.None) ?? throw new NotGivenException("no_purchase");
            if (held.Step != PaymentStep.Held) throw new NotGivenException("not_held");
            if (held.IsGone || held.Why == WhyHeld.AccountGone) throw new NotGivenException("held_account_gone");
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
            // What the store had said of a refund before counts from now on, so a part of it goes again.
            return (null, new(crystals, (await purchases.FindAsync(purchase, CancellationToken.None))?.Pulled ?? 0, says.PaidBack > 0 || says.PiecesLeft != null));
        }
        catch (NotGivenException e)
        {
            return await RefuseAsync(e.Why);
        }
        catch (RefusedException e)
        {
            return await RefuseAsync(e.Status == StatusCode.FailedPrecondition && held is { Sandbox: true } ? "held_sandbox" : "held_broke");
        }
        catch (Exception e)
        {
            log.LogError(e, "Held purchase {Purchase} could not be given to {Player}", purchase, held?.Player);
            // It may have gone at this very moment.
            return await RefuseAsync(await IsGoneAsync() ? "held_account_gone" : "held_broke");
        }

        async Task<bool> IsGoneAsync() => (await purchases.FindAsync(purchase, CancellationToken.None))?.IsGone == true;

        async Task<(string?, GivenPurchase?)> RefuseAsync(string why)
        {
            await job.RecordAsync(who, new(Action, why, held?.Player) { About = held?.Id });
            return (why, null);
        }
    }

    /// <summary>
    /// Puts a held one away of which the store says that it is over, or that it does not know it any more. Nothing was given. The row stays as it was, so if the
    /// store calls it paid after all, whoever brings it then has it judged anew. The line in the log says what the store said.
    /// </summary>
    /// <returns>Why not, or null and what the store said.</returns>
    public async Task<(string? Refused, WhyClosed Said)> CloseAsync(AdminWho who, Guid purchase)
    {
        const string Action = "purchase.close";
        SeenPurchase? held = null;
        try
        {
            held = await purchases.FindAsync(purchase, CancellationToken.None) ?? throw new NotGivenException("no_purchase");
            if (!held.CanBeClosed) throw new NotGivenException("not_held");
            var asked = await moments.NowAsync(CancellationToken.None);
            var says = await LookAsync((await purchases.KeyAsync(purchase, CancellationToken.None))!);
            if (says is { State: not StoreState.Over }) throw new NotGivenException("held_still_paid");
            // The player reads in the own list that the money went back. One that the store forgot says nothing of the kind.
            if (says != null && !await refunds.HearAsync(says, asked, always: true, CancellationToken.None)) throw new NotGivenException("held_broke");
            var why = says == null ? WhyClosed.StoreForgot : WhyClosed.StoreOver;
            return (await job.ActAsync(who, async (command, cancel) =>
            {
                await using var close = command("UPDATE purchase_payments SET closed_at = @now, closed_why = @why WHERE id = @id AND step = 2 AND closed_at IS NULL");
                close.Parameters.AddWithValue("id", purchase);
                close.Parameters.AddWithValue("why", (short)why);
                close.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
                var isDone = await close.ExecuteNonQueryAsync(cancel) == 1; // else somebody was faster
                return new(Action, isDone ? why == WhyClosed.StoreForgot ? "store_forgot" : "store_over" : "not_held", held.Player) { Done = isDone, About = purchase };
            }), why);
        }
        catch (NotGivenException e)
        {
            await job.RecordAsync(who, new(Action, e.Why, held?.Player) { About = held?.Id });
            return (e.Why, default);
        }
    }

    /// <summary>
    /// The refunds of this player were not their doing, such as a mistake of ours, so none of those that count now counts any more. It ends a pause at
    /// once, and later refunds count as always. What is owed stays owed.
    /// </summary>
    public Task<string?> SpareAsync(AdminWho who, Guid? player) => job.ActAsync(who, async (command, cancel) =>
    {
        const string Action = "purchase.spare";
        // The player first and then the refunds, in the order of RefundDesk.
        if (player is not { } spared || !await NameDesks.HoldAsync(command, spared, cancel)) return new(Action, "no_player");
        await using var write = command(
            $"UPDATE refunds r SET spared_at = @now FROM purchase_payments p WHERE (p.store, p.sandbox, p.key) = (r.store, r.sandbox, r.key) AND p.player_id = @player AND {RefundPause.Counts}");
        write.Parameters.AddWithValue("player", spared);
        write.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
        return await write.ExecuteNonQueryAsync(cancel) > 0 ? new(Action, Player: spared) : new(Action, "nothing_counts", spared);
    });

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

    private async Task<StorePurchase> AskAsync(StoreKey key) => await LookAsync(key) ?? throw new NotGivenException("held_not_paid");

    /// <returns>Null: the store does not know it any more.</returns>
    private async Task<StorePurchase?> LookAsync(StoreKey key)
    {
        try
        {
            var says = await stores.AskAsync(key.Store, (store, limit) => store.CheckKnownAsync(key, limit), CancellationToken.None);
            return says == null || (says.Key == key && says.IsSane(key.Store)) ? says : throw new StoreAwayException($"{key.Store} said something that makes no sense");
        }
        catch (StoreAwayException e)
        {
            log.LogWarning(e, "{Store} could not be asked about a held purchase, so nothing was done", key.Store);
            throw new NotGivenException("store_away");
        }
    }

    /// <summary>Not "." and "..": in an address those are steps.</summary>
    private static bool IsOrder(string order) => order.Length is > 0 and <= LongestOrder && order.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-') && order.Any(char.IsAsciiLetterOrDigit);

    private static string WhyNot(WhyHeld? why) => why switch
    {
        WhyHeld.AccountGone => "held_account_gone",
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
