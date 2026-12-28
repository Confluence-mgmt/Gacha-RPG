using System.Globalization;
using Game.Server.Admin;

namespace Game.Server.LoginDesk;

/// <summary>The logins at Apple and Google on the page of a player. Ending one is on a page of its own: Admin/Pages/Logins.cshtml.</summary>
internal sealed class LoginPanel(SupportLogins desk) : IPlayerPanel
{
    public string Title => "Logins at Apple and Google";

    public string About => "What opens this account besides the phones, the oldest first. A login that was taken off still opens it for some days. Do not read this out to a caller.";

    public async Task<PanelRows> ReadAsync(Guid player, long before, CancellationToken cancel) => new(
        ["Login", "Now", "Linked (UTC)", "What happened since (UTC)"],
        [.. (await desk.ReadAsync(player, cancel))?.Logins.Select(login => new[] { login.Provider.ToString(), LoginWords.State(login), LoginWords.Linked(login), LoginWords.Since(login) }) ?? []], null);
}

/// <summary>For the founder, who does not program.</summary>
internal static class LoginWords
{
    private const int MostDays = 12;

    public static string State(SeenLogin login) => login switch
    {
        { IsLinked: true } => "Linked",
        { KeptUntil: { } until } => $"Taken off. It still opens the account until {AdminWords.Time(until)} UTC",
        { EndedOn: { } day } => $"Ended for good by support on {Day(day)}",
        _ => "Taken off and run out. It opens nothing",
    };

    public static string Linked(SeenLogin login) => login.LinkedOn is { } day ? Day(day) : "Not known, before days were written down";

    public static string Since(SeenLogin login)
    {
        var lines = login.Days.Where(line => line.What is LinkDay.TakenOff or LinkDay.CameBack).ToArray();
        if (lines.Length == 0) return "Nothing";
        var shown = string.Join(", ", lines.TakeLast(MostDays).Select(line =>
            $"{Day(line.Day)} {(line.What == LinkDay.TakenOff ? "taken off" : "came back")}{(line.Times > 1 ? $" {line.Times.ToString(CultureInfo.InvariantCulture)} times" : "")}"));
        return lines.Length > MostDays ? $"{lines.Length - MostDays} older lines, then: {shown}" : shown;
    }

    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Phones(int count) => count == 1 ? "1 phone" : $"{count.ToString(CultureInfo.InvariantCulture)} phones";
}
