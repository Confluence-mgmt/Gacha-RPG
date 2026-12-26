using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Server;
using MagicOnion.Server.Features;
using MagicOnion.Server.Hubs;

namespace Game.Server.Matching;

/// <summary>The live connection of somebody who looks for others. It only says who asks, as <see cref="RoomHub"/> does: everything else is in <see cref="MatchKeeper"/>.</summary>
[Heartbeat]
[RoomFaultFilter(Order = 0)]
[CountBroken(Order = 1)]
[AsksNobody("whoever waits was asked when joining and is asked again before every group. These two only end the wait or answer for oneself", nameof(Leave), nameof(Answer))]
public sealed class MatchHub(MatchKeeper keeper) : StreamingHubBase<IMatchHub, IMatchHubReceiver>, IMatchHub
{
    private MatchPhone? _phone;

    private MatchPhone Phone => _phone ?? throw new ReturnStatusException(StatusCode.FailedPrecondition, MatchingErrorCodes.NotWaiting);

    [Asks(Feature.CoopWithStrangers)]
    [Switch(Feature = MatchDoor.Feature)]
    public async Task<MatchReply> Join(JoinMatchRequest request)
    {
        try
        {
            return await keeper.JoinAsync(Phone, request, Context.CallContext.CancellationToken);
        }
        catch (RefusedException e)
        {
            return new() { Refused = e.Message };
        }
    }

    [Switch(StaysOpen = "nobody is kept in the line")]
    public Task<MatchReply> Leave(LeaveMatchRequest request) => Task.FromResult(keeper.Leave(Phone));

    [Switch(StaysOpen = "whoever waits when it is switched off is told so and is out of the line")]
    public Task<MatchReply> Answer(AnswerMatchRequest request) => Task.FromResult(keeper.Answer(Phone, request.Fill));

    /// <summary>A message that nobody can read counts like any other.</summary>
    internal void CountBroken() => _phone?.Line.MayAsk(keeper.Now);

    protected override ValueTask OnConnected()
    {
        var http = Context.CallContext.GetHttpContext();
        var player = SessionAuthentication.PlayerIdOrNull(http.User) ?? throw RefusedException.NotLoggedIn();
        var phone = _phone = keeper.Open(player, ConnectionId, Client, http.Abort, RoomHub.SessionOf(http));
        http.Features.Get<IMagicOnionHeartbeatFeature>()?.SetAckCallback(_ => phone.Line.Heard(keeper.Now));
        return default;
    }

    protected override ValueTask OnDisconnected()
    {
        if (_phone is { } phone) keeper.Gone(phone);
        return default;
    }
}

/// <summary>Inside of <see cref="RoomFaultFilterAttribute"/>, which answers and does not know this hub.</summary>
public sealed class CountBrokenAttribute : StreamingHubFilterAttribute
{
    public override async ValueTask Invoke(StreamingHubContext context, Func<StreamingHubContext, ValueTask> next)
    {
        try
        {
            await next(context);
        }
        catch (RpcException)
        {
            (context.HubInstance as MatchHub)?.CountBroken();
            throw;
        }
    }
}
