using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Tests.Packs;
using Game.Server.Tests.Purchases;
using MessagePack;
using static Game.Server.Tests.Packs.PackSteps;

namespace Game.Server.Tests.Privacy;

[Collection(ServerTests.Name)]
public sealed class DeletionTests(PurchaseServer shop) : IClassFixture<PurchaseServer>
{
    /// <summary>
    /// An app from before the ticket stood in the warning sends the warning back without it. To delete an account must always be possible, so that is no other
    /// warning. Everything else is compared as before, and an app that knows the ticket has to have shown it.
    /// </summary>
    [Theory]
    [InlineData(DeletionChoice.Now)]
    [InlineData(DeletionChoice.AfterWait)]
    public async Task OldAppWithATicket(DeletionChoice choice)
    {
        using var buyer = await shop.BuyerAsync();
        await buyer.BuyAsync(Starter);
        var warning = await buyer.Player.WarningAsync(choice);
        Assert.True(warning.Ticket);

        // The new app, that showed no ticket.
        warning.Ticket = false;
        await Refusal.IsAsync(Grpc.Core.StatusCode.FailedPrecondition, PrivacyErrorCodes.WarningChanged, () => AskAsync(warning));
        // The old one, that shows another number of crystals than there are.
        var old = ThroughAnOldApp(await buyer.Player.WarningAsync(choice));
        Assert.Equal((false, false, 30L), (old.Ticket, old.KnowsTicket, old.PaidCrystals));
        old.PaidCrystals = 29;
        await Refusal.IsAsync(Grpc.Core.StatusCode.FailedPrecondition, PrivacyErrorCodes.WarningChanged, () => AskAsync(old));

        old.PaidCrystals = 30;
        var asked = await AskAsync(old);
        Assert.Equal((choice == DeletionChoice.Now, choice == DeletionChoice.AfterWait), (asked.IsDone, asked.IsRunning));

        async Task<DeletionInfo> AskAsync(DeletionWarningInfo seen) => await buyer.Player.Privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = seen });
    }

    /// <summary>As it reads the bytes and writes them again.</summary>
    private static DeletionWarningInfo ThroughAnOldApp(DeletionWarningInfo said) => MessagePackSerializer.Deserialize<DeletionWarningInfo>(
        MessagePackSerializer.Serialize(MessagePackSerializer.Deserialize<OldWarning>(MessagePackSerializer.Serialize(said, Wire.Options), Wire.Options), Wire.Options), Wire.Options);

    /// <summary>DeletionWarningInfo as it was before T-183.</summary>
    [MessagePackObject]
    public sealed class OldWarning
    {
        [Key(0)] public DeletionChoice Choice { get; set; }
        [Key(1)] public long PaidCrystals { get; set; }
        [Key(2)] public long FreeCrystals { get; set; }
        [Key(3)] public int CardDays { get; set; }
        [Key(4)] public int OpenPayments { get; set; }
        [Key(5)] public bool LeadsGuild { get; set; }
        [Key(6)] public long WaitMs { get; set; }
        [Key(7)] public string? Refused { get; set; }
        [Key(8)] public DeletionInfo Running { get; set; } = new();
    }
}
