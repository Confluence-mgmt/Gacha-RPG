using System.Globalization;
using Game.Server.PurchaseDesks;
using Game.Server.Purchases;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin.Pages;

/// <summary>What is wrong with purchases right now, a purchase by the number on its receipt, testers, and the bought crystals of a day.</summary>
public sealed class PurchasesModel : AdminPage
{
    /// <summary>With null for what could not be read.</summary>
    internal IReadOnlyList<SeenPurchase>? Held { get; private set; }

    internal IReadOnlyList<LateClosing>? Late { get; private set; }

    internal IReadOnlyList<OpenRefund>? Refunds { get; private set; }

    internal IReadOnlyList<PausedPlayer>? Paused { get; private set; }

    internal IReadOnlyList<StoreQuestion>? Questions { get; private set; }

    internal IReadOnlyList<(Guid Player, DateTimeOffset MarkedAt)>? Testers { get; private set; }

    internal IReadOnlyList<Guid> FixedTesters => Game.Get<IOptions<PurchasesSettings>>().Value.TesterIds;

    /// <summary>By the number on a receipt.</summary>
    internal IReadOnlyList<SeenPurchase> Found { get; private set; } = [];

    internal string? Done { get; private set; }

    internal DateOnly? Day { get; private set; }

    internal IReadOnlyList<(string Where, PaidBalance Balance)> Balances { get; private set; } = [];

    /// <summary>There are held ones that are older than those on this page.</summary>
    internal bool HasOlder { get; private set; }

    /// <param name="after">The last held one of the page before: our own random number for it.</param>
    public Task OnGetAsync(Guid? after) => ReadAsync(ModelState.IsValid ? after : null);

    /// <summary>By POST, so that no order number is ever in an address line.</summary>
    public async Task<IActionResult> OnPostFindAsync(string? order)
    {
        (var refused, Found) = await Game.Get<SupportPurchases>().FindAsync(Who, order, Cancel);
        return await ShowAsync(refused);
    }

    public async Task<IActionResult> OnPostGiveAsync(Guid purchase)
    {
        var (refused, given) = await Game.Get<SupportPurchases>().GiveAsync(Who, ModelState.IsValid ? purchase : Guid.Empty);
        if (given != null)
        {
            var what = (given.Crystals, given.Pulled) switch
            {
                (0, > 0) => $"It was given: {SeenPurchase.Pulls(given.Pulled)}. The player sees what came out at the next start of the game.",
                ( > 0, > 0) => $"It was given: {SeenPurchase.Pulls(given.Pulled)}, and {AdminWords.Number(given.Crystals)} crystals. The player sees it at the next start of the game.",
                _ => $"It was given, with {AdminWords.Number(given.Crystals)} crystals. The player sees it at the next look into the game.",
            };
            Done = what + (given.PartIsBack ? " The store has paid a part of the money back before, so that share of it goes again in a moment." : "");
        }
        return await ShowAsync(refused);
    }

    public async Task<IActionResult> OnPostCloseAsync(Guid purchase)
    {
        var (refused, said) = await Game.Get<SupportPurchases>().CloseAsync(Who, ModelState.IsValid ? purchase : Guid.Empty);
        if (refused == null)
            Done = said == WhyClosed.StoreForgot
                ? "It was closed. Nothing was given. The store does not know this purchase any more, and nobody has said that money went back: the player reads just that."
                : "It was closed. Nothing was given, and the player reads that the store has paid the money back.";
        return await ShowAsync(refused);
    }

    public async Task<IActionResult> OnPostSpareAsync(string? typed)
    {
        var refused = await Game.Get<SupportPurchases>().SpareAsync(Who, await Game.Get<PlayerFinder>().FindAsync(typed, Cancel));
        if (refused == null) Done = "The refunds of this player do not count any more. They can buy again. What is owed stays owed.";
        return await ShowAsync(refused);
    }

    public async Task<IActionResult> OnPostMarkAsync(string? typed)
    {
        var refused = await Game.Get<SupportPurchases>().MarkAsync(Who, await Game.Get<PlayerFinder>().FindAsync(typed, Cancel));
        return refused == null ? Redirect("/Purchases") : await ShowAsync(refused);
    }

    public async Task<IActionResult> OnPostEndAsync(Guid player)
    {
        var refused = await Game.Get<SupportPurchases>().EndAsync(Who, ModelState.IsValid ? player : Guid.Empty);
        return refused == null ? Redirect("/Purchases") : await ShowAsync(refused);
    }

    /// <summary>Sums over all, about nobody: it needs no line in the log.</summary>
    public async Task<IActionResult> OnPostPaidAsync(string? day)
    {
        var paid = Game.Get<PaidCrystals>();
        if (!DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var asked) || !paid.IsOver(asked, TimeSpan.Zero)) return await ShowAsync("bad_day");
        Day = asked;
        Balances = [("World clock (UTC)", await paid.AtEndOfAsync(asked, TimeSpan.Zero, Cancel)), ("Japan", await paid.AtEndOfAsync(asked, PaidCrystals.Japan, Cancel))];
        return await ShowAsync(null);
    }

    private async Task<IActionResult> ShowAsync(string? refused)
    {
        if (refused != null) (Problem, Response.StatusCode) = (AdminWords.Reason(refused), StatusCodes.Status409Conflict);
        await ReadAsync();
        return Page();
    }

    private async Task ReadAsync(Guid? after = null)
    {
        var purchases = Game.Get<SeenPurchases>();
        var held = await TryAsync(cancel => purchases.HeldAsync(after, cancel));
        (Held, HasOlder) = (held?.Take(SeenPurchases.HeldAtOnce).ToArray(), held?.Count > SeenPurchases.HeldAtOnce);
        Late = await TryAsync(purchases.LateAsync);
        Refunds = await TryAsync(purchases.RefundsAsync);
        Paused = await TryAsync(purchases.PausedAsync);
        Questions = await TryAsync(purchases.QuestionsAsync);
        Testers = await TryAsync(Game.Get<SupportPurchases>().TestersAsync);
    }

    /// <summary>A part that breaks must not hide the others.</summary>
    private async Task<IReadOnlyList<T>?> TryAsync<T>(Func<CancellationToken, Task<IReadOnlyList<T>>> read)
    {
        try
        {
            return await read(Cancel);
        }
        catch (Exception e) when (!Cancel.IsCancellationRequested)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<PurchasesModel>>().LogError(e, "A part of the page of purchases could not be read");
            return null;
        }
    }
}
