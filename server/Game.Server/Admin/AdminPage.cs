using System.Globalization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Game.Server.Admin;

/// <summary>What every page needs.</summary>
public abstract class AdminPage : PageModel
{
    /// <summary>What went wrong with the last form, in plain words.</summary>
    public string? Problem { get; protected set; }

    internal AdminJob Job => HttpContext.RequestServices.GetRequiredService<AdminJob>();

    internal GameScope Game => HttpContext.RequestServices.GetRequiredService<GameScope>();

    internal AdminWho Who => AdminGuard.Who(HttpContext);

    protected CancellationToken Cancel => HttpContext.RequestAborted;
}

/// <summary>The fixed words of the log, in sentences for the founder.</summary>
internal static class AdminWords
{
    private static readonly Dictionary<string, string> Actions = new(StringComparer.Ordinal)
    {
        ["login.try"] = "Logged in",
        ["login.end"] = "Logged out",
        ["page.form"] = "A form",
        ["player.view"] = "Looked at a player",
        ["gift.order"] = "Wrote a gift down",
        ["gift.send"] = "Sent a gift on its way",
        ["gift.ended"] = "A gift is finished",
    };

    private static readonly Dictionary<string, string> Reasons = new(StringComparer.Ordinal)
    {
        ["wrong_secret"] = "The secret was wrong.",
        ["too_many_tries"] = "Too many tries. Wait a quarter of an hour, or as long as the settings say.",
        ["not_logged_in"] = "Nobody was logged in, or the session was over.",
        ["foreign_form"] = "The form was too old or did not come from this page.",
        ["bad_form"] = "Something in the form is not a number, or is missing.",
        ["nobody"] = "No player has this id or code.",
        ["no_player"] = "There is no such player, or the account was deleted. For everybody, choose \"All players\".",
        ["bad_note"] = "The note is too long or has a line break in it.",
        ["empty"] = "There is nothing in this gift.",
        ["bad_count"] = "Each line needs a whole number above zero.",
        ["too_many"] = "At most 100 units and pieces of equipment fit into one gift.",
        ["unknown_thing"] = "The game does not know one of these things, or the number is too large.",
        ["form_used"] = "This form was already used for another gift. Open a new one.",
        ["sent_before"] = "It was already sent. Nothing was sent twice.",
        ["too_late"] = "It waited too long for the second yes. Write it down anew.",
        ["no_gift"] = "There is no such gift.",
        ["not_all"] = "Not everybody could be given it: see the gift.",
    };

    public static IEnumerable<string> AllReasons => Reasons.Keys;

    public static string Action(string word) => Actions.GetValueOrDefault(word, word);

    public static string Reason(string word) => Reasons.GetValueOrDefault(word, word);

    public static string Lines(SavedGift gift) => string.Join(", ", gift.Lines.Select(line => $"{Number(line.Count)} x {line.Id}"));

    public static string Number(decimal number) => number.ToString("N0", CultureInfo.InvariantCulture);

    public static string State(SavedGift gift) => gift.State switch
    {
        GiftState.Waiting => "Not sent. It waits for your second yes",
        GiftState.Running => $"On its way: {Number(gift.Given)} of {Number(gift.Players)} have it",
        _ => $"Finished: {Number(gift.Given)} of {Number(gift.Players)} got it",
    };
}
