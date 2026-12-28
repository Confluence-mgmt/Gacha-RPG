using System.Globalization;
using System.Numerics;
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
        ["gift.stop"] = "Stopped a gift",
        ["gift.ended"] = "A gift is finished",
        ["switch.off"] = "Switched something off",
        ["switch.text"] = "Changed the text of something that is off",
        ["switch.on"] = "Switched something on again",
        ["name.reset"] = "Took a name away",
        ["name.close"] = "Closed a report: the name is fine",
        ["purchase.find"] = "Looked for a purchase by its order number",
        ["purchase.give"] = "Gave a held purchase to its player",
        ["tester.mark"] = "Marked an account as a tester",
        ["tester.end"] = "An account is no tester any more",
    };

    private static readonly Dictionary<string, string> Reasons = new(StringComparer.Ordinal)
    {
        ["wrong_secret"] = "The secret was wrong.",
        ["too_many_tries"] = "Too many wrong secrets. More are not looked at for a while. The right one still opens the page.",
        ["not_logged_in"] = "Nobody was logged in, or the session was over.",
        ["foreign_form"] = "The form was too old or did not come from this page.",
        ["broken"] = "The form broke on the way. See the server's log.",
        ["not_running"] = "This gift is not on its way: it has not been sent, or it has already ended.",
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
        ["no_text"] = "Write what the players should read: one line, at most 300 signs.",
        ["bad_minutes"] = "The minutes must be a whole number from 1 to 20160 (two weeks), or empty.",
        ["unknown_switch"] = "There is nothing like it to switch off. An event, a shop or a banner can be switched off only while players see it.",
        ["already_off"] = "It is off already. Change its text below.",
        ["other_name"] = "It has another name by now, or it is gone. Look at the list again.",
        ["no_report"] = "This report is not open any more.",
        ["already_on"] = "It is on already.",
        ["bad_order"] = "That is no order number. It has only letters, digits, dots and hyphens, such as GPA.1234-5678-9012-34567.",
        ["no_order"] = "The store does not know this order number. Compare it with the receipt letter by letter.",
        ["order_not_here"] = "The store knows this order, but the app never brought it here. The player should open the game with the account that paid: then it comes by itself.",
        ["store_away"] = "The store could not be asked just now. Try it again in a few minutes.",
        ["no_purchase"] = "There is no such purchase.",
        ["not_held"] = "This purchase is not held any more. Nothing was given twice.",
        ["held_not_paid"] = "The store says that this is not paid, or that the money went back.",
        ["held_sandbox"] = "This was a test without money, and the account is no tester.",
        ["held_product"] = "The game does not know what was bought, so it cannot say what to give.",
        ["held_no_goods"] = "Nothing in the game gives this kind of offer yet.",
        ["held_not_allowed"] = "The age or the country of this player does not allow purchases, or the account is being deleted. Support cannot change that. The player can ask the store for the money back.",
        ["try_again"] = "The server was busy. Try it again.",
        ["tester_already"] = "This account is a tester already.",
        ["no_tester"] = "This account is no tester that was marked here.",
        ["bad_day"] = "Choose a day that is over on the world clock (UTC).",
        ["not_all"] = "Not everybody could be given it: see the gift.",
    };

    /// <summary>What the features write down as the reason of a change. One that is missing here is shown as it is.</summary>
    private static readonly Dictionary<string, string> Causes = new(StringComparer.Ordinal)
    {
        [AdminJob.MailReason] = "A gift from the admin page",
        [AdminJob.NameReason] = "Told that their name was taken away",
        ["Box.ClaimMail"] = "Claimed from the mailbox",
        ["Daily.BuyEnergy"] = "Bought energy",
        ["Daily.ClaimLogin"] = "Login reward",
        ["Daily.ClaimMission"] = "Mission reward",
        ["Daily.ClaimAllMissions"] = "Mission rewards",
        ["Equipment.Craft"] = "Crafted equipment",
        ["Equipment.Enhance"] = "Enhanced equipment",
        ["Equipment.LimitBreakItem"] = "Limit break of equipment",
        ["Purchases.CrystalPack"] = "Bought crystals",
        ["Refunds.Back"] = "A refund was taken back",
        ["Refunds.AllOwed"] = "Told that a refund is owed, because all was spent",
        ["Refunds.BackAndFree"] = "Told that a refund was taken back: some crystals came back, and nothing is owed",
        ["Refunds.Free"] = "Told that a refund was taken back and nothing is owed any more",
        ["Refunds.OwedLess"] = "Told that a refund was taken back and less is owed",
        ["Refunds.PartOwed"] = "Told what a refund took and what is owed",
        ["Refunds.Taken"] = "The money was paid back",
        ["Selling.Auto"] = "Sold equipment by itself after a win",
        ["Selling.Sell"] = "Sold equipment",
        ["Social.FirstBattle"] = "First battle with a new friend",
        ["Summon.Pull"] = "Summoned",
        ["Summon.Choose"] = "Free choice of a unit",
        ["Wallet.ComesBack"] = "Came back, because a refund was taken back",
        ["Wallet.DebtPaid"] = "Paid what was owed",
        ["Wallet.TakenBack"] = "Taken back after a refund",
    };

    public static string Cause(string word) => Causes.GetValueOrDefault(word, word);

    public static string Recent(IReadOnlyDictionary<GiftSort, BigInteger> sums) =>
        sums.Count == 0 ? "nothing" : string.Join(", ", sums.OrderBy(sum => sum.Key).Select(sum => $"{Number(sum.Value)} {Sort(sum.Key)}"));

    public static string Sort(GiftSort sort) => sort switch
    {
        GiftSort.Crystals => "crystals",
        GiftSort.Gold => "gold",
        GiftSort.Units => "units",
        GiftSort.Equipment => "pieces of equipment",
        _ => "materials and tokens",
    };

    public static IEnumerable<string> AllReasons => Reasons.Keys;

    public static string Action(string word) => Actions.GetValueOrDefault(word, word);

    public static string Reason(string word) => Reasons.GetValueOrDefault(word, word);

    /// <summary>For example "2 days 3 hours", in full minutes and never less than it was.</summary>
    public static string Lasted(TimeSpan time)
    {
        var minutes = Math.Max(1, (long)Math.Ceiling(time.TotalMinutes));
        var parts = new[] { (minutes / 1440, "day"), (minutes / 60 % 24, "hour"), (minutes % 60, "minute") };
        return string.Join(" ", parts.Where(part => part.Item1 > 0).Select(part => $"{part.Item1} {part.Item2}{(part.Item1 == 1 ? "" : "s")}"));
    }

    public static string Time(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string Lines(SavedGift gift) => string.Join(", ", gift.Lines.Select(line => $"{Number(line.Count)} x {line.Id}"));

    public static string Number(BigInteger number) => number.ToString("N0", CultureInfo.InvariantCulture);

    public static string State(SavedGift gift) => gift.State switch
    {
        GiftState.Waiting => "Not sent. It waits for your second yes",
        GiftState.Running => $"On its way: {Number(gift.Given)} of {Number(gift.Players)} have it",
        _ when gift.Stopped => $"Stopped: {Number(gift.Given)} of {Number(gift.Players)} got it",
        _ => $"Finished: {Number(gift.Given)} of {Number(gift.Players)} got it",
    };
}
