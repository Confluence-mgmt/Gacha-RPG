using System.Globalization;
using Game.Contracts;
using Game.Server.Switches;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Admin.Pages;

/// <summary>Switches the game or a part of it off and on, with a text for the players.</summary>
public sealed class SwitchesModel : AdminPage
{
    private const int DaysToMoveAnEnd = 60;

    internal IReadOnlyList<OffTime> Off { get; private set; } = [];

    /// <summary>What is on and can be switched off.</summary>
    internal ILookup<string, (string Value, string Name)> Choices { get; private set; } = Array.Empty<Switchable>().ToLookup(_ => "", _ => ("", ""));

    internal IReadOnlyList<EndToMove> Ends { get; private set; } = [];

    /// <summary>What a switch closes at this moment, its own or a larger one: the time that its end needs still grows.</summary>
    internal HashSet<SwitchKey> Growing { get; private set; } = [];

    /// <summary>For the shops of events, whose end the config does not have alone.</summary>
    internal Func<EndToMove, (string Event, DateTimeOffset Needed)?> Through { get; private set; } = _ => null;

    /// <summary>How often maintenance or a feature was off for a moment while something with an end was open.</summary>
    internal int ShortStops { get; private set; }

    internal int ShortStopMinutes { get; private set; }

    internal DateTimeOffset Now { get; private set; }

    internal string? What { get; private set; }

    internal string? Text { get; private set; }

    internal string? Minutes { get; private set; }

    public Task OnGetAsync() => ReadAsync();

    public async Task<IActionResult> OnPostAsync(string? what, string? text, string? minutes)
    {
        (What, Text, Minutes) = (what, text, minutes);
        var (board, now) = (Game.Get<SwitchBoard>(), Game.Get<TimeProvider>().GetUtcNow());
        var thing = board.At(now).Find(one => Value(one.Key) == what);
        return await DoneAsync(await AdminSwitches.OffAsync(Job, Who, thing, thing == null ? [] : board.EndsIn(thing.Key, now, now), text, Read(minutes)));
    }

    public async Task<IActionResult> OnPostTextAsync(long id, string? text, string? minutes) => await DoneAsync(await AdminSwitches.TextAsync(Job, Who, id, text, Read(minutes)));

    public async Task<IActionResult> OnPostOnAsync(long id) => await DoneAsync(await AdminSwitches.OnAsync(Job, Who, id, Game.Get<SwitchBoard>().EndsIn));

    private async Task<IActionResult> DoneAsync(string? refused)
    {
        if (refused == null) return Redirect("/Switches");
        Problem = AdminWords.Reason(refused);
        Response.StatusCode = StatusCodes.Status409Conflict;
        await ReadAsync();
        return Page();
    }

    private async Task ReadAsync()
    {
        var (board, database) = (Game.Get<SwitchBoard>(), Game.Get<NpgsqlDataSource>());
        Now = await SwitchStore.NowAsync(database.CreateCommand, Cancel);
        Off = await SwitchStore.OffAsync(database.CreateCommand, Cancel);
        Choices = board.At(Game.Get<TimeProvider>().GetUtcNow()).Where(thing => !Off.Any(off => off.Key == thing.Key))
            .ToLookup(thing => Group(thing.Key.Kind), thing => (Value(thing.Key), thing.Key.Kind is SwitchKinds.All or SwitchKinds.Feature ? thing.About : thing.Key.Name));

        ShortStopMinutes = Game.Get<IOptions<AdminSettings>>().Value.ShortStopMinutes;
        var times = (await SwitchStore.EndsAsync(database.CreateCommand, DaysToMoveAnEnd, Cancel)).ToLookup(IsShort);
        ShortStops = times[true].DistinctBy(time => time.Id).Count();
        Growing = [.. times[false].Where(time => time.OnAt == null).Select(time => time.Key)];
        // What the config has no more was over before: BannerTime and EventBook let nothing go that players still see.
        (Ends, Through) = (board.EndsToMove(times[false], Now).FindAll(end => end.Live != null), board.Through);

        bool IsShort(OffTime time) => time.By is { Key.Kind: SwitchKinds.All or SwitchKinds.Feature } by && (time.OnAt ?? Now) - by.OffAt < TimeSpan.FromMinutes(ShortStopMinutes);
    }

    private static string Value(SwitchKey key) => $"{key.Kind}:{key.Name}";

    private static string Group(string kind) => kind switch
    {
        SwitchKinds.All => "Maintenance",
        SwitchKinds.Feature => "Parts of the game",
        SwitchKinds.Event => "Events that run now, with their stages and shop",
        SwitchKinds.Shop => "Shops that are open now",
        _ => "Banners that are open now",
    };

    /// <returns>Null: nothing was typed. 0, which is refused: it is no number.</returns>
    private static int? Read(string? minutes) =>
        string.IsNullOrWhiteSpace(minutes) ? null : int.TryParse(minutes, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
