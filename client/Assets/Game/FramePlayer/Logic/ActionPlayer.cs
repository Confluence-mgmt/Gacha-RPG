using System;

namespace Game.FramePlayer
{
    /// <summary>
    /// Which frame a figure shows now. One clock for all its parts. It has no time of its own: whoever owns it says how much
    /// went by, so the display can stand still while the sim waits (ruling R6), and tests need no clock. See README.md beside it.
    /// </summary>
    public sealed class ActionPlayer
    {
        /// <summary>An hour. Every frame of a step is gone through, so a step without a limit might never end. A longer one is a mistake.</summary>
        public const double LongestStep = 3600;

        private FigureAction? _action;
        private FrameEvent[] _events = Array.Empty<FrameEvent>();
        private int _told;
        private double _into; // How much of the frame is over, 0 to 1.
        private double _speed = 1;
        private bool _moving;

        public ActionPlayer(Figure figure) => Figure = figure ?? throw new ArgumentNullException(nameof(figure));

        /// <summary>Hits, effects and ends, in their order, each on its frame. Also those of frames that a long step passes over.</summary>
        public event Action<FrameEvent>? Happened;

        public Figure Figure { get; }

        /// <summary>Null until the first Play.</summary>
        public FigureAction? Action => _action;

        /// <summary>From 1. 0 until the first Play.</summary>
        public int Frame { get; private set; }

        /// <summary>An action without a loop is over. It stays on its last frame until the next Play.</summary>
        public bool Ended { get; private set; }

        /// <summary>Stands still, whatever Advance says. Nothing is lost or made up for afterwards.</summary>
        public bool Paused { get; set; }

        /// <summary>1 is normal, 2 twice as fast, 0 stands still.</summary>
        public double Speed
        {
            get => _speed;
            set => _speed = value >= 0 && value <= 100 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "a speed is from 0 to 100");
        }

        /// <summary>
        /// Starts an action at frame 1, also when it plays already. False when the figure does not have it: then nothing changes.
        /// So Play("true_arts") || Play("arts") takes the first there is.
        /// </summary>
        public bool Play(string action)
        {
            if (!Figure.Has(action)) return false;
            _action = Figure.Action(action);
            Ended = false;
            _into = 0;
            Enter(1);
            return true;
        }

        /// <summary>Lets time go by, in seconds. The events of frame 1 come with the first call after Play, even if that is Advance(0).</summary>
        public void Advance(double seconds)
        {
            if (!(seconds >= 0 && seconds <= LongestStep)) throw new ArgumentOutOfRangeException(nameof(seconds), seconds, $"a step is from 0 to {LongestStep} seconds");
            if (_moving) throw new InvalidOperationException("Advance was called from inside of an event. Play, Speed and Paused are fine there");
            _moving = true;
            try { Move(seconds); }
            finally { _moving = false; }
        }

        /// <summary>Jumps to a frame of the action and tells nothing. For looking at frames, not for a battle.</summary>
        public void Show(int frame)
        {
            if (_action == null) throw new InvalidOperationException("Play an action first");
            if (frame < 1 || frame > _action.Frames) throw new ArgumentOutOfRangeException(nameof(frame), frame, $"{_action.Name} has the frames 1 to {_action.Frames}");
            Ended = false;
            _into = 0;
            Enter(frame);
            _told = _events.Length;
        }

        /// <summary>Every event can change the action, the speed or the pause, so nothing is remembered from one step to the next.</summary>
        private void Move(double left)
        {
            while (_action != null && !Paused)
            {
                if (_told < _events.Length)
                {
                    // Counted outside of the call: ?. leaves out all of it when nobody listens, and then this loop had no end.
                    var next = _events[_told++];
                    Happened?.Invoke(next);
                    continue;
                }
                var rate = Speed * _action.Fps;
                if (Ended || rate <= 0) return;
                var need = (1 - _into) / rate;
                // A millionth of a second early is on time: 1/24 + 1/24 + ... never meets a frame exactly. The debt stays in _into.
                if (left < need - 1e-6)
                {
                    _into += left * rate;
                    return;
                }
                left -= need;
                _into = Math.Min(0, left) * rate;
                left = Math.Max(0, left);
                if (Frame < _action.Frames) Enter(Frame + 1);
                else if (_action.Loop) Enter(_action.LoopFrom);
                else
                {
                    Ended = true;
                    _events = _action.End;
                    _told = 0;
                }
            }
        }

        private void Enter(int frame)
        {
            Frame = frame;
            _events = _action!.EventsOn(frame);
            _told = 0;
        }
    }
}
