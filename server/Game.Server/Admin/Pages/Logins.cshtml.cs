using Game.Server.LoginDesk;
using Microsoft.AspNetCore.Mvc;

namespace Game.Server.Admin.Pages;

/// <summary>
/// The logins at Apple and Google of one player, and ending one for good: the list, then a question of its own, then the end. By POST
/// throughout, so no id of a player is ever in an address line. Each step stands in the log.
/// </summary>
public sealed class LoginsModel : AdminPage
{
    internal SeenAccount? Account { get; private set; }

    /// <summary>The login that the second question is about.</summary>
    internal SeenLogin? Asked { get; private set; }

    /// <summary>The key of this question: pressed twice, it ends once.</summary>
    internal Guid Form { get; } = Guid.NewGuid();

    /// <summary>It was done, and so many phones were signed out.</summary>
    internal int? SignedOut { get; private set; }

    public IActionResult OnGet() => Redirect("/Player");

    public async Task<IActionResult> OnPostAsync(string? player)
    {
        await ShowAsync(player, "link.view");
        return Page();
    }

    public async Task<IActionResult> OnPostAskAsync(string? player, long login)
    {
        await ShowAsync(player, "link.ask", login);
        return Page();
    }

    public async Task<IActionResult> OnPostEndAsync(string? player, long login, Guid form, string? reason, bool sure)
    {
        var bad = !ModelState.IsValid;
        if (await FindAsync(player, "link.end") is not { } found) return Page();
        var (refused, signedOut) = await Game.Get<SupportLogins>().EndAsync(Who, found, login, bad ? Guid.Empty : form, reason, sure);
        Account = await Game.Get<SupportLogins>().ReadAsync(found, Cancel);
        if (refused == null) SignedOut = signedOut;
        else
        {
            Refuse(refused, StatusCodes.Status409Conflict);
            Asked = Account?.Logins.FirstOrDefault(one => one.Id == login && one.CanEnd);
        }
        return Page();
    }

    /// <summary>First the line, then the look. Who looks at people is written down.</summary>
    /// <param name="login">Null: the list.</param>
    private async Task ShowAsync(string? typed, string action, long? login = null)
    {
        if (await FindAsync(typed, action) is not { } player) return;
        var account = await Game.Get<SupportLogins>().ReadAsync(player, Cancel);
        var asked = account?.Logins.FirstOrDefault(one => one.Id == login && one.Opens);
        var refused = login == null ? "" : asked == null ? "link_gone" : asked.CanEnd ? "" : "link_last";
        await Job.RecordAsync(Who, new(action, refused, player));
        Account = account;
        if (refused.Length > 0) Refuse(refused, StatusCodes.Status409Conflict);
        else Asked = asked;
    }

    private async Task<Guid?> FindAsync(string? typed, string action)
    {
        // Only the id, as the form of the player's page sends it.
        var player = Guid.TryParse(typed, out _) ? await Game.Get<PlayerFinder>().FindAsync(typed, Cancel) : null;
        if (player != null) return player;
        await Job.RecordAsync(Who, new(action, "nobody"));
        Refuse("nobody", StatusCodes.Status404NotFound);
        return null;
    }

    private void Refuse(string why, int status) => (Problem, Response.StatusCode) = (AdminWords.Reason(why), status);
}
