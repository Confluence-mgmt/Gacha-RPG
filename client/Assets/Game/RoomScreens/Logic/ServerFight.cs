using System;
using System.Collections.Generic;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Sim;

namespace Game.RoomScreens
{
    /// <summary>
    /// The fight of a room for the view: which ticks the server has told, what was tapped in them, and the way of a tap to the server. It keeps
    /// the line alive while the menus are away. The server decides everything. When the phone comes to something else, that is reported and
    /// the truth is asked for.
    /// </summary>
    public sealed class ServerFight : IFightSource
    {
        /// <summary>A tap that could not be told for so long is not what the player wants any more. What he set for the auto rules still is.</summary>
        public const float TapsWaitMs = 1500;

        /// <summary>After "too many" the server takes the next one a moment later.</summary>
        public const float BreathMs = 250;

        /// <summary>So long the truth may take after the phone went wrong, and the end after the server has told one that the phone does not come to.</summary>
        public const float TruthMs = 10_000, EndMs = 1500;

        private const int AtOnce = 8;

        private readonly RoomSession _session;
        private readonly Action<Exception> _report;
        private readonly List<BattleInput> _inputs = new List<BattleInput>();
        private readonly List<Waiting> _taps = new List<Waiting>(), _under = new List<Waiting>();
        private RoomFight _fight;
        private Fight? _shown;
        private float _breath, _since;
        private (int Tick, ulong Hash)? _hash;
        private bool _left;

        private sealed class Waiting
        {
            public Guid Id = Guid.NewGuid();
            public BattleInput Input;
            public float AgeMs;
            public bool IsAuto => Input.Action == InputAction.SetAuto;
        }

        /// <param name="report">Hears what is a fault of ours. The player goes on.</param>
        public ServerFight(RoomSession session, Action<Exception> report)
        {
            (_session, _report) = (session, report);
            _fight = session.Fight ?? throw new ArgumentException("no fight runs in this room", nameof(session));
            Take();
        }

        internal RoomSession Session => _session;
        public Guid Id => _fight.Info.Fight;

        /// <summary>What was told up to the last picture, and Inputs with it. The fight starts on another thread, while the menus still hear the server.</summary>
        public int Tick { get; private set; }

        public IReadOnlyList<BattleInput> Inputs => _inputs;

        /// <summary>What was dealt so far, also in the ticks that nobody saw. For the menu of the fight.</summary>
        public Tally? Tally { get; private set; }

        /// <summary>The phone went wrong in this tick.</summary>
        public int? WrongSince { get; private set; }

        /// <summary>The server's fight has come anew since then: a new view can begin with it.</summary>
        public event Action? TruthCame;

        /// <summary>There is nothing to show any more. The room says why.</summary>
        public event Action? Over;

        public ulong? HashAfter(int tick) => _hash is { } known && known.Tick == tick ? known.Hash : (ulong?)null;

        public void Begins(Fight fight)
        {
            (_shown, Tally) = (fight, new Tally(fight));
            Take(); // the scene took a while to load
        }

        public void Press(BattleInput input)
        {
            if (!_left && WrongSince == null) _taps.Add(new Waiting { Input = input });
        }

        public void Differs(int tick)
        {
            WrongSince = tick;
            _since = 0;
            _report(new InvalidOperationException("A fight of a room went another way on this phone than at the server, in tick " + tick + " of " + _fight.Info.Stage + ". The server's counts."));
            _session.HangUp(); // the way back brings the whole fight anew
        }

        public void Pass(float seconds)
        {
            if (_left) return;
            var ms = seconds > 0 ? seconds * 1000 : 0;
            _session.Tick(ms);
            if (_session.TakeFault() is { } fault) _report(fault);
            if (Take() && WrongSince != null)
            {
                Leave(TruthCame);
                return;
            }
            if (IsOver(ms)) Leave(Over);
            else if (WrongSince == null) Send(ms);
        }

        /// <summary>The menus come, or another view. Nothing that is still under way counts.</summary>
        public void Stop()
        {
            _left = true;
            _taps.Clear();
            Tally?.Stop();
        }

        private void Leave(Action? why)
        {
            Stop();
            why?.Invoke();
        }

        /// <summary>What the server has told since the last time. True: after the line broke all of it came anew. The beginning is the same then.</summary>
        private bool Take()
        {
            var isNew = _session.Fight is { } now && now != _fight && now.Info.Fight == Id;
            if (isNew) _fight = _session.Fight!;
            (Tick, _hash) = _fight.Read(_inputs.Count, one => _inputs.Add(new BattleInput(one.Tick, one.PlayerSlot, one.UnitSlot, (InputAction)one.Action, one.Target)));
            return isNew;
        }

        private bool IsOver(float ms)
        {
            if (WrongSince == null && _shown?.IsOver == true) return false; // the last blow is seen, and the view ends by itself
            if (_session.Line == RoomLine.Closed || _session.Result is { Outcome: RoomOutcome.Cancelled } result && result.Fight == Id) return true;
            // The server says that it is over, and the phone has nothing left to play: the page of the room knows more. An end that came while
            // the line was cut is not told again, but the room is not in this fight any more.
            var isOver = _session.Result?.Fight == Id || _session.Room?.Stage != RoomStage.Fighting || _session.Fight?.Info.Fight != Id;
            _since = isOver || WrongSince != null ? _since + ms : 0;
            return _since >= (isOver ? EndMs : TruthMs);
        }

        private void Send(float ms)
        {
            _breath -= ms;
            foreach (var tap in _taps) tap.AgeMs += ms;
            foreach (var tap in _under) tap.AgeMs += ms; // the way counts too
            _taps.RemoveAll(t => !t.IsAuto && t.AgeMs >= TapsWaitMs);
            if (_session.Line != RoomLine.Open || _shown == null) return;
            for (var once = _taps.Count; once > 0 && _breath <= 0 && _under.Count < AtOnce; once--) // whoever is told "later" waits for the next picture
            {
                var next = _taps.FindIndex(t => !t.IsAuto); // an Arts does not wait behind twenty switches of the auto rules
                var tap = _taps[Math.Max(0, next)];
                _taps.Remove(tap);
                SendAsync(tap);
            }
        }

        private async void SendAsync(Waiting tap)
        {
            _under.Add(tap);
            RoomAnswer? answer = null;
            try { answer = await _session.TapAsync(tap.Id, tap.Input, _shown!.State.Tick); }
            catch (Exception e)
            {
                _report(e);
                return;
            }
            finally { _under.Remove(tap); }
            if (answer != null && answer.Refused == null) return;
            switch (answer?.Refused)
            {
                case null: // the line broke. The same id: if it did arrive, it counts once
                case RoomsErrorCodes.InputLate: // nothing happened, and the tick on the screen is another one by now
                    break;
                case ErrorCodes.TooManyRequests:
                case ErrorCodes.TryAgain:
                    _breath = BreathMs;
                    break;
                default: return; // the fight is over, or this tap is none
            }
            _taps.Insert(0, tap);
        }
    }
}
