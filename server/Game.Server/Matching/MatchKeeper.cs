using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Configs;
using Game.Server.Rooms;
using Microsoft.Extensions.Options;

namespace Game.Server.Matching;

/// <summary>
/// The line of this server: everybody who waits, and their phones. The hub asks it, and <see cref="MatchJob"/> makes it look. The
/// rules are those of <see cref="Matchmaker"/>. Here is the one lock under which one goes from queue to queue: it is never held
/// while something waits, asks the database or takes the lock of a room.
/// </summary>
public sealed class MatchKeeper(
    MatchPlan plan, RaidRooms rooms, RoomKeeper keeper, RoomClock clock, IServiceScopeFactory scopes, ServerConfig server, IOptions<MatchSettings> options, ILogger<MatchKeeper> log) : IDisposable
{
    private const int WeightOfJoin = 10, WeightOfTap = 2;

    /// <summary>More regions than any game has.</summary>
    private const int MostDelays = 50;

    private static readonly string Version = RoomsVersion.Current.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private readonly MatchSettings _settings = options.Value;
    private readonly long _began = clock.Now();
    private readonly Matchmaker? _maker = plan.Terms is not { } terms ? null
        : new(terms.Rules, server.Live.Tables.RaidTable.All.Select(raid => new Raid(raid.Id, 1)), [Version], terms.Regions);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, MatchPhone> _open = []; // every connection that we have not ended, by its own id
    private readonly Dictionary<Guid, MatchPhone> _newest = []; // of each player, one of those above
    private readonly Dictionary<long, Ticket> _tickets = []; // exactly those of _queue.Waiting
    private readonly List<Group> _groups = []; // whose first fight has not begun
    private MatchQueue _queue = MatchQueue.Empty;
    private bool _stops;

    /// <summary>
    /// After a restart everybody joins at once. Each join takes one connection to the database at a time, and only so many of them do it
    /// together: the others wait here, and the rest of the server goes on. One phone asks one thing after the other, so the line is short.
    /// </summary>
    private readonly ConcurrencyLimiter _joins = new(new() { PermitLimit = options.Value.JoinsAtOnce, QueueLimit = 2 * options.Value.MostPhones, QueueProcessingOrder = QueueProcessingOrder.OldestFirst });

    public bool IsOpen => _maker is not null;

    public int PhoneCount
    {
        get { lock (_gate) return _open.Count; }
    }

    public int WaitingCount
    {
        get { lock (_gate) return _queue.Waiting.Count; }
    }

    internal IReadOnlyList<MatchPhone> Phones
    {
        get { lock (_gate) return [.. _open.Values]; }
    }

    public long Now => clock.Now();

    /// <summary>What is remembered of a player who left or was lost. Null: nothing.</summary>
    internal Leaves? LeavesOf(Guid player)
    {
        lock (_gate) return _queue.Leaves.GetValueOrDefault(MatchGroups.NumberOf(player));
    }

    // ---- Phones

    /// <summary>
    /// A newer phone does not end the wait of the one before: it takes over the place in the line when it joins. Until then the older
    /// one goes on waiting, so that opening the app somewhere else costs nobody the place.
    /// </summary>
    public MatchPhone Open(Guid player, Guid id, IMatchHubReceiver screen, Action cut, IReadOnlyList<byte> session)
    {
        var phone = new MatchPhone(player, id, screen, cut, _settings.MessagesPerSecond, clock.Now(), session, log);
        lock (_gate)
        {
            if (_stops) phone.Line.Close(MatchingErrorCodes.ServerStops);
            else if (_open.Count >= _settings.MostPhones && !_newest.ContainsKey(player)) phone.Line.Close(MatchingErrorCodes.ServerFull);
            else
            {
                var older = _newest.GetValueOrDefault(player);
                (_open[id], _newest[player]) = (phone, phone);
                if (older is not null) CloseIfOlder(older);
            }
        }
        return phone;
    }

    /// <summary>The connection has ended, whoever ended it. No ghosts: from here on nobody can be put together with it.</summary>
    public void Gone(MatchPhone phone)
    {
        phone.Line.Gone(clock.Now());
        lock (_gate) Forget(phone);
    }

    public void Dispose() => _joins.Dispose();

    // ---- What a phone asks

    public async Task<MatchReply> JoinAsync(MatchPhone phone, JoinMatchRequest request, CancellationToken cancel)
    {
        if (!phone.Line.MayAsk(clock.Now(), WeightOfJoin)) return No(ErrorCodes.TooManyRequests);
        if (_maker is null) return No(MatchingErrorCodes.Closed);
        if (request.Version != RoomsVersion.Current) return No(MatchingErrorCodes.WrongVersion);
        if (SimDoor.WhyNot(request.SimVersion) is { } old) return No(old);
        if (request.ConfigHash != server.LiveHash.ToString()) return No(MatchingErrorCodes.WrongConfig);
        var (raid, units, sent) = (request.Raid ?? "", request.Units ?? [], request.Delays ?? []);
        if (units.Length != plan.Terms!.Rules.Seats) return No(MatchingErrorCodes.ChooseUnits);
        if (sent.Length > MostDelays || Array.Exists(sent, one => one?.Region is null || one.Ms < 0) || sent.DistinctBy(one => one.Region).Count() != sent.Length) return No(ErrorCodes.BadRequest);
        if (rooms.Of(phone.Player) is not null) return No(MatchingErrorCodes.InARoom);

        var number = MatchGroups.NumberOf(phone.Player);
        MatchEntry? entry;
        using (var place = await _joins.AcquireAsync(1, cancel))
        {
            if (!place.IsAcquired) return No(ErrorCodes.TooManyRequests);
            await using var scope = scopes.CreateAsyncScope();
            (entry, var no, var mustGo) = await scope.ServiceProvider.GetRequiredService<MatchDoor>().LookAsync(phone.Player, raid, units, request.Auto ?? [], cancel);
            if (no is not null)
            {
                // Whichever phone waits hears it, this one or an older one.
                if (mustGo) lock (_gate) End(number, no);
                return new() { Refused = no.Code, Off = no.Off };
            }
        }
        cancel.ThrowIfCancellationRequested();
        CountThoseWhoWent(number); // before the new wait begins, or the next look would count against it

        lock (_gate)
        {
            if (phone.Line.ClosedFor is { } closed) return No(closed);
            if (_newest.GetValueOrDefault(phone.Player) != phone) return No(MatchingErrorCodes.OtherPhone);
            var before = _tickets.GetValueOrDefault(number);
            if (before is not null && before.Phone.Player != phone.Player) return No(ErrorCodes.TryAgain);
            var answer = _maker.Join(_queue, new(number, phone.Id, new(raid, 1), entry!.Power, Version, AgeBand.Older, true,
                sent.ToDictionary(one => one.Region, one => one.Ms), [.. entry.Blocked.Select(MatchGroups.NumberOf)]), Time());
            if (answer.Refused is { } refused) return new() { Refused = CodeOf(refused), PauseMs = Ms(answer.PauseLeft) };
            _queue = answer.Queue;
            _tickets[number] = new(phone, raid, units, entry.Choice);
            if (before is not null) CloseIfOlder(before.Phone);
            return new() { WaitedMs = Ms(_queue.Clock - _queue.Waiting[number].Since) };
        }
    }

    public MatchReply Leave(MatchPhone phone)
    {
        if (!phone.Line.MayAsk(clock.Now(), WeightOfTap)) return No(ErrorCodes.TooManyRequests);
        if (_maker is null) return No(MatchingErrorCodes.NotWaiting);
        lock (_gate)
        {
            var number = MatchGroups.NumberOf(phone.Player);
            var answer = _maker.Leave(_queue, number, phone.Id, Time());
            if (answer.Refused is { } refused) return No(CodeOf(refused));
            (_queue, _) = (answer.Queue, _tickets.Remove(number));
            CloseIfOlder(phone);
            return new() { PauseMs = PauseOf(number) };
        }
    }

    public MatchReply Answer(MatchPhone phone, bool fill)
    {
        if (!phone.Line.MayAsk(clock.Now(), WeightOfTap)) return No(ErrorCodes.TooManyRequests);
        if (_maker is null) return No(MatchingErrorCodes.NotWaiting);
        lock (_gate)
        {
            var answer = _maker.Answer(_queue, MatchGroups.NumberOf(phone.Player), phone.Id, fill);
            if (answer.Refused is { } refused) return No(CodeOf(refused));
            _queue = answer.Queue;
            return new();
        }
    }

    // ---- What the job asks

    /// <summary>
    /// One look at everybody: who of the last groups went away, what has changed about those who wait, and then who plays together.
    /// Only the job calls it, one look after the other. When the database does not answer, nothing has happened, and they wait on.
    /// </summary>
    public async Task LookAsync(CancellationToken cancel)
    {
        LookForIdlePhones(); // also while nobody can wait
        if (_maker is null) return;
        CountThoseWhoWent();
        Dictionary<long, Ticket> asked;
        lock (_gate) asked = new(_tickets);
        if (asked.Count == 0) return;
        await EndOldSessionsAsync(asked.Values, cancel);
        await using var scope = scopes.CreateAsyncScope();
        var news = await scope.ServiceProvider.GetRequiredService<MatchDoor>().NewsAsync(asked.Values.ToDictionary(one => one.Phone.Player, one => one.Raid), cancel);
        var inRooms = asked.Values.Select(one => one.Phone.Player).Where(player => rooms.Of(player) is not null).ToHashSet();
        var takesGroups = keeper.TakesGroups;

        List<(Match Match, Dictionary<Guid, (Ticket Ticket, Waiting Place)> Who)> starts = [];
        lock (_gate)
        {
            foreach (var (number, ticket) in asked)
            {
                if (_tickets.GetValueOrDefault(number)?.Phone.Player != ticket.Phone.Player) continue;
                var player = ticket.Phone.Player;
                if (inRooms.Contains(player)) End(number, new(MatchingErrorCodes.InARoom));
                else if (news.No.TryGetValue(player, out var no) && _tickets[number].Raid == ticket.Raid) End(number, no);
                else foreach (var other in news.Blocks[player]) _queue = _maker.Block(_queue, number, MatchGroups.NumberOf(other));
            }
            // Whoever joined while we asked sits this round out: nobody has looked yet whether the others have blocked this one.
            var before = _queue;
            // So does a phone that says nothing: it may be in a tunnel or gone, and the others would wait for it. It keeps its place.
            var fresh = _tickets.Where(pair => keeper.IsQuiet(pair.Value.Phone.Line) || asked.GetValueOrDefault(pair.Key) is not { } known || known.Raid != pair.Value.Raid).Select(pair => before.Waiting[pair.Key]).ToArray();
            var round = _maker.Round(before with { Waiting = before.Waiting.RemoveRange(fresh.Select(one => one.Who.Player)) }, Time(), RandomNumberGenerator.GetInt32);
            _queue = WithBack(round.Queue, fresh);
            foreach (var match in round.Starts)
            {
                if (!takesGroups)
                {
                    _queue = WithBack(_queue, match.Players.Select(one => before.Waiting[one.Player]));
                    continue;
                }
                starts.Add((match, match.Players.ToDictionary(one => _tickets[one.Player].Phone.Player, one => (_tickets[one.Player], before.Waiting[one.Player]))));
                foreach (var one in match.Players) _tickets.Remove(one.Player);
            }
            foreach (var offer in round.Offers)
                _tickets[offer.Player].Phone.Show(screen => screen.OnOffer(new() { WaitedMs = Ms(_queue.Clock - _queue.Waiting[offer.Player].Since) }));
        }
        foreach (var (match, who) in starts) Begin(match, who);
    }

    /// <summary>For good. The line lives in memory: with the next server everybody joins anew.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _stops = true;
            foreach (var phone in _open.Values) phone.Line.Close(MatchingErrorCodes.ServerStops);
            _queue = MatchQueue.Empty;
            _tickets.Clear();
            _newest.Clear();
            _open.Clear();
        }
    }

    // ---- Small things

    /// <summary>The group gets its room, and everybody in it hears of it. From here on it is the room that knows who is there.</summary>
    private void Begin(Match match, Dictionary<Guid, (Ticket Ticket, Waiting Place)> who)
    {
        var gatherMs = plan.Terms!.GatherMs;
        var players = match.Players.Select(one => who.First(pair => MatchGroups.NumberOf(pair.Key) == one.Player)).ToArray();
        var host = players.First(pair => MatchGroups.NumberOf(pair.Key) == match.Host).Key;
        var (room, refused) = keeper.Open(new RoomGroup(match.Raid.Boss, host, [.. players.Select(pair => new GroupMember(pair.Key, pair.Value.Ticket.Units, pair.Value.Ticket.Choice))], gatherMs));
        Guid[] seated;
        if (room is null) seated = [];
        else lock (room.Gate) seated = [.. room.Seats.Select(seat => seat.Player)];
        lock (_gate)
        {
            if (room is not null) _groups.Add(new(match, room));
            foreach (var (player, (ticket, place)) in players)
            {
                if (seated.Contains(player)) ticket.Phone.Show(screen => screen.OnFound(new() { Raid = match.Raid.Boss, Players = seated.Length, JoinWithinMs = gatherMs }));
                else if (room is not null || refused == RoomsErrorCodes.InAnotherRoom) ticket.Phone.Show(screen => screen.OnEnded(new() { Code = MatchingErrorCodes.InARoom }));
                else if (!_stops && ticket.Phone.IsThere && _tickets.TryAdd(place.Who.Player, ticket)) _queue = WithBack(_queue, [place]); // the server has no room just now
                CloseIfOlder(ticket.Phone);
            }
        }
    }

    /// <summary>Leaving a group counts like leaving the line, or people would do it until they like the others.</summary>
    /// <param name="only">For somebody who joins: just this player. Null: all.</param>
    private void CountThoseWhoWent(long? only = null)
    {
        Group[] groups;
        lock (_gate) groups = [.. _groups.Where(group => only is null || group.Match.Players.Any(one => one.Player == only))];
        foreach (var group in groups)
        {
            var (gone, isOver) = group.Room.GroupNews(); // the gate of the room, and not ours
            lock (_gate)
            {
                foreach (var (player, onPurpose) in gone)
                {
                    var number = MatchGroups.NumberOf(player);
                    if (group.Match.Players.FirstOrDefault(one => one.Player == number) is not { } was) continue;
                    var again = _queue.Waiting.GetValueOrDefault(number);
                    var answer = onPurpose ? _maker!.LeftGroup(_queue, group.Match, number, was.Connection, Time()) : _maker!.LostGroup(_queue, group.Match, number, was.Connection, Time());
                    _queue = answer.Queue;
                    if (answer.Closed is null) continue;
                    // The rules end a wait that began before this was counted. Without a pause there is no reason to: joining a moment later would have worked.
                    _queue = WithBack(_queue, [again!]);
                    if (PauseOf(number) is > 0 and var pause) End(number, new(MatchingErrorCodes.Paused), pause);
                }
                if (isOver) _groups.Remove(group);
            }
        }
    }

    private void LookForIdlePhones()
    {
        var now = clock.Now();
        lock (_gate)
        {
            foreach (var phone in _open.Values.ToArray())
            {
                if (Waits(phone)) phone.Line.IdleSince = null;
                else if (phone.Line.IdleSince is not { } since) phone.Line.IdleSince = now;
                else if (now - since >= _settings.IdlePhoneSeconds * 1000L) Close(phone, MatchingErrorCodes.Idle);
            }
        }
    }

    /// <summary>A session ends with the next login and after some hours. Whoever waits with an old one is told so, and is out of the line when the connection ends.</summary>
    private async Task EndOldSessionsAsync(IReadOnlyCollection<Ticket> asked, CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var live = await scope.ServiceProvider.GetRequiredService<RoomStore>().LiveSessionsAsync([.. asked.Select(one => one.Phone.Line.Session.ToArray())], cancel);
        lock (_gate)
            foreach (var one in asked.Where(one => !live.Contains(Convert.ToHexString([.. one.Phone.Line.Session]))))
                Close(one.Phone, ErrorCodes.NotLoggedIn);
    }

    private bool Waits(MatchPhone phone) => _tickets.GetValueOrDefault(MatchGroups.NumberOf(phone.Player))?.Phone == phone;

    private void Drop(long number)
    {
        if (_tickets.Remove(number)) _queue = _maker!.Remove(_queue, number);
    }

    /// <summary>Out of the line, and the phone hears why. The reason is always one of this player alone.</summary>
    private void End(long number, MatchNo why, int pauseMs = 0)
    {
        if (!_tickets.TryGetValue(number, out var ticket)) return;
        Drop(number);
        ticket.Phone.Show(screen => screen.OnEnded(new() { Code = why.Code, Off = why.Off, PauseMs = pauseMs }));
        CloseIfOlder(ticket.Phone);
    }

    /// <summary>We end this connection. It has no say any more and takes no place, although the network needs a moment for it.</summary>
    private void Close(MatchPhone phone, string code)
    {
        Forget(phone);
        phone.Line.Close(code);
    }

    /// <summary>An older phone may stay as long as it waits, and no longer. Call it after everything that can end a wait or bring a newer phone.</summary>
    private void CloseIfOlder(MatchPhone phone)
    {
        if (!Waits(phone) && _newest.GetValueOrDefault(phone.Player) != phone) Close(phone, MatchingErrorCodes.OtherPhone);
    }

    /// <summary>When it was the newest one, and an older one still waits, that is the newest again.</summary>
    private void Forget(MatchPhone phone)
    {
        _open.Remove(phone.Line.Id);
        var number = MatchGroups.NumberOf(phone.Player);
        if (Waits(phone)) Drop(number);
        if (_newest.GetValueOrDefault(phone.Player) != phone) return;
        if (_open.Values.FirstOrDefault(other => other.Player == phone.Player) is { } older) _newest[phone.Player] = older;
        else _newest.Remove(phone.Player);
    }

    /// <summary>For the rules, which want a time that only goes forward, read while the lock is held.</summary>
    private TimeSpan Time() => TimeSpan.FromMilliseconds(clock.Now() - _began);

    /// <summary>To exactly the places that they had.</summary>
    private static MatchQueue WithBack(MatchQueue queue, IEnumerable<Waiting> places) => queue with { Waiting = queue.Waiting.SetItems(places.Select(one => KeyValuePair.Create(one.Who.Player, one))) };

    private int PauseOf(long number) => _queue.Leaves.TryGetValue(number, out var leaves) && leaves.PausedUntil > _queue.Clock ? Ms(leaves.PausedUntil - _queue.Clock) : 0;

    private static int Ms(TimeSpan? time) => (int)Math.Min(int.MaxValue, Math.Ceiling(time?.TotalMilliseconds ?? 0));

    private static MatchReply No(string code) => new() { Refused = code };

    private static string CodeOf(MatchRefusal why) => why switch
    {
        MatchRefusal.UnknownRaid => RoomsErrorCodes.RaidClosed,
        MatchRefusal.UpdateNeeded => MatchingErrorCodes.WrongVersion,
        MatchRefusal.BadDelay => ErrorCodes.BadRequest,
        MatchRefusal.NoRegion => MatchingErrorCodes.NoRegion,
        MatchRefusal.TooManyBlocked => MatchingErrorCodes.TooManyBlocked,
        MatchRefusal.Paused => MatchingErrorCodes.Paused,
        MatchRefusal.NotWaiting => MatchingErrorCodes.NotWaiting,
        MatchRefusal.NotOffered => MatchingErrorCodes.NotOffered,
        _ => throw new ArgumentOutOfRangeException(nameof(why), why, "the door has asked this before"),
    };

    /// <summary>What the rules need not know of somebody who waits.</summary>
    private sealed record Ticket(MatchPhone Phone, string Raid, long[] Units, RoomChoice Choice);

    private sealed record Group(Match Match, RaidRoom Room);
}
