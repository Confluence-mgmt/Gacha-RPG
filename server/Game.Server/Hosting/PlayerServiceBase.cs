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

    /// <summary>Changes something for this player. See ChangeHandler.</summary>
    protected Task<TAnswer> ChangeAsync<TRequest, TAnswer>(string call, TRequest request, Func<Change, Task<TAnswer>> change)
        where TRequest : IChangeRequest =>
        changes.RunAsync(PlayerId, call, request, change, Cancel);
}
