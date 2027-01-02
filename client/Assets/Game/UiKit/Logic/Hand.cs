using System;

namespace Game.UiKit
{
    /// <summary>What a finger does on a button. None: nobody is there, and somebody only asks.</summary>
    public enum Touching
    {
        None,
        Down,
        Up,
    }

    /// <summary>
    /// One finger on one part: a tap, a slide, a swipe to the side, or the list under it that wants to move. x and y are on the canvas,
    /// from the top left, inside a list on all of the list.
    /// </summary>
    public sealed class Hand
    {
        /// <summary>So far a finger slips when it only wants to tap, and so far it goes for a swipe.</summary>
        public const float Slip = 20, Swipe = 80;

        private readonly bool _inList;
        private readonly Action<float, float> _press;
        private readonly Action<bool> _letGo;
        private readonly Action<float>? _slide;
        private readonly Action<int>? _swipe;
        private readonly Action<float>? _pull;
        private float _startX, _startY, _x;
        private bool _down, _sideways, _slipped, _isTaken;

        /// <summary>letGo: true for a tap. swipe: 1 to the next one, the finger went to the left, -1 to the one before. pull: how far down it is, 0 at the end.</summary>
        public Hand(bool inList, Action<float, float> press, Action<bool> letGo, Action<float>? slide, Action<int>? swipe, Action<float>? pull = null)
        {
            _inList = inList;
            _press = press;
            _letGo = letGo;
            _slide = slide;
            _swipe = swipe;
            _pull = pull;
        }

        /// <summary>It is on the glass, and ours.</summary>
        public bool IsDown => _down;

        /// <summary>
        /// The finger that is down on the same part of a screen that goes: it is down here now, as if it had come here, and nobody hears of it (T-278).
        /// </summary>
        public void Take(Hand from)
        {
            (_startX, _startY, _x, _down, _sideways, _slipped, _isTaken) = (from._startX, from._startY, from._x, from._down, from._sideways, from._slipped, true);
            from._down = false;
        }

        /// <summary>The part goes away under the finger, which did nothing. It was meant all the same, as long as the finger stands still.</summary>
        public void Moved() => _isTaken |= _down;

        /// <summary>This finger slides or swipes, and does not tap any more.</summary>
        public bool Sideways => _down && _sideways;

        public void Down(float x, float y)
        {
            _startX = _x = x;
            _startY = y;
            _down = true;
            _sideways = _slipped = _isTaken = false;
            _press(x, y);
            // In a list it may be the list that shall move: a slider there waits until it is clear.
            if (!_inList) _slide?.Invoke(x);
        }

        /// <summary>False: this finger is not ours, or no more. In a list it moves the list from now on.</summary>
        public bool Move(float x, float y)
        {
            if (!_down) return false;
            _x = x;
            _pull?.Invoke(Math.Max(0, y - _startY));
            float side = Math.Abs(x - _startX), along = Math.Abs(y - _startY);
            _slipped |= Math.Max(side, along) > Slip;
            if (!_sideways && Math.Max(side, along) > Slip)
            {
                if (side > along && (_slide != null || _swipe != null))
                {
                    _sideways = true;
                    if (_slide == null) _letGo(false);
                }
                else if (_inList)
                {
                    _down = false;
                    _letGo(false);
                    return false;
                }
            }
            if (_sideways || !_inList) _slide?.Invoke(x);
            return true;
        }

        /// <summary>inside: the finger is still on the part.</summary>
        public void Up(bool inside)
        {
            if (!_down) return;
            _down = false;
            inside |= _isTaken && !_slipped;
            _pull?.Invoke(0);
            if (_sideways && _slide == null)
            {
                if (Math.Abs(_x - _startX) >= Swipe) _swipe!(_x < _startX ? 1 : -1);
                return;
            }
            if (_inList && inside && !_sideways) _slide?.Invoke(_x);
            _letGo(inside);
        }

        /// <summary>The phone took the finger away, for a call or a gesture of its own: that is neither a tap nor a swipe.</summary>
        public void Cancel()
        {
            if (!_down) return;
            _down = false;
            _pull?.Invoke(0);
            if (!_sideways || _slide != null) _letGo(false);
        }
    }
}
