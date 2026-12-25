using Microsoft.AspNetCore.Mvc;

namespace Game.Server.Admin.Pages;

/// <summary>One gift: what is in it, for how many, and how far it is. Here a large one gets its second yes.</summary>
public sealed class GiftModel : AdminPage
{
    internal SavedGift? Gift { get; private set; }

    public Task<IActionResult> OnGetAsync(Guid id) => ShowAsync(id, null);

    public async Task<IActionResult> OnPostAsync(Guid id) =>
        await Job.ConfirmAsync(Who, id, Cancel) is { } refused ? await ShowAsync(id, refused) : Redirect($"/Gift?id={id}");

    private async Task<IActionResult> ShowAsync(Guid id, string? refused)
    {
        Gift = await Job.FindAsync(id, Cancel);
        refused ??= Gift == null ? "no_gift" : null;
        if (refused == null) return Page();
        Problem = AdminWords.Reason(refused);
        Response.StatusCode = Gift == null ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
        return Page();
    }
}
