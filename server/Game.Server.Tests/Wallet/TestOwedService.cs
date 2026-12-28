using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using MagicOnion;
using MessagePack;

namespace Game.Server.Tests;

/// <summary>Stands for the refunds: only their code may do this. No phone can ask for it on the real server.</summary>
public interface ITestOwedService : IService<ITestOwedService>
{
    UnaryResult<TestOwedReply> Refund(TestOwedRequest request);
}

[MessagePackObject]
public sealed class TestOwedRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public Guid Id { get; set; }

    /// <summary>Zero: the refund is taken back.</summary>
    [Key(2)] public long Count { get; set; }
    [Key(3)] public string Reason { get; set; } = "Test.Refund";
    [Key(4)] public bool FailsAtTheEnd { get; set; }

    /// <summary>Somebody catches what went wrong in the wallet and goes on as if nothing had.</summary>
    [Key(5)] public bool Swallows { get; set; }
}

[MessagePackObject]
public sealed class TestOwedReply
{
    [Key(0)] public long Paid { get; set; }
    [Key(1)] public long Free { get; set; }
    [Key(2)] public long Owed { get; set; }
    [Key(3)] public bool IsNew { get; set; }
    [Key(4)] public Balances Now { get; set; } = new();
}

public sealed class TestOwedService(ChangeHandler changes, PlayerWallet wallet)
    : PlayerServiceBase<ITestOwedService>(changes), ITestOwedService
{
    public async UnaryResult<TestOwedReply> Refund(TestOwedRequest request) => await ChangeAsync("Test.Refund", request, async change =>
    {
        try
        {
            return await DoAsync(change, request);
        }
        catch (Exception) when (request.Swallows)
        {
            return new();
        }
    });

    private async Task<TestOwedReply> DoAsync(Change change, TestOwedRequest request)
    {
        var done = request.Count == 0 ? await wallet.UndoTakeBackAsync(change, request, request.Reason, request.Id)
            : await wallet.TakeBackCrystalsAsync(change, request, request.Reason, request.Id, request.Count);
        return request.FailsAtTheEnd ? throw new InvalidOperationException("on purpose")
            : new TestOwedReply { Paid = done.Paid, Free = done.Free, Owed = done.Owed, IsNew = done.IsNew, Now = done.Now };
    }
}
