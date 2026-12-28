using Game.Server.PlayerNames;
using Npgsql;

namespace Game.Server.Admin.Pages;

/// <summary>Finds a player and shows everything about them. By POST throughout, so no id of a player is ever in an address line.</summary>
public sealed class PlayerModel : AdminPage
{
    internal Guid? Player { get; private set; }

    /// <summary>Without rows where one could not be read.</summary>
    internal IReadOnlyList<(IPlayerPanel Panel, PanelRows? Rows)> Panels { get; private set; } = [];

    internal IReadOnlyList<string> NotThere { get; private set; } = [];

    /// <summary>Stands for the name on the page, for the button that takes it away. Null: no name.</summary>
    internal Guid? NameMark { get; private set; }

    internal string SearchBy => string.Join(" or ", (string[])["The player's id", .. Game.Get<PlayerFinder>().By]);

    public void OnGet()
    {
    }

    public Task OnPostAsync(string? typed) => ShowAsync(typed, null, long.MaxValue);

    /// <summary>One part alone, from further back.</summary>
    public Task OnPostOlderAsync(Guid player, string? panel, long before) => ShowAsync(player.ToString(), panel ?? "", before);

    private async Task ShowAsync(string? typed, string? only, long before)
    {
        Player = ModelState.IsValid ? await Game.Get<PlayerFinder>().FindAsync(typed, Cancel) : null;
        // First the line, then the look. Who looks at people is written down.
        await Job.RecordAsync(Who, new("player.view", Player == null ? "nobody" : "", Player));
        if (Player is not { } player)
        {
            Problem = AdminWords.Reason("nobody");
            return;
        }

        // Before the name is read for the page: a newer name on it then has an old mark, and nothing is taken away.
        if (only == null) NameMark = await PlayerNameDesk.MarkAsync(Game.Get<NpgsqlDataSource>().CreateCommand, player, Cancel);
        var all = Game.Get<IEnumerable<IPlayerPanel>>().ToArray();
        var shown = new List<(IPlayerPanel, PanelRows?)>();
        foreach (var panel in all.Where(panel => only == null || panel.Title == only)) shown.Add((panel, await ReadAsync(panel, player, before)));
        Panels = shown;
        if (only == null) NotThere = [.. BasicPanels.Expected.Except(all.Select(panel => panel.Title))];
    }

    /// <summary>A part of one feature that breaks must not hide the others.</summary>
    private async Task<PanelRows?> ReadAsync(IPlayerPanel panel, Guid player, long before)
    {
        try
        {
            return await panel.ReadAsync(player, before, Cancel);
        }
        catch (Exception e) when (!Cancel.IsCancellationRequested)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<PlayerModel>>().LogError(e, "The part {Panel} of the admin page failed", panel.Title);
            return null;
        }
    }
}
