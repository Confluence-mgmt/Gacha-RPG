using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Game.Sim;
using Grpc.Core;
using MatchHubOf = System.Func<Game.Net.GameConnection, Game.Contracts.IMatchHubReceiver, System.Threading.Tasks.Task<Game.Net.Live<Game.Contracts.IMatchHub>>>;

namespace Game.RoomScreens
{
    public enum SearchState
    {
        /// <summary>On the way into the line.</summary>
        Connecting,
        Waiting,

        /// <summary>The line to the server broke, and with it the place is gone. The phone tries by itself to get in again.</summary>
        Lost,

        /// <summary>A room with a seat for this player waits: RoomSession.OpenAsync leads into it.</summary>
        Found,

        /// <summary>The server says no, or not any more: StrangerSearch.Ended.</summary>
        Ended,

        /// <summary>The player went, or is in the room.</summary>
        Stopped,
    }

    /// <summary>
    /// The wait for strangers (IMatchHub), from the tap to the room. As RoomSession it knows no screen and decides nothing. What the server says comes in on
    /// any thread and counts from the next Tick on. It never pays anything: only a fight that begins does, in the room.
    /// </summary>
    public sealed class StrangerSearch
    {
        private readonly GameConnection _server;
        private readonly string _raid;
        private readonly IReadOnlyList<string> _regions;
        private readonly object _gate = new object();
        private readonly List<Action> _heard = new List<Action>();
        private long[] _units;
        private Ear? _ear;
        private Live<IMatchHub>? _hub;
        private string _config = "";
        private int _delay;
        private bool _tries, _answers, _faultTold;
        private int _tried;
        private float _wait;
        private Exception? _fault;

        /// <param name="units">As many as a whole raid has, the most liked first.</param>
        /// <param name="regions">Of matching.json.</param>
        public StrangerSearch(GameConnection server, string raid, long[] units, IReadOnlyList<string> regions) => (_server, _raid, _units, _regions) = (server, raid, units, regions);

        /// <summary>The way to the server. A test puts its own line here.</summary>
        public static MatchHubOf Connect { get; set; } = (server, ear) => server.ConnectAsync<IMatchHub, IMatchHubReceiver>(ear);

        /// <summary>Milliseconds that only go up, for how far the server is away.</summary>
        public static Func<long> Clock { get; set; } = () => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

        public SearchState State { get; private set; }

        /// <summary>So long he has been in the line, as the server counts it.</summary>
        public float WaitedMs { get; private set; }

        /// <summary>Nobody was found for a while: he may start with borrowed heroes. It goes when he has answered, and comes again later.</summary>
        public bool Offered { get; private set; }

        /// <summary>He said yes. The server puts a group together with its next look.</summary>
        public bool Fills { get; private set; }

        public MatchFound? Found { get; private set; }

        /// <summary>While State is Ended: a code of MatchingErrorCodes, or of the feature that said no.</summary>
        public string? Ended { get; private set; }
        public SwitchedOff? Off { get; private set; }

        /// <summary>For so long he cannot look again, because he left too often.</summary>
        public float PauseMs { get; private set; }

        /// <summary>A fault of our own, once.</summary>
        public Exception? TakeFault()
        {
            var fault = _fault;
            _fault = null;
            return fault;
        }

        /// <summary>With every picture. True: something is new, or another second has passed.</summary>
        public bool Tick(float milliseconds)
        {
            if (State == SearchState.Stopped) return false;
            var fresh = Hear();
            if (State == SearchState.Waiting) (fresh, WaitedMs) = (fresh | IsNextSecond(WaitedMs, WaitedMs + milliseconds), WaitedMs + milliseconds);
            if (PauseMs > 0)
            {
                var left = Math.Max(0, PauseMs - milliseconds);
                (fresh, PauseMs) = (fresh | IsNextSecond(left, PauseMs) | left <= 0, left);
            }
            if (_tries || State != SearchState.Connecting && State != SearchState.Lost) return fresh;
            if ((_wait -= milliseconds) > 0) return fresh;
            _ = EnterAsync();
            return true;
        }

        private static bool IsNextSecond(float from, float to) => (int)(from / 1000) != (int)(to / 1000);

        /// <summary>"Try now".</summary>
        public void TryNow()
        {
            if (State == SearchState.Lost) (_wait, _tried) = (0, 0);
        }

