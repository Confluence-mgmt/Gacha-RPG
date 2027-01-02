using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Grpc.Core;
using MessagePack;

namespace Game.RoomScreens.Tests
{
    /// <summary>
    /// The line for strangers, as far as the page sees it: the rules of server/Game.Server/Matching/README.md with one phone. Others come when a test calls
    /// Find. That the real server says the same is held in client/Dotnet/ServerTests/RealRoomTests.Strangers.cs.
    /// </summary>
    public sealed class FakeStrangers : IDisposable
    {
        public const int GatherMs = 10_000, PauseMs = 30_000;

        private readonly Func<GameConnection, IMatchHubReceiver, Task<Live<IMatchHub>>> _before = StrangerSearch.Connect;
        private readonly Func<long> _clock = StrangerSearch.Clock;
        private readonly FakeRooms _all;
        private Line? _line;
        private float _offerIn;
        private bool _fills, _offered;

        public FakeStrangers(FakeRooms all)
        {
            _all = all;
            StrangerSearch.Clock = () => Clock();
            StrangerSearch.Connect = (_, ear) =>
            {
                if (_all.Offline) throw new RpcException(new Status(StatusCode.Unavailable, "Error connecting to subchannel."));
                _line?.End();
                _line = new Line(this, ear);
                Connects++;
                return Task.FromResult(Live.Over<IMatchHub, IMatchHubReceiver>(_line));
            };
        }

        public Func<long> Clock { get; set; } = () => 0;
        public int Connects { get; private set; }

        /// <summary>The phone, as its newest line hears it.</summary>
        public IMatchHubReceiver Phone => _line!.Phone;

        /// <summary>What the player waits with. Null: he is not in the line.</summary>
        public JoinMatchRequest? Waits { get; private set; }
        public float WaitedMs { get; private set; }

        /// <summary>Every request that came, by its name.</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>The next request gets this for an answer and does nothing.</summary>
        public MatchReply? No { get; set; }

        /// <summary>The tags of those who lend, for a raid with borrowed heroes.</summary>
        public (int Tag, string Name)[] Lenders { get; set; } = { (777_001, "Marlow"), (777_002, ""), (777_003, "Ines") };

        /// <summary>So often he left before.</summary>
        public int Leaves { get; set; }

        /// <summary>The word that a group was found does not reach the phone: the line breaks before.</summary>
        public bool LosesFound { get; set; }

        private bool _findsAtOnce;

        /// <summary>He alone with borrowed heroes: now, or as soon as he waits. For a test in which nobody turns the clock.</summary>
        public void FindNow()
        {
            _findsAtOnce = Waits == null;
            if (Waits != null) Find();
        }

        /// <summary>A group: he and these. The room holds his seat.</summary>
        public FakeRoom Find(params int[] tags)
        {
            var line = _line!;
            var room = _all.OpenGroup(Waits!.Raid, Waits.Units, tags);
            var free = Enumerable.Range(0, 4).Where(n => room.Seats.All(s => s.Number != n)).ToArray();
            room.Borrowed = Lenders.Zip(free, (lent, seat) => new RoomBorrowed { Seat = seat, Tag = lent.Tag, Name = lent.Name }).ToArray();
            Waits = null;
            if (LosesFound) Cut();
            else line.Say(r => r.OnFound(new MatchFound { Raid = room.Raid, Players = tags.Length + 1, JoinWithinMs = GatherMs }));
            return room;
        }

        public void End(string code, SwitchedOff? off = null, bool ends = false)
        {
            Waits = null;
            _line!.Say(r => r.OnEnded(new MatchEnded { Code = code, Off = off, Ends = ends }));
            if (ends) Cut();
        }

        /// <summary>The line breaks without a word. Nobody keeps a place without one.</summary>
        public void Cut()
        {
            var line = _line;
            (_line, Waits) = (null, null);
            line?.End();
        }

        public void Pass(float milliseconds)
        {
            if (Waits == null) return;
            WaitedMs += milliseconds;
            if (_fills)
            {
                Find();
                return;
            }
            if ((_offerIn -= milliseconds) > 0) return;
            (_offerIn, _offered) = (_all.Config.Matching!.OfferAfterMs, true);
            _line!.Say(r => r.OnOffer(new MatchOffer { WaitedMs = (int)WaitedMs }));
        }

