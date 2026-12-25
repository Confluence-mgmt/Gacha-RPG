using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Hosting;
using Game.Server.Wallet;
using MagicOnion;
using MessagePack;

namespace Game.Server.Tests.Box;

/// <summary>A feature that pays, uses up, saves and gives in one change, as growth, crafting and summoning will.</summary>
public interface ITestBoxService : IService<ITestBoxService>
{
    UnaryResult<Received> Run(BoxTestRequest request);
}

public enum BoxTrouble { None, FailsAtTheEnd, CatchesTheRefusal, ForgetsToWait }

[MessagePackObject]
public sealed class BoxTestRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }

    /// <summary>As in a mail.</summary>
    [Key(1)] public string Give { get; set; } = "[]";
    [Key(2)] public string Mail { get; set; } = "[]";
    [Key(3)] public long[] UseUnits { get; set; } = [];
    [Key(4)] public long[] UseItems { get; set; } = [];
    [Key(5)] public long Gold { get; set; }

    /// <summary>This unit gets one more break and level 7.</summary>
    [Key(6)] public long Grow { get; set; }

    /// <summary>This item gets level 7.</summary>
    [Key(7)] public long Enhance { get; set; }

    /// <summary>Items and the unit that wears them, in slots from 0. No unit: they are taken off.</summary>
    [Key(8)] public long[] Wear { get; set; } = [];
    [Key(9)] public long WornBy { get; set; }
    [Key(10)] public BoxTrouble Trouble { get; set; }
}

public sealed class TestBoxService(ChangeHandler changes, PlayerBox box, GameConfig config)
    : PlayerServiceBase<ITestBoxService>(changes), ITestBoxService
{
    private const string Why = "Test.Run";

    public async UnaryResult<Received> Run(BoxTestRequest request) => await ChangeAsync(Why, request, async change =>
    {
        if (request.Trouble == BoxTrouble.ForgetsToWait)
        {
            _ = box.UseUpAsync(change, request, Why, [.. request.UseUnits.Select(Thing.Unit)]);
            return new();
        }
        if (request.UseUnits.Length + request.UseItems.Length > 0) await UseUp(change, request);
        if (request.Grow != 0)
        {
            var unit = (await box.UnitsAsync(change, [request.Grow]))[0];
            await box.SaveAsync(change, request, Why, unit.Id, unit.State with { Level = 7, Breaks = unit.State.Breaks + 1 });
        }
        if (request.Enhance != 0)
        {
            var item = (await box.ItemsAsync(change, [request.Enhance]))[0];
            await box.SaveAsync(change, request, Why, item.Id, item.State with { Level = 7 });
        }
        if (request.Wear.Length > 0)
            await box.WearAsync(change, new([.. request.Wear.Select((item, slot) => new ItemMove(item, null, request.WornBy == 0 ? null : new(request.WornBy, slot)))]));

        var got = MailContents.Read(request.Mail, config) is { } mail ? await box.MailAsync(change, request, Why, mail)
            : request.Gold > 0 ? await box.ExchangeAsync(change, request, Why, [new(WalletItems.Gold, request.Gold)], Gifts(request.Give))
            : await box.GiveAsync(change, request, Why, Gifts(request.Give));
        return request.Trouble == BoxTrouble.FailsAtTheEnd ? throw new InvalidOperationException("on purpose") : got;
    });

    private Gift[] Gifts(string text) => MailContents.Read(text, config) ?? [];

    private async Task UseUp(Change change, BoxTestRequest request)
    {
        Thing[] things = [.. request.UseUnits.Select(Thing.Unit), .. request.UseItems.Select(Thing.Item)];
        try
        {
            await box.UseUpAsync(change, request, Why, things);
        }
        catch (RefusedException) when (request.Trouble == BoxTrouble.CatchesTheRefusal)
        {
            // "Then without using it up."
        }
    }
}
