using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Server;
using MagicOnion.Server.Features;
using MagicOnion.Server.Hubs;

namespace Game.Server.Rooms;

/// <summary>
/// The live connection. It only says who asks, everything else is in <see cref="RoomKeeper"/>: a room lives on when a phone is gone.
/// MagicOnion runs the requests of one connection one after the other. The heartbeat finds phones that went away without a word:
/// each answers by itself, and one that is silent for the time limit is gone. Its times are in <see cref="RoomSettings"/>.
/// </summary>
[Heartbeat]
[RoomFaultFilter]
[AsksNobody("whoever sits in the room was asked at the door and is asked again before each fight, together with the others there. Alone in an own room there is nobody else",
    nameof(Create), nameof(Leave), nameof(ChooseRaid), nameof(ChooseUnits), nameof(SetReady), nameof(Remove), nameof(Tap), nameof(PlayAgain))]
public sealed class RoomHub(RoomKeeper keeper) : StreamingHubBase<IRoomHub, IRoomHubReceiver>, IRoomHub
{
    private const string AsksAtTheStart = "it saves nothing and costs nothing. The start of the fight asks";

    private RoomPhone? _phone;
    private IMagicOnionHeartbeatFeature? _beat;

    private RoomPhone Phone => _phone ?? throw new ReturnStatusException(StatusCode.FailedPrecondition, RoomsErrorCodes.NotInRoom);

    private CancellationToken Cancel => Context.CallContext.CancellationToken;

    [Switch(Feature = RoomSwitch.Feature)]
    public Task<RoomAnswer> Create(CreateRoomRequest request) => AnswerAsync(keeper.CreateAsync(Phone, request, Cancel));

    [Asks(Feature.CoopWithStrangers)]
    [Switch(StaysOpen = "whoever lost the connection comes back into the fight by it. A new fight asks at its start")]
    public Task<RoomAnswer> Join(JoinRoomRequest request) => AnswerAsync(keeper.JoinAsync(Phone, request, Cancel));

    [Switch(StaysOpen = "nobody is kept in a room")]
    public Task<RoomAnswer> Leave(RoomRequest request) => Answer(keeper.Leave(Phone));

    [Switch(Feature = RoomSwitch.Feature)]
    public Task<RoomAnswer> ChooseRaid(ChooseRaidRequest request) => AnswerAsync(keeper.ChooseRaidAsync(Phone, request.Raid, Cancel));

    [Switch(StaysOpen = AsksAtTheStart)]
    public Task<RoomAnswer> ChooseUnits(ChooseRoomUnitsRequest request) => AnswerAsync(keeper.ChooseUnitsAsync(Phone, request, Cancel));

    [Switch(StaysOpen = AsksAtTheStart)]
    public Task<RoomAnswer> SetReady(SetReadyRequest request) => Answer(keeper.SetReady(Phone, request));

    [Switch(StaysOpen = AsksAtTheStart)]
    public Task<RoomAnswer> Remove(RemoveFromRoomRequest request) => Answer(keeper.Remove(Phone, request.Seat));

    [Switch(StaysOpen = "the fight has begun, and its energy is paid")]
    public Task<RoomAnswer> Tap(RoomTapRequest request) => Answer(keeper.Tap(Phone, request));

    [Asks(Feature.ChatSigns)]
    [Switch(StaysOpen = AsksAtTheStart)]
    public Task<RoomAnswer> Say(SayInRoomRequest request) => AnswerAsync(keeper.SayAsync(Phone, request.Phrase, Cancel));

    [Switch(StaysOpen = AsksAtTheStart)]
    public Task<RoomAnswer> PlayAgain(RoomRequest request) => Answer(keeper.PlayAgain(Phone));

    /// <summary>A message that nobody can read counts like any other, so that a flood of them is cut off too.</summary>
    internal void CountBroken() => _phone?.MayAsk(keeper.Now);

    protected override ValueTask OnConnected()
    {
        var http = Context.CallContext.GetHttpContext();
        var player = SessionAuthentication.PlayerIdOrNull(http.User) ?? throw RefusedException.NotLoggedIn();
        var phone = _phone = keeper.Open(player, ConnectionId, Client, http.Abort, SessionOf(http));
        _beat = http.Features.Get<IMagicOnionHeartbeatFeature>();
        _beat?.SetAckCallback(_ => phone.Heard(keeper.Now));
        return default;
    }

    protected override ValueTask OnDisconnected()
    {
        if (_phone is { } phone) keeper.Gone(phone, wasSilent: _beat?.TimeoutToken.IsCancellationRequested == true);
        return default;
    }

    /// <summary>The hash of the token that this connection came with. SessionAuthentication has let it in by it.</summary>
    internal static byte[] SessionOf(HttpContext http) =>
        http.Request.Headers.Authorization.ToString() is { } header && header.LastIndexOf(' ') is var space && Secrets.FromText(header[(space + 1)..]) is { } token ? Secrets.Hash(token) : [];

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
        catch (RoomIsOffException e)
        {
            return new() { Refused = e.Message, Off = e.Off };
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
