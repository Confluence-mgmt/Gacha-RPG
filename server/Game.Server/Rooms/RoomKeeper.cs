using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Threading.RateLimiting;
using Cysharp.Threading;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Rooms;

/// <summary>
/// All live rooms and phones of this server. The hub asks it, the loop plays its rooms, and the work for the database is done here,
/// beside the loop. No lock belongs to two rooms: each has its gate, and <see cref="RaidRooms"/> never holds its own while it waits for one.
/// </summary>
public sealed class RoomKeeper(
    RaidRooms rooms, IOptions<RoomSettings> options, RoomClock clock, ILogicLooperPool loops, IServiceScopeFactory scopes, ServerConfig server,
    ILogger<RoomKeeper> log) : IDisposable
{
    private const int WeightOfDatabase = 4, WeightOfFight = 10;

    /// <summary>Somebody can sit down while we ask about those who are there. Then once more about all of them.</summary>
    private const int LooksAtTheDoor = 4;

    private readonly RoomSettings _settings = options.Value;
    private readonly ConcurrentDictionary<Guid, RoomPhone> _phones = [];
    private readonly ConcurrentDictionary<RaidRoom, LiveRoom> _live = [];
    /// <summary>Fights that this server has begun and whose end is not saved.</summary>
    private readonly ConcurrentDictionary<Guid, Guid> _open = [];
    private readonly ConcurrentDictionary<Task, byte> _work = [];
    private readonly CancellationTokenSource _stopping = new();
    private readonly PartitionedRateLimiter<Guid> _wrongCodes = PartitionedRateLimiter.Create<Guid, Guid>(player =>
        RateLimitPartition.GetFixedWindowLimiter(player, _ => new() { PermitLimit = options.Value.WrongCodesPerMinute, Window = TimeSpan.FromMinutes(1) }));
    private volatile bool _stops;

    public IReadOnlyCollection<Guid> OpenFights => [.. _open.Keys];

    public int RoomCount => _live.Count;

    public int PhoneCount => _phones.Count;

    public long Now => clock.Now();

    // ---- Phones

    /// <summary>The newest phone of a player counts. The one before it is told so and hangs up.</summary>
    /// <returns>Null: no room for one more, and it has been told why.</returns>
    public RoomPhone Open(Guid player, Guid id, IRoomHubReceiver screen, Action cut)
    {
        var phone = new RoomPhone(player, id, screen, cut, _settings.MessagesPerSecond, clock.Now());
        if (_stops) phone.Close(RoomsErrorCodes.ServerStops);
        else if (_phones.Count >= _settings.MostPhones && !_phones.ContainsKey(player)) phone.Close(RoomsErrorCodes.ServerFull);
        else
        {
            RoomPhone? older = null;
            _phones.AddOrUpdate(player, phone, (_, was) =>
            {
                older = was;
                return phone;
            });
            older?.Close(RoomsErrorCodes.OtherPhone);
            if (_stops) phone.Close(RoomsErrorCodes.ServerStops); // it came in while the others were told
        }
        return phone;
    }

    /// <summary>The connection has ended, whoever ended it.</summary>
    public void Gone(RoomPhone phone)
    {
        phone.Gone(); // first, so that a room it is just entering sees it
        _phones.TryRemove(new(phone.Player, phone));
        if (phone.Room is not { } room) return;
        room.Lost(phone, clock.Now());
        Tidy(room);
    }

    /// <summary>Ends connections that have been in no room for a long time.</summary>
    public void LookForIdlePhones()
    {
        var now = clock.Now();
        foreach (var phone in _phones.Values)
        {
            if (phone.Room is not null) phone.IdleSince = null;
            else if (phone.IdleSince is not { } since) phone.IdleSince = now;
            else if (now - since >= _settings.IdlePhoneSeconds * 1000L) phone.Close(RoomsErrorCodes.NoRoom);
        }
    }

    // ---- What a phone asks

    public async Task<string?> CreateAsync(RoomPhone phone, CreateRoomRequest request, CancellationToken cancel)
    {
        if (!phone.MayAsk(clock.Now(), WeightOfDatabase)) return ErrorCodes.TooManyRequests;
        if (WrongApp(request.Version, request.ConfigHash) is { } wrong) return wrong;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var door = scope.ServiceProvider.GetRequiredService<RoomDoor>();
            if (!door.IsOpen(request.Kind)) return RoomsErrorCodes.KindClosed;
            if (door.StageOf(request.Raid) is null) return RoomsErrorCodes.RaidClosed;
        }
        cancel.ThrowIfCancellationRequested();
        if (phone.IsClosed) return RoomsErrorCodes.OtherPhone;
        if (_stops) return RoomsErrorCodes.ServerStops;
        if (IsBusy) return RoomsErrorCodes.ServerFull;
        var (room, refused) = rooms.Create(phone.Player, request.Raid, phone.Id, clock.Now());
        if (room is null) return refused;
        var live = new LiveRoom(room, request.Kind, _settings.MostTickMs, log);
        _live[room] = live;
        live.EnterFirst(phone, clock.Now());
        _ = loops.RegisterActionAsync((in LogicLooperActionContext _) => Frame(live));
        if (_stops) CloseForStop(live); // it began to stop meanwhile, and may have looked at all rooms already
        return null;
    }

    public async Task<string?> JoinAsync(RoomPhone phone, JoinRoomRequest request, CancellationToken cancel)
    {
        if (!phone.MayAsk(clock.Now(), WeightOfFight)) return ErrorCodes.TooManyRequests;
        if (WrongApp(request.Version, request.ConfigHash) is { } wrong) return wrong;
        var me = phone.Player;
        var own = rooms.Of(me);
        var isEmpty = string.IsNullOrWhiteSpace(request.Code) && request.Friend is null;
        // Back to one's own room, without a question: whoever sits there may sit there.
        if (own is not null && (isEmpty || rooms.Find(request.Code) == own)) return Enter(phone, own, met: null);
        if (own is not null) return RoomsErrorCodes.InAnotherRoom;
        if (isEmpty) return RoomsErrorCodes.NoRoom;

        // A right code does not work any more either, or it would be a way to go on asking.
        using (var may = _wrongCodes.AttemptAcquire(me, 0))
            if (!may.IsAcquired) return ErrorCodes.TooManyRequests;
        await using var scope = scopes.CreateAsyncScope();
        var door = scope.ServiceProvider.GetRequiredService<RoomDoor>();
        var room = request.Friend is not { } entry ? rooms.Find(request.Code)
            : await door.FriendAsync(me, entry, cancel) is { } friend && rooms.Of(friend) is { } his && HostOf(his) == friend ? his : null;
        // With the code of a friend's other room it would be told apart from one that is not there.
        if (room is not null && request.Friend is not null && _live.GetValueOrDefault(room)?.Kind != RoomKind.Friends) room = null;

        for (var look = 0; look < LooksAtTheDoor; look++)
        {
            var kind = room is null ? RoomKind.Code : _live.GetValueOrDefault(room)?.Kind ?? RoomKind.Code;
            var (host, people) = room is null ? (null, []) : PeopleIn(room);
            if (!await door.MayMeetAsync(me, kind, host, people, cancel)) break;
            var refused = Enter(phone, room!, people);
            if (refused == RoomsErrorCodes.NoRoom) break; // closed meanwhile
            if (refused != ErrorCodes.TryAgain || look == LooksAtTheDoor - 1) return refused;
        }
        _wrongCodes.AttemptAcquire(me).Dispose();
        return RoomsErrorCodes.NoRoom;
    }

    public string? Leave(RoomPhone phone) => In(phone, room => room.Leave(phone, clock.Now()));

    public async Task<string?> ChooseRaidAsync(RoomPhone phone, string? raid)
    {
        await using var scope = scopes.CreateAsyncScope();
        var isOpen = scope.ServiceProvider.GetRequiredService<RoomDoor>().StageOf(raid) is not null;
        return In(phone, room => isOpen ? room.Do(phone, clock.Now(), rules => rules.ChooseRaid(phone.Player, phone.Id, raid!, clock.Now())) : RoomsErrorCodes.RaidClosed);
    }

    public async Task<string?> ChooseUnitsAsync(RoomPhone phone, ChooseRoomUnitsRequest request, CancellationToken cancel)
    {
        if (!phone.MayAsk(clock.Now(), WeightOfDatabase)) return ErrorCodes.TooManyRequests;
        if (phone.Room is null) return NotIn(phone);
        await using var scope = scopes.CreateAsyncScope();
        var choice = await scope.ServiceProvider.GetRequiredService<RoomStarter>().LookAsync(phone.Player, request.Units ?? [], request.Auto ?? [], cancel);
        return phone.Room is { } room ? Tidied(room, room.ChooseUnits(phone, request.Units!, choice, clock.Now())) : NotIn(phone);
    }

    public string? SetReady(RoomPhone phone, SetReadyRequest request) =>
        In(phone, room => room.Do(phone, clock.Now(), rules => rules.SetReady(phone.Player, phone.Id, request.Ready, request.Seen, clock.Now())));

    public string? Remove(RoomPhone phone, int seat) => In(phone, room => room.Do(phone, clock.Now(), rules => rules.Remove(phone.Player, phone.Id, seat, clock.Now())));

    public string? PlayAgain(RoomPhone phone) => In(phone, room => room.Do(phone, clock.Now(), rules => rules.Again(phone.Player, phone.Id, clock.Now())));

    public string? Say(RoomPhone phone, int phrase) => In(phone, room => room.Say(phone, phrase, clock.Now()));

    public string? Tap(RoomPhone phone, RoomTapRequest request) => In(phone, room => room.Do(phone, clock.Now(), rules =>
        rules.Offer(phone.Player, phone.Id, new(request.RequestId, request.SeenTick, request.Unit, (Sim.InputAction)request.Action, request.Target))));

    // ---- What the job and the end of the server ask

    /// <summary>Saved by whatever server. The phone of this player may be here.</summary>
    public void Show(Guid player, RoomReward reward)
    {
        if (_phones.TryGetValue(player, out var phone)) phone.Show(screen => screen.OnReward(reward));
    }

    /// <summary>
    /// For good. Nobody can come in any more, every fight is cancelled and its energy goes back, and everybody hangs up. What is not
    /// saved in time is done by another server, or by this one when it is there again.
    /// </summary>
    public async Task StopAsync(CancellationToken cancel)
    {
        if (_stops) return; // the host can be asked twice
        _stops = true;
        foreach (var live in _live.Values) CloseForStop(live);
        foreach (var phone in _phones.Values) phone.Close(RoomsErrorCodes.ServerStops);
        try
        {
            while (!_work.IsEmpty) await Task.WhenAll(_work.Keys).WaitAsync(TimeSpan.FromSeconds(_settings.StopSeconds), cancel);
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException)
        {
            log.LogWarning("The server stops while {Count} fights are not saved. The next server ends them, and nobody loses anything", _open.Count);
        }
        await _stopping.CancelAsync();
        await loops.ShutdownAsync(TimeSpan.Zero);
    }

    public void Dispose()
    {
        _stopping.Dispose();
        _wrongCodes.Dispose();
    }

    /// <summary>Whether another room would take time from those that play already.</summary>
    private bool IsBusy => loops.Loopers.Average(loop => loop.LastProcessingDuration.TotalMilliseconds) > _settings.BusyFromMs;

    // ---- The loop and the work beside it

    /// <summary>One room, 30 times a second, on the thread of its loop.</summary>
    /// <returns>Whether there is a next time.</returns>
    private bool Frame(LiveRoom live)
    {
        switch (live.Frame(clock.Now()))
        {
            case RoomWork.Start start: Work(() => StartAsync(live, start)); break;
            case RoomWork.End end: Work(() => EndAsync(live, end.Report)); break;
        }
        return !Tidy(live);
    }

    private void Work(Func<Task> work)
    {
        var task = Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception e)
            {
                log.LogError(e, "Work for a raid room failed. RoomJob finishes what is left");
            }
        });
        _work[task] = 0;
        _ = task.ContinueWith(done => _work.TryRemove(done, out _), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    [SuppressMessage("Design", "CA1031", Justification = "Whatever it was, the room has to hear that there is no fight")]
    private async Task StartAsync(LiveRoom live, RoomWork.Start start)
    {
        var order = start.Order;
        PaidFight? paid = null;
        Guid? putOut = null;
        var why = RoomsErrorCodes.Changed;
        _open[order.FightId] = order.Payer; // before it is written down, so that it is never without a server
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            (paid, putOut) = await scope.ServiceProvider.GetRequiredService<RoomStarter>().StartAsync(start, _stopping.Token);
        }
        catch (RefusedException e)
        {
            why = e.Message;
        }
        catch (Exception e)
        {
            log.LogError(e, "Fight {Fight} of raid {Raid} did not begin", order.FightId, order.Raid);
            why = Faults.IsPassing(e) ? ErrorCodes.TryAgain : RoomsErrorCodes.Broken;
        }
        if (paid is null)
        {
            // If it was written down after all, nobody says any more that it is alive, and RoomJob gives the energy back.
            _open.TryRemove(order.FightId, out _);
            live.DidNotBegin(order, why, putOut, clock.Now());
            Tidy(live);
        }
        else if (!Begin(live, paid)) await EndAsync(live, FightReport.Cancelled(order.FightId, order.Payer));
    }

    /// <summary>From here on somebody has paid. Whatever goes wrong, the fight has to get an end.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "Said above")]
    private bool Begin(LiveRoom live, PaidFight paid)
    {
        try
        {
            return live.Begin(paid, clock.Now());
        }
        catch (Exception e)
        {
            log.LogError(e, "Fight {Fight} is paid, but its room cannot play it. It is cancelled", paid.Order.FightId);
            return false;
        }
    }

    /// <summary>First the end, once and for all. Then to everybody what it brings, one after the other.</summary>
    private async Task EndAsync(LiveRoom live, FightReport report)
    {
        if (await SaveEndAsync(report) is not { } saved) return;
        _open.TryRemove(report.Fight, out _);
        live.Settled(report.Fight, RoomEnds.ToOutcome(saved.Result), clock.Now());
        Tidy(live);
        foreach (var player in saved.Players.Where(one => one.State == RoomStore.Owed)) await PayAsync(report.Fight, player.Player);
    }

    /// <summary>Until it is saved: a win is not lost because the database is away for a minute. RoomJob keeps the fight alive meanwhile.</summary>
    /// <returns>Null: the server stops before that.</returns>
    private async Task<SavedFight?> SaveEndAsync(FightReport report)
    {
        for (var wait = TimeSpan.FromMilliseconds(250); ; wait = wait < TimeSpan.FromSeconds(10) ? 2 * wait : wait)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<RoomEnder>().EndAsync(report, _stopping.Token);
            }
            catch (Exception e) when (!_stopping.IsCancellationRequested)
            {
                log.LogError(e, "The end of room fight {Fight} is not saved yet. Next try in {Wait}", report.Fight, wait);
            }
            catch (Exception e)
            {
                log.LogWarning(e, "The end of room fight {Fight} is not saved, and the server stops", report.Fight);
                return null;
            }
            await Task.Delay(wait, _stopping.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task PayAsync(Guid fight, Guid player)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<RoomEnder>().PayAsync(fight, player, _stopping.Token) is { } reward) Show(player, reward);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Player {Player} is still owed the reward of room fight {Fight}. RoomJob tries again", player, fight);
        }
    }

    private void CloseForStop(LiveRoom live)
    {
        if (live.Close(RoomsErrorCodes.ServerStops) is { } end) Work(() => EndAsync(live, end.Report));
        Tidy(live);
    }

    // ---- Small things

    /// <returns>Whether the room is closed.</returns>
    private bool Tidy(LiveRoom live)
    {
        if (live.NeedsTidying(out var isClosed)) rooms.Tidy(live.Room);
        if (isClosed) _live.TryRemove(live.Room, out _);
        return isClosed;
    }

    private string? Tidied(LiveRoom live, string? answer)
    {
        Tidy(live);
        return answer;
    }

    private string? In(RoomPhone phone, Func<LiveRoom, string?> deed)
    {
        if (!phone.MayAsk(clock.Now())) return ErrorCodes.TooManyRequests;
        return phone.Room is { } room ? Tidied(room, deed(room)) : NotIn(phone);
    }

    private static string NotIn(RoomPhone phone) => phone.IsClosed ? RoomsErrorCodes.OtherPhone : RoomsErrorCodes.NotInRoom;

    private string? Enter(RoomPhone phone, RaidRoom room, HashSet<Guid>? met)
    {
        if (_live.GetValueOrDefault(room) is not { } live) return RoomsErrorCodes.NoRoom; // a moment before or after its life
        var (_, refused) = rooms.Join(phone.Player, room.Code, joined => joined != room ? RoomsErrorCodes.NoRoom
            : live.Enter(phone, clock.Now(), met, () => _phones.GetValueOrDefault(phone.Player) == phone));
        return Tidied(live, refused);
    }

    private static Guid HostOf(RaidRoom room)
    {
        lock (room.Gate) return room.Host;
    }

    private static (Guid? Host, HashSet<Guid> People) PeopleIn(RaidRoom room)
    {
        lock (room.Gate) return (room.Host, [.. room.Seats.Select(seat => seat.Player)]);
    }

    private string? WrongApp(int version, string? configHash) =>
        version != RoomsVersion.Current ? RoomsErrorCodes.WrongVersion
        : configHash != server.LiveHash.ToString() ? RoomsErrorCodes.WrongConfig : null;
}
