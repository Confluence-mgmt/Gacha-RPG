using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Data;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Server;

namespace Game.Server.Hosting;

/// <summary>The base of every service for a player who is logged in.</summary>
public abstract class PlayerServiceBase<TService>(ChangeHandler changes) : ServiceBase<TService>
    where TService : IServiceMarker
{
    /// <summary>From the session, never from the request.</summary>
    protected Guid PlayerId =>
        SessionAuthentication.PlayerIdOrNull(Context.CallContext.GetHttpContext().User) ?? throw RefusedException.NotLoggedIn();

    protected CancellationToken Cancel => Context.CallContext.CancellationToken;

    /// <summary>Changes something for this player, unless it is switched off. See ChangeHandler and <see cref="SwitchAttribute"/>.</summary>
    protected Task<TAnswer> ChangeAsync<TRequest, TAnswer>(string call, TRequest request, Func<Change, Task<TAnswer>> change)
        where TRequest : IChangeRequest =>
        changes.RunAsync(PlayerId, call, request, async context =>
        {
            await AskGateAsync(call, request, context);
            return await change(context);
        }, Cancel);

    /// <summary>The same with the locks of two players. See <see cref="ChangeHandler.RunWithOtherAsync"/>.</summary>
    protected Task<TAnswer> ChangeAsync<TRequest, TAnswer>(string call, TRequest request, Func<Change, Task<Guid?>> findOther, Func<Change, Change?, Task<TAnswer>> change)
        where TRequest : IChangeRequest =>
        changes.RunWithOtherAsync(PlayerId, call, request, findOther, async (mine, other) =>
        {
            await AskGateAsync(call, request, mine);
            return await change(mine, other);
        }, Cancel);

    private Task AskGateAsync(string call, IChangeRequest request, Change context)
    {
        var says = Context.AttributeLookup[typeof(SwitchAttribute)].OfType<SwitchAttribute>().SingleOrDefault();
        return Context.ServiceProvider.GetRequiredService<ICallGate>().CheckAsync(new(call, says, request, Context.CallContext.ResponseTrailers), context);
    }
}
