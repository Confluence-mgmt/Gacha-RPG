using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace Game.Server.Admin.Pages;

/// <summary>The names that players reported, to take them away or to leave them.</summary>
public sealed class NamesModel : AdminPage
{
    internal const int Most = 100;

    /// <summary>So many that were found fine can be put back from here.</summary>
    internal const int MostFine = 50;

    /// <param name="Reports">Null: they could not be read.</param>
    /// <param name="All">How many there are in all. Null: nobody counted.</param>
    /// <param name="Skipped">So many stand on the pages before this one.</param>
    internal sealed record OneDesk(string Kind, string WhenNone, IReadOnlyList<NameReport>? Reports, long? All, IReadOnlyList<NameReport> Fine, int Skipped = 0);

    internal IReadOnlyList<OneDesk> Desks { get; private set; } = [];

    internal IReadOnlyList<string> NotThere { get; private set; } = [];

    /// <param name="kind">The desk that shows a further page. The others show their first one.</param>
    /// <param name="from">So many are on the pages before it.</param>
    public Task OnGetAsync(string? kind, int from) => ReadAsync(kind, from);

    public async Task<IActionResult> OnPostResetAsync(string? kind, Guid about, Guid mark, Guid? report, int from) => await DoneAsync(kind, from, await NameDesks.ResetAsync(Job, Who, Desk(kind), about, mark, report));

    public async Task<IActionResult> OnPostCloseAsync(string? kind, Guid report, int from) => await DoneAsync(kind, from, await NameDesks.CloseAsync(Job, Who, Desk(kind), report));

    public async Task<IActionResult> OnPostReopenAsync(string? kind, Guid report, int from) => await DoneAsync(kind, from, await NameDesks.ReopenAsync(Job, Who, Desk(kind), report));

    private INameDesk? Desk(string? kind) => Game.Get<IEnumerable<INameDesk>>().FirstOrDefault(desk => desk.Kind == kind);

    /// <summary>Back to the same page of the list.</summary>
    private async Task<IActionResult> DoneAsync(string? kind, int from, string? refused)
    {
        if (refused == null) return Redirect(from > 0 && Desk(kind) is { } desk ? $"/Names?kind={desk.Kind}&from={from}" : "/Names");
        Problem = AdminWords.Reason(refused);
        Response.StatusCode = StatusCodes.Status409Conflict;
        await ReadAsync(kind, from);
        return Page();
    }

    private async Task ReadAsync(string? kind, int from)
    {
        var database = Game.Get<NpgsqlDataSource>();
        var desks = new List<OneDesk>();
        foreach (var desk in Game.Get<IEnumerable<INameDesk>>())
        {
            try
            {
                var all = await desk.CountAsync(database.CreateCommand, Cancel);
                // Names go while somebody reads, so the last page there is comes in place of one behind it.
                var skipped = all is > 0 and var count && desk.Kind == kind ? (int)Math.Clamp(from, 0, count - 1) / Most * Most : 0;
                desks.Add(new(desk.Kind, desk.WhenNone, await desk.FromAsync(database.CreateCommand, skipped, Most, Cancel), all, await desk.FineAsync(database.CreateCommand, MostFine, Cancel), skipped));
            }
            catch (Exception e) when (!Cancel.IsCancellationRequested)
            {
                HttpContext.RequestServices.GetRequiredService<ILogger<NamesModel>>().LogError(e, "The reports of {Kind} could not be read", desk.Kind);
                desks.Add(new(desk.Kind, desk.WhenNone, null, null, []));
            }
        }
        Desks = desks;
        NotThere = [.. NameDesks.Expected.Except(desks.Select(desk => desk.Kind))];
    }
}
