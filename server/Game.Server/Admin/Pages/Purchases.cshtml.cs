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

    internal IReadOnlyList<StoreQuestion>? Questions { get; private set; }

    internal IReadOnlyList<(Guid Player, DateTimeOffset MarkedAt)>? Testers { get; private set; }

    internal IReadOnlyList<Guid> FixedTesters => Game.Get<IOptions<PurchasesSettings>>().Value.TesterIds;

    /// <summary>By the number on a receipt.</summary>
    internal IReadOnlyList<SeenPurchase> Found { get; private set; } = [];

    internal string? Done { get; private set; }

    internal DateOnly? Day { get; private set; }

    internal IReadOnlyList<(string Where, PaidBalance Balance)> Balances { get; private set; } = [];

    public Task OnGetAsync() => ReadAsync();

    /// <summary>By POST, so that no order number is ever in an address line.</summary>
    public async Task<IActionResult> OnPostFindAsync(string? order)
    {
        (var refused, Found) = await Game.Get<SupportPurchases>().FindAsync(Who, order, Cancel);
        return await ShowAsync(refused);
    }

    public async Task<IActionResult> OnPostGiveAsync(Guid purchase)
    {
        var (refused, crystals) = await Game.Get<SupportPurchases>().GiveAsync(Who, ModelState.IsValid ? purchase : Guid.Empty);
        if (refused == null) Done = $"It was given, with {AdminWords.Number(crystals)} crystals. The player sees it at the next look into the game.";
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

    private async Task ReadAsync()
    {
        var purchases = Game.Get<SeenPurchases>();
        Held = await TryAsync(purchases.HeldAsync);
        Late = await TryAsync(purchases.LateAsync);
        Refunds = await TryAsync(purchases.RefundsAsync);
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
