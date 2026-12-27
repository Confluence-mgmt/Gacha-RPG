using System.Net.Sockets;
using Game.Contracts;
using Game.Sim;
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion.Client;

namespace Game.RoomBots;

/// <summary>
/// One connection of one player, as the app has it. It knows only what the server tells it, plays the fight itself and compares every hash. A phone that lost its connection is thrown away, and
/// the player takes a new one: that one gets the whole fight again.
/// </summary>
public sealed class Phone : IRoomHubReceiver, IAsyncDisposable
{
    private static readonly TimeSpan AnswerWithin = TimeSpan.FromSeconds(30);

    /// <summary>A few ticks, and still within the second for which the server knows the id.</summary>
    private const int AgainAfterMs = 100;

    private readonly Lock _gate = new();
    private readonly PhoneFacts _facts;
    private readonly Rulebook _rules;
    private readonly GrpcChannel _channel;
    private readonly CallOptions _options;
    private IEnumerator<PlannedTap>? _taps;
    private IRoomHub? _hub;
    private BadLine? _line;
    private Battle? _battle;
    private readonly List<BattleInput> _inputs = [];
    private (int Seat, int Unit, AutoMode[] Auto)[] _units = [];
    private (Func<bool> Done, TaskCompletionSource Is)? _waiting;

    /// <summary>Without a server: for whoever says to it what a server would.</summary>
    public Phone(Rulebook rules, PhoneFacts facts) : this("http://127.0.0.1:1", new(default, "", []), new(0, 0, 0, 0), rules, facts) { }

