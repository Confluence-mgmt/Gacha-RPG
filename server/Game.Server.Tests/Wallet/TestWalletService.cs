using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using MagicOnion;
using MessagePack;

namespace Game.Server.Tests;

/// <summary>A call that spends and earns, written the way a feature does it.</summary>
public interface ITestWalletService : IService<ITestWalletService>
{
    UnaryResult<Balances> Trade(TradeRequest request);
}

[MessagePackObject]
public sealed class TradeRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public ItemCount[] Take { get; set; } = [];
    [Key(2)] public ItemCount[] Give { get; set; } = [];

    /// <summary>Paid crystals to give, as a purchase will.</summary>
    [Key(3)] public long Buy { get; set; }
}

public sealed class TestWalletService(ChangeHandler changes, PlayerWallet wallet)
    : PlayerServiceBase<ITestWalletService>(changes), ITestWalletService
{
    public async UnaryResult<Balances> Trade(TradeRequest request) =>
        await ChangeAsync("Test.Trade", request, async change =>
        {
            if (request.Buy > 0) await wallet.GivePaidCrystalsAsync(change, request, "Test.Buy", request.Buy);
            return request.Take.Length == 0
                ? await wallet.GiveAsync(change, request, "Test.Trade", Amounts(request.Give))
                : await wallet.ExchangeAsync(change, request, "Test.Trade", Amounts(request.Take), Amounts(request.Give));
        });

    private static Amount[] Amounts(ItemCount[] items) => [.. items.Select(i => new Amount(i.Item, i.Count))];
}
