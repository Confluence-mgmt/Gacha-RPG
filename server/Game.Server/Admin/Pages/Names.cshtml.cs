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
    internal sealed record OneDesk(string Kind, string WhenNone, IReadOnlyList<NameReport>? Reports, long? All, IReadOnlyList<NameReport> Fine);

    internal IReadOnlyList<OneDesk> Desks { get; private set; } = [];

    internal IReadOnlyList<string> NotThere { get; private set; } = [];

    public Task OnGetAsync() => ReadAsync();

    public async Task<IActionResult> OnPostResetAsync(string? kind, Guid about, Guid mark, Guid? report) => await DoneAsync(await NameDesks.ResetAsync(Job, Who, Desk(kind), about, mark, report));

    public async Task<IActionResult> OnPostCloseAsync(string? kind, Guid report) => await DoneAsync(await NameDesks.CloseAsync(Job, Who, Desk(kind), report));

    public async Task<IActionResult> OnPostReopenAsync(string? kind, Guid report) => await DoneAsync(await NameDesks.ReopenAsync(Job, Who, Desk(kind), report));

    private INameDesk? Desk(string? kind) => Game.Get<IEnumerable<INameDesk>>().FirstOrDefault(desk => desk.Kind == kind);

    private async Task<IActionResult> DoneAsync(string? refused)
    {
        if (refused == null) return Redirect("/Names");
        Problem = AdminWords.Reason(refused);
        Response.StatusCode = StatusCodes.Status409Conflict;
        await ReadAsync();
        return Page();
    }

    private async Task ReadAsync()
    {
        var database = Game.Get<NpgsqlDataSource>();
        var desks = new List<OneDesk>();
        foreach (var desk in Game.Get<IEnumerable<INameDesk>>())
        {
            try
            {
                desks.Add(new(desk.Kind, desk.WhenNone, await desk.OpenAsync(database.CreateCommand, Most, Cancel), await desk.CountAsync(database.CreateCommand, Cancel),
                    await desk.FineAsync(database.CreateCommand, MostFine, Cancel)));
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
