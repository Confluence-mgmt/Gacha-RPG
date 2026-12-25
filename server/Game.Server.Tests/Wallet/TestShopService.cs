using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using MagicOnion;
using MessagePack;

namespace Game.Server.Tests;

/// <summary>A small feature with the mistakes somebody will make one day. Each must end in "nothing changed".</summary>
public interface ITestShopService : IService<ITestShopService>
{
    /// <summary>Works its price out with numbers that are too small for it.</summary>
    UnaryResult<Balances> BuyMany(TestShopRequest request);

    /// <summary>Gives first, then ignores that the player cannot pay.</summary>
    UnaryResult<Balances> GiveAndIgnore(TestShopRequest request);

    /// <summary>Its list of costs came out empty.</summary>
    UnaryResult<Balances> ForgetThePrice(TestShopRequest request);

    /// <summary>Does not wait for the wallet.</summary>
    UnaryResult<Balances> ForgetToWait(TestShopRequest request);
}

[MessagePackObject]
public sealed class TestShopRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public int Price { get; set; }
    [Key(2)] public int Count { get; set; }
}

public sealed class TestShopService(ChangeHandler changes, PlayerWallet wallet)
    : PlayerServiceBase<ITestShopService>(changes), ITestShopService
{
    public async UnaryResult<Balances> BuyMany(TestShopRequest request) =>
        await ChangeAsync("Test.BuyMany", request, change =>
            wallet.TakeAsync(change, request, "Test.BuyMany", new Amount(WalletItems.Crystals, request.Price * request.Count)));

    public async UnaryResult<Balances> GiveAndIgnore(TestShopRequest request) =>
        await ChangeAsync("Test.GiveAndIgnore", request, async change =>
        {
            var given = await wallet.GiveAsync(change, request, "Test.GiveAndIgnore", new Amount(WalletItems.Gold, 1000));
            try
            {
                await wallet.TakeAsync(change, request, "Test.GiveAndIgnore", new Amount(WalletItems.Crystals, request.Price));
            }
            catch (Exception)
            {
                // "Then without paying."
            }
            return given;
        });

    public async UnaryResult<Balances> ForgetThePrice(TestShopRequest request) =>
        await ChangeAsync("Test.ForgetThePrice", request, change => wallet.TakeAsync(change, request, "Test.ForgetThePrice", []));

    public async UnaryResult<Balances> ForgetToWait(TestShopRequest request) =>
        await ChangeAsync("Test.ForgetToWait", request, change =>
        {
            _ = wallet.TakeAsync(change, request, "Test.ForgetToWait", new Amount(WalletItems.Crystals, request.Price));
            return Task.FromResult(new Balances());
        });
}