        /// <summary>To the offer. The last answer counts.</summary>
        public async Task AnswerAsync(bool fill)
        {
            if (_answers || State != SearchState.Waiting || !(_hub is { } hub)) return;
            _answers = true;
            try
            {
                var reply = await hub.AskAsync(line => line.Answer(new AnswerMatchRequest { RequestId = Guid.NewGuid(), Fill = fill }));
                if (hub != _hub || State != SearchState.Waiting) return;
                // "Not waiting": a group was found at this very moment, and that is on its way. "Not offered": the wait began anew, and the offer comes again.
                if (reply.Refused == null) (Offered, Fills) = (false, fill);
                else if (reply.Refused == MatchingErrorCodes.NotOffered) Offered = false;
            }
            catch (RpcException e) when (ServerFaults.CodeOf(e) != null) { } // the line is well, and he can tap again
            catch (Exception e) when (RoomSession.IsLine(e))
            {
                if (hub == _hub && State == SearchState.Waiting) Broke();
            }
            finally { _answers = false; }
        }

        /// <summary>Other units, in the same place of the line.</summary>
        public async Task ChooseAsync(long[] units)
        {
            _units = units; // whatever comes of this line, the next one takes them along
            if (State != SearchState.Waiting || !(_hub is { } hub) || !(_ear is { } ear)) return;
            try { Take(await hub.AskAsync(line => line.Join(Request())), ear); }
            catch (Exception e) when (RoomSession.IsLine(e))
            {
                if (ear == _ear && State == SearchState.Waiting) Broke();
            }
        }

        /// <summary>
        /// He goes. In the line that costs nothing. When a group was found, or nobody knows, his seat is given back at once: else the others would wait
        /// for him, and the next door would lead him into that room.
        /// </summary>
        public async Task StopAsync()
        {
            var (was, hub) = (State, _hub);
            if (was == SearchState.Stopped) return;
            Drop(false);
            State = SearchState.Stopped;
            var sits = was == SearchState.Found;
            if (hub != null)
            {
                if (was == SearchState.Waiting)
                {
                    try { sits = (await hub.AskAsync(line => line.Leave(new LeaveMatchRequest { RequestId = Guid.NewGuid() }))).Refused is { } no && no != MatchingErrorCodes.OtherPhone; }
                    catch (Exception e) when (RoomSession.IsLine(e)) { sits = true; }
                }
                await EndAsync(hub);
            }
            if (!sits) return;
            try
            {
                var player = (await _server.Service<IPlayerService>().GetState()).PlayerId;
                await Goodbye.Say(_server, player, _config, null, Task.FromResult(false));
            }
            catch (RpcException) { } // no line at all: the seat goes by itself, seconds later
        }

        /// <summary>The room has him now, and it is the room that he leaves.</summary>
        public void Arrived()
        {
            Drop();
            State = SearchState.Stopped;
        }

        private async Task EnterAsync()
        {
            _tries = true;
            try
            {
                Drop();
                var ear = new Ear(this);
                _ear = ear;
                // Before he waits: it would lead the leave of the last room into the next one.
                await Goodbye.BeforeAsync(_server);
                await MeasureAsync();
                if (ear != _ear) return;
                var hub = await Connect(_server, ear);
                if (ear != _ear)
                {
                    await EndAsync(hub);
                    return;
                }
                _hub = hub;
                Watch(hub, ear);
                Take(await hub.AskAsync(line => line.Join(Request())), ear);
            }
            catch (RpcException e)
            {
                if (State == SearchState.Stopped || State == SearchState.Found || State == SearchState.Ended) return;
                if (ServerFaults.Of(e) == ServerFault.UpdateNeeded) End(MatchingErrorCodes.WrongVersion, null, 0);
                else if (ServerFaults.Of(e) == ServerFault.Refused && ServerFaults.CodeOf(e) is { } code) Refused(code, null, 0);
                else Broke();
            }
            catch (Exception e)
            {
                if (State == SearchState.Stopped || State == SearchState.Found || State == SearchState.Ended) return;
                if (!RoomSession.IsLine(e) && !_faultTold) (_fault, _faultTold) = (e, true);
                Broke();
            }
            finally { _tries = false; }
        }

