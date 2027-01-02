using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Game.Server.Purchases;

/// <summary>The "Purchases" section of the settings. How long a start holds and when the alarm rings stands in money.json.</summary>
public sealed class PurchasesSettings
{
    /// <summary>
    /// The numbers of the accounts for which a purchase in the sandbox counts, with ; between them. Such a purchase costs nothing, so
    /// only our own testers and the one account of Apple's reviewers belong here. The admin page can mark more (purchase_testers).
    /// </summary>
    public string Testers { get; set; } = "";

    /// <summary>Purchases that one player may deliver. Each asks the store, which answers us only so often.</summary>
    [Range(1, 1_000_000)] public int DeliveriesPerMinutePerPlayer { get; set; } = 30;

    /// <summary>Starts in 24 hours. Each leaves a row for ever.</summary>
    [Range(1, 1_000_000)] public int MostStartsPerDay { get; set; } = 100;

    /// <summary>A store that has not answered after so long is away. Half of one try of the app (NetTimes.OneTry, 10 seconds), so that it says so before the app gives up and asks again. SilentStoreTests.</summary>
    [Range(1, 60)] public int StoreSeconds { get; set; } = 5;

    /// <summary>The same for a page of what we missed (StoreNotices/CatchUpJob.cs). Nobody waits for that one, and what it does not find is lost.</summary>
    [Range(1, 600)] public int PageSeconds { get; set; } = 30;

    /// <summary>How often the server looks for starts that are over and for stores that have to be told something.</summary>
    [Range(1, 3600)] public int LookEverySeconds { get; set; } = 60;

    internal bool IsTester(Guid player) => TesterIds.Contains(player);

    internal IReadOnlyList<Guid> TesterIds => [.. Ids(Testers).Select(id => Guid.TryParse(id, out var tester) ? tester : Guid.Empty).Where(id => id != Guid.Empty)];

    private static string[] Ids(string list) => list.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal sealed class Check : IValidateOptions<PurchasesSettings>
    {
        public ValidateOptionsResult Validate(string? name, PurchasesSettings settings) =>
            Ids(settings.Testers).All(id => Guid.TryParse(id, out var tester) && tester != Guid.Empty)
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Purchases:Testers must be numbers of accounts, with ; between them and nothing else");
    }
}