        private MatchReply Join(JoinMatchRequest request)
        {
            if (request.Version != RoomsVersion.Current) return new MatchReply { Refused = MatchingErrorCodes.WrongVersion };
            if (request.SimVersion != _all.SimVersion) return new MatchReply { Refused = ErrorCodes.UpdateNeeded };
            if (request.ConfigHash != new string('a', 64)) return new MatchReply { Refused = MatchingErrorCodes.WrongConfig };
            if (request.Units.Length != 4) return new MatchReply { Refused = MatchingErrorCodes.ChooseUnits };
            if (!request.Delays.Any(d => _all.Config.Matching!.Regions.Contains(d.Region))) return new MatchReply { Refused = MatchingErrorCodes.NoRegion };
            if (_all.Mine != null) return new MatchReply { Refused = MatchingErrorCodes.InARoom };
            var stage = _all.Config.Tables.StageTable.FindById(_all.StageOf(request.Raid));
            if (_all.Player.Energy.Points < stage.Energy) return new MatchReply { Refused = MatchingErrorCodes.NotEnoughEnergy };
            if (Waits == null) (WaitedMs, _offerIn, _fills, _offered) = (0, _all.Config.Matching!.OfferAfterMs, false, false);
            Waits = request;
            if (_findsAtOnce)
            {
                _findsAtOnce = false;
                Find();
                return new MatchReply();
            }
            return new MatchReply { WaitedMs = (int)WaitedMs };
        }

        private MatchReply Leave()
        {
            if (Waits == null) return new MatchReply { Refused = MatchingErrorCodes.NotWaiting };
            Waits = null;
            return new MatchReply { PauseMs = ++Leaves > _all.Config.Matching!.FreeLeaves ? PauseMs : 0 };
        }

        private MatchReply Answer(bool fill)
        {
            if (Waits == null) return new MatchReply { Refused = MatchingErrorCodes.NotWaiting };
            if (!_offered) return new MatchReply { Refused = MatchingErrorCodes.NotOffered };
            _fills = fill;
            return new MatchReply();
        }

        public void Dispose()
        {
            StrangerSearch.Connect = _before;
            StrangerSearch.Clock = _clock;
        }

        private sealed class Line : IMatchHub
        {
            private readonly FakeStrangers _of;
            private readonly IMatchHubReceiver _phone;
            private readonly TaskCompletionSource<bool> _gone = new TaskCompletionSource<bool>();

            public Line(FakeStrangers of, IMatchHubReceiver phone) => (_of, _phone) = (of, phone);

            public IMatchHubReceiver Phone => _phone;
            public void Say(Action<IMatchHubReceiver> what) => what(_phone);
            public void End() => _gone.TrySetResult(true);

            public Task<MatchReply> Join(JoinMatchRequest r) => Do("Join", r, _of.Join);
            public Task<MatchReply> Leave(LeaveMatchRequest r) => Do("Leave", r, _ => _of.Leave());
            public Task<MatchReply> Answer(AnswerMatchRequest r) => Do("Answer", r, x => _of.Answer(x.Fill));
            public IMatchHub FireAndForget() => throw new NotSupportedException();

            public Task DisposeAsync()
            {
                if (_of._line == this) (_of._line, _of.Waits) = (null, null);
                End();
                return Task.CompletedTask;
            }

            public Task WaitForDisconnect() => _gone.Task;

            private Task<MatchReply> Do<T>(string name, T request, Func<T, MatchReply> deed) where T : IChangeRequest
            {
                if (request.RequestId == Guid.Empty) throw new InvalidOperationException("a request without an id");
                _of.Calls.Add(name);
                if (_of._all.IsMute) return new TaskCompletionSource<MatchReply>().Task;
                if (_of._line != this) return Task.FromException<MatchReply>(new RpcException(new Status(StatusCode.Unavailable, "The line is gone.")));
                if (_of.No is { } no)
                {
                    _of.No = null;
                    return Task.FromResult(no);
                }
                var reply = deed(MessagePackSerializer.Deserialize<T>(MessagePackSerializer.Serialize(request)));
                return Task.FromResult(MessagePackSerializer.Deserialize<MatchReply>(MessagePackSerializer.Serialize(reply)));
            }
        }
    }
}