    private Phone(string address, Account account, LinePlan line, Rulebook rules, PhoneFacts facts)
    {
        (_rules, _facts) = (rules, facts);
        _channel = GrpcChannel.ForAddress(address, new()
        {
            DisposeHttpClient = true,
            HttpHandler = new SocketsHttpHandler
            {
                UseProxy = false,
                ConnectCallback = async (to, cancel) =>
                {
                    var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                    try
                    {
                        await socket.ConnectAsync(to.DnsEndPoint, cancel);
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                    return _line = new BadLine(socket, line, () => Tick, facts.Holes.Enqueue);
                },
            },
        });
        _options = new(new() { { "authorization", "Bearer " + account.Token } });
    }

    public RoomInfo? Room { get; private set; }

    public RoomFightInfo? Fight { get; private set; }

    public RoomResult? Result { get; private set; }

    public RoomClosed? Closed { get; private set; }

    /// <summary>The connection has ended, and nobody here wanted that.</summary>
    public string? Dropped { get; private set; }

    /// <summary>On the screen.</summary>
    public int Tick => _battle?.State.Tick ?? -1;

    public RoomSeat? Me => Room is { } room ? Array.Find(room.Seats, seat => seat.Number == room.You) : null;

    public static async Task<Phone> ConnectAsync(string address, Account account, LinePlan line, Rulebook rules, PhoneFacts facts)
    {
        var phone = new Phone(address, account, line, rules, facts);
        try
        {
            phone._hub = await StreamingHubClient.ConnectAsync<IRoomHub, IRoomHubReceiver>(phone._channel, phone, option: phone._options).WaitAsync(AnswerWithin);
        }
        catch
        {
            await phone.DisposeAsync();
            throw;
        }
        _ = phone.WatchAsync();
        return phone;
    }

    /// <summary>One request, and what the server says to it.</summary>
    public async Task<string?> AskAsync(Func<IRoomHub, Task<RoomAnswer>> deed) => (await deed(_hub!).WaitAsync(AnswerWithin)).Refused;

    public async Task<LastRoomFight?> LastAsync() =>
        (await MagicOnionClient.Create<IRoomService>(_channel).WithOptions(_options.WithDeadline(DateTime.UtcNow + AnswerWithin)).GetLastRoomFight()).Last;

    /// <summary>From now on this player taps, as planned. What was planned for before the tick on the screen is over.</summary>
    public void Play(IEnumerable<PlannedTap> taps)
    {
        lock (_gate) _taps = Next(taps.GetEnumerator(), Tick);

        static IEnumerator<PlannedTap>? Next(IEnumerator<PlannedTap> all, int after)
        {
            while (all.MoveNext())
                if (all.Current.Tick > after) return all;
            return null;
        }
    }

    /// <summary>Looked at after every message. One at a time can wait.</summary>
    /// <returns>False: it did not come in time.</returns>
    public async Task<bool> UntilAsync(Func<bool> done, TimeSpan within)
    {
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (done()) return true;
            _waiting = (done, waiting);
        }
        try
        {
            await waiting.Task.WaitAsync(within);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public void Lose(Gone how)
    {
        lock (_gate)
        {
            (_taps, _waiting) = (null, null);
            _facts.Absences.Add(new(Tick, how) { Heard = _line?.HeardAt });
        }
        if (how == Gone.FallsSilent) _line?.FallSilent();
        else _line?.HangUp();
    }

    public async ValueTask DisposeAsync()
    {
        _line?.Dispose(); // first: else it would wait for a goodbye that a silent line never brings
        try
        {
            if (_hub is not null) await _hub.DisposeAsync();
        }
        catch (Exception e) when (e is RpcException or IOException or OperationCanceledException or ObjectDisposedException)
        {
            // It had ended already.
        }
        _channel.Dispose();
    }

    void IRoomHubReceiver.OnRoom(RoomInfo room) => Hear(() =>
    {
        if (Room is { } old && old.Code == room.Code && room.Version < old.Version) _facts.Wrong.Enqueue($"room {room.Version} came after {old.Version}");
        Room = room;
    });

    void IRoomHubReceiver.OnFight(RoomFightInfo fight) => Hear(() =>
    {
        if (_rules.Begin(fight) is not { } battle)
        {
            _facts.Wrong.Enqueue("another beginning");
            return;
        }
        (_battle, Fight) = (battle, fight);
        _facts.Info ??= fight;
        _facts.Seat = Room?.You ?? _facts.Seat;
        _units = [.. battle.State.Units.Take(battle.State.PlayerCount).Select(unit => (unit.Setup.PlayerSlot, unit.Setup.UnitSlot, Enumerable.Range(0, AutoState.Slots).Select(slot => unit.Auto[(AutoSlot)slot]).ToArray()))];
        if (_facts.Absences is [.., { Back: null } away]) away.Back = fight.Tick;
        _inputs.Clear();
        Step(fight.Tick, fight.Inputs);
    });

    void IRoomHubReceiver.OnSteps(RoomSteps steps) => Hear(() =>
    {
        if (_battle is null || steps.Tick <= Tick)
        {
            _facts.Wrong.Enqueue($"steps to {steps.Tick} at tick {Tick}");
            return;
        }
        var isDue = steps.Tick / SimInfo.TicksPerSecond > Tick / SimInfo.TicksPerSecond;
        Step(steps.Tick, steps.Inputs);
        if (isDue) _facts.HashesDue++;
        if (steps.Hash is not { } hash)
        {
            if (isDue) _facts.Wrong.Enqueue($"no hash with the steps to {steps.Tick}");
            return;
        }
        if (hash == _battle.StateHash()) _facts.Hashes++;
        else _facts.Wrong.Enqueue($"another state after tick {steps.Tick} of fight {Fight!.Fight}");
    });

    void IRoomHubReceiver.OnResult(RoomResult result) => Hear(() =>
    {
        if (_battle is not null && Fight!.Fight == result.Fight) (_facts.End, _facts.Played) = ((Tick, _battle.StateHash(), _battle.State.Outcome), new(Tick, true, _inputs, _units));
        else _facts.Wrong.Enqueue($"the result of fight {result.Fight}, which was never shown");
        (Result, _taps) = (result, null);
    });

    void IRoomHubReceiver.OnReward(RoomReward reward) { } // Pay.cs looks at what the database has: most phones have gone by now

    void IRoomHubReceiver.OnPhrase(RoomPhrase phrase) { }

    void IRoomHubReceiver.OnClosed(RoomClosed closed) => Hear(() => Closed = closed);

    private void Hear(Action what)
    {
        lock (_gate)
        {
            try
            {
                what();
            }
            catch (Exception e)
            {
                _facts.Wrong.Enqueue($"the phone broke: {e}");
            }
            if (_waiting is { } waiting && waiting.Done())
            {
                _waiting = null;
                waiting.Is.TrySetResult();
            }
        }
    }

    private void Step(int to, RoomInput[] inputs)
    {
        var next = 0;
        var now = new BattleInput[inputs.Length];
        while (Tick < to)
        {
            if (_battle!.State.Outcome != BattleOutcome.Running)
            {
                _facts.Wrong.Enqueue($"steps to {to}, and here the fight was over at tick {Tick}"); // it stands still from then on
                break;
            }
            var first = next;
            for (; next < inputs.Length && inputs[next].Tick == Tick + 1; next++)
                now[next] = new(inputs[next].Tick, inputs[next].PlayerSlot, inputs[next].UnitSlot, (InputAction)inputs[next].Action, inputs[next].Target);
            _battle.Step(now.AsSpan(first, next - first));
        }
        _inputs.AddRange(now.AsSpan(0, next));
        _facts.Played = new(Tick, false, _inputs, _units);
        if (next < inputs.Length) _facts.Wrong.Enqueue($"an input for tick {inputs[next].Tick} came with the steps to {to}");
        while (_taps is { } taps && taps.Current.Tick <= Tick)
        {
            _ = TapAsync(taps.Current);
            if (!taps.MoveNext()) _taps = null;
        }
    }

    /// <summary>Nobody waits for the answer before the next tap: a slow server must not get fewer of them.</summary>
    private async Task TapAsync(PlannedTap tap)
    {
        var mine = Enumerable.Range(0, Fight!.Units.Length).Where(place => Fight.Units[place].PlayerSlot == Room!.You).ToArray();
        var request = new RoomTapRequest { RequestId = Guid.NewGuid(), SeenTick = Tick, Unit = mine[tap.Unit % mine.Length], Action = (int)tap.Action, Target = tap.Target };
        var fact = new TapFact(Tick, Fight.Units[request.Unit].UnitSlot, tap.Action, tap.Target);
        _facts.Taps.Enqueue(fact);
        await Task.WhenAll(SendAsync(0), tap.IsTwice ? SendAsync(AgainAfterMs) : Task.CompletedTask);

        async Task SendAsync(int afterMs)
        {
            try
            {
                if (afterMs > 0) await Task.Delay(afterMs);
                var no = await AskAsync(hub => hub.Tap(request));
                fact.Answer(no);
                if (no is not null) Count(no);
            }
            catch (Exception e) when (e is RpcException or OperationCanceledException or ObjectDisposedException or IOException or TimeoutException)
            {
                Count("no answer"); // the connection is gone, or it was the last word
            }
        }

        void Count(string code) => _facts.Refused.AddOrUpdate(code, 1, (_, was) => was + 1);
    }

    private async Task WatchAsync()
    {
        var why = "?";
        try
        {
            why = (await _hub!.WaitForDisconnectAsync()).Type.ToString();
        }
        catch (Exception e)
        {
            why = e.GetType().Name;
        }
        Hear(() => Dropped = why);
    }
}