        /// <summary>
        /// The rules ask how far each region is away. There is one server, and it is all of them: a question to it says it. The better of two, because the
        /// first one after a pause makes the connection too.
        /// </summary>
        private async Task MeasureAsync()
        {
            var best = long.MaxValue;
            for (var i = 0; i < 2; i++)
            {
                var began = Clock();
                _config = (await _server.Service<IPlayerService>().GetConfigVersion()).ContentHash;
                best = Math.Min(best, Clock() - began);
            }
            _delay = (int)Math.Max(0, Math.Min(best, 60_000));
        }

        private JoinMatchRequest Request() => new JoinMatchRequest
        {
            RequestId = Guid.NewGuid(),
            Version = RoomsVersion.Current,
            ConfigHash = _config,
            SimVersion = SimInfo.Version,
            Raid = _raid,
            Units = _units,
            Delays = _regions.Select(region => new RegionDelay { Region = region, Ms = _delay }).ToArray(),
        };

        private void Take(MatchReply reply, Ear ear)
        {
            if (ear != _ear || State == SearchState.Found || State == SearchState.Ended || State == SearchState.Stopped) return;
            if (reply.Refused is { } no)
            {
                Refused(no, reply.Off, reply.PauseMs);
                return;
            }
            // Other units in the same place: what was offered still is.
            if (State != SearchState.Waiting) (Offered, Fills) = (false, false);
            (State, WaitedMs, _tried) = (SearchState.Waiting, reply.WaitedMs, 0);
        }

        private void Refused(string code, SwitchedOff? off, int pauseMs)
        {
            // Found, and the word of it got lost with the last line. Or he sits somewhere from before: that room is his in any case.
            if (code == MatchingErrorCodes.InARoom) Find(null);
            else if (code == ErrorCodes.TryAgain || code == ErrorCodes.TooManyRequests) Broke();
            else End(code, off, pauseMs);
        }

        private void Find(MatchFound? found)
        {
            (State, Found, Offered) = (SearchState.Found, found, false);
            Drop(); // the rest happens in the room
        }

        private void End(string code, SwitchedOff? off, int pauseMs)
        {
            Drop();
            (State, Ended, Off, PauseMs, Offered) = (SearchState.Ended, code, off, pauseMs, false);
        }

        private void Broke()
        {
            Drop();
            _wait = RoomSession.Pauses[Math.Min(_tried++, RoomSession.Pauses.Length - 1)];
            (State, WaitedMs, Offered, Fills) = (SearchState.Lost, 0, false, false);
        }

        private void Drop(bool ends = true)
        {
            var hub = _hub;
            (_hub, _ear) = (null, null);
            if (ends && hub != null) _ = EndAsync(hub);
        }

        private static async Task EndAsync(Live<IMatchHub> hub)
        {
            try { await hub.EndAsync(); }
            catch (Exception e) when (RoomSession.IsLine(e)) { }
        }

        private async void Watch(Live<IMatchHub> hub, Ear ear)
        {
            try { await hub.GoneAsync(); }
            catch (Exception) { } // it says in many ways that the line is gone
            Hear(ear, () =>
            {
                if (State == SearchState.Waiting) Broke();
            });
        }

        private bool Hear()
        {
            Action[] heard;
            lock (_gate)
            {
                heard = _heard.ToArray();
                _heard.Clear();
            }
            foreach (var one in heard) one();
            return heard.Length > 0;
        }

        private void Hear(Ear from, Action what)
        {
            lock (_gate)
                _heard.Add(() =>
                {
                    if (from == _ear && State != SearchState.Stopped) what();
                });
        }

        /// <summary>What one connection hears. A late word of an old one is not for this wait any more.</summary>
        private sealed class Ear : IMatchHubReceiver
        {
            private readonly StrangerSearch _of;

            public Ear(StrangerSearch of) => _of = of;

            public void OnOffer(MatchOffer offer) => _of.Hear(this, () =>
            {
                if (!_of.Fills) _of.Offered = true;
                _of.WaitedMs = Math.Max(_of.WaitedMs, offer.WaitedMs);
            });

            public void OnFound(MatchFound found) => _of.Hear(this, () => _of.Find(found));
            public void OnEnded(MatchEnded ended) => _of.Hear(this, () => _of.Refused(ended.Code, ended.Off, ended.PauseMs));
        }
    }
}
