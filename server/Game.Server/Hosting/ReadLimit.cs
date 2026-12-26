using Game.Server.Accounts;
using Game.Server.Data;
using Grpc.Core;
using MagicOnion.Server;
using MagicOnion.Server.Filters;

namespace Game.Server.Hosting;

/// <summary>
/// Around every call that only reads: a few of one player run at once, some wait in line, the rest are refused. The message
/// has arrived by now, and the place is given back before the answer is sent. Changes have places of their own
/// (ChangeHandler), and a live connection has none: it would hold it for as long as it is open.
/// </summary>
internal sealed class ReadLimit : IMagicOnionServiceFilter
{
    public async ValueTask Invoke(ServiceContext context, Func<ServiceContext, ValueTask> next)
    {
        if (!OnlyReads(context) || SessionAuthentication.PlayerIdOrNull(context.CallContext.GetHttpContext().User) is not { } player)
        {
            await next(context);
            return;
        }
        using var place = await context.ServiceProvider.GetRequiredService<DatabasePlaces>().ForReadAsync(player, context.CallContext.CancellationToken);
        await next(context);
    }

    /// <summary>
    /// By its name, which OwnershipTests.ContractsFollowTheRules checks. Ours and not the one that was sent: the address of
    /// a call can be spelled in several ways. An explicit implementation has the interface in front.
    /// </summary>
    private static bool OnlyReads(ServiceContext context)
    {
        if (context.MethodType != MethodType.Unary) return false;
        var name = context.MethodName.AsSpan(context.MethodName.LastIndexOf('.') + 1);
        return name.StartsWith("Get", StringComparison.Ordinal) || name.StartsWith("List", StringComparison.Ordinal);
    }
}
