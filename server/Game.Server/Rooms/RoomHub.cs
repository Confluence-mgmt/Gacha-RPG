using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Hosting;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Server;
using MagicOnion.Server.Hubs;

namespace Game.Server.Rooms;

/// <summary>
/// The live connection. It only says who asks, everything else is in <see cref="RoomKeeper"/>: a room lives on when a phone is gone.
/// MagicOnion runs the requests of one connection one after the other. The heartbeat finds phones that went away without a word:
/// each answers by itself, and one that is silent for the time limit is gone. Its times are in <see cref="RoomSettings"/>.
/// </summary>
[Heartbeat]
[RoomFaultFilter]
public sealed class RoomHub(RoomKeeper keeper) : StreamingHubBase<IRoomHub, IRoomHubReceiver>, IRoomHub
{
    private RoomPhone? _phone;

    private RoomPhone Phone => _phone ?? throw new ReturnStatusException(StatusCode.FailedPrecondition, RoomsErrorCodes.NotInRoom);

    private CancellationToken Cancel => Context.CallContext.CancellationToken;

    public Task<RoomAnswer> Create(CreateRoomRequest request) => AnswerAsync(keeper.CreateAsync(Phone, request, Cancel));

    public Task<RoomAnswer> Join(JoinRoomRequest request) => AnswerAsync(keeper.JoinAsync(Phone, request, Cancel));

    public Task<RoomAnswer> Leave(RoomRequest request) => Answer(keeper.Leave(Phone));

    public Task<RoomAnswer> ChooseRaid(ChooseRaidRequest request) => AnswerAsync(keeper.ChooseRaidAsync(Phone, request.Raid));

    public Task<RoomAnswer> ChooseUnits(ChooseRoomUnitsRequest request) => AnswerAsync(keeper.ChooseUnitsAsync(Phone, request, Cancel));

    public Task<RoomAnswer> SetReady(SetReadyRequest request) => Answer(keeper.SetReady(Phone, request));

    public Task<RoomAnswer> Remove(RemoveFromRoomRequest request) => Answer(keeper.Remove(Phone, request.Seat));

    public Task<RoomAnswer> Tap(RoomTapRequest request) => Answer(keeper.Tap(Phone, request));

    public Task<RoomAnswer> Say(SayInRoomRequest request) => Answer(keeper.Say(Phone, request.Phrase));

    public Task<RoomAnswer> PlayAgain(RoomRequest request) => Answer(keeper.PlayAgain(Phone));

    /// <summary>A message that nobody can read counts like any other, so that a flood of them is cut off too.</summary>
    internal void CountBroken() => _phone?.MayAsk(keeper.Now);

    protected override ValueTask OnConnected()
    {
        var http = Context.CallContext.GetHttpContext();
        var player = SessionAuthentication.PlayerIdOrNull(http.User) ?? throw RefusedException.NotLoggedIn();
        _phone = keeper.Open(player, ConnectionId, Client, http.Abort);
        return default;
    }

    protected override ValueTask OnDisconnected()
    {
        if (_phone is { } phone) keeper.Gone(phone);
        return default;
    }

    private static Task<RoomAnswer> Answer(string? refused) => Task.FromResult(new RoomAnswer { Refused = refused });

    private static async Task<RoomAnswer> AnswerAsync(Task<string?> work)
    {
        try
        {
            return new() { Refused = await work };
        }
        catch (RefusedException e)
        {
            return new() { Refused = e.Message };
        }
    }
}

/// <summary>
/// What FaultFilter is for ordinary calls: it sees only the connecting, not each message. Bytes that nobody can read are refused
/// without an error in the log, or one phone could fill it.
/// </summary>
public sealed class RoomFaultFilterAttribute : StreamingHubFilterAttribute
{
    public override async ValueTask Invoke(StreamingHubContext context, Func<StreamingHubContext, ValueTask> next)
    {
        try
        {
            await next(context);
        }
        catch (RpcException e)
        {
            (context.HubInstance as RoomHub)?.CountBroken();
            throw new ReturnStatusException(e.StatusCode, e.Status.Detail);
        }
        catch (OperationCanceledException) when (context.ServiceContext.CallContext.CancellationToken.IsCancellationRequested)
        {
            throw new ReturnStatusException(StatusCode.Cancelled, ErrorCodes.TryAgain);
        }
        catch (Exception e) when (Faults.IsPassing(e))
        {
            throw new ReturnStatusException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        }
    }
}
