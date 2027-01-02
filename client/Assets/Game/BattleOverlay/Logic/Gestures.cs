using System;
using Game.UiKit;

namespace Game.BattleOverlay
{
    public enum PlaceKind
    {
        None,
        Card,
        Item,
        Button,
    }

    /// <summary>What lies under a finger. Column: the card, or the card above an item. Row: of the item, from 0. For a button Row is which one.</summary>
    public readonly struct TouchPlace : IEquatable<TouchPlace>
    {
        public TouchPlace(PlaceKind kind, int column, int row = 0)
        {
            Kind = kind;
            Column = column;
            Row = row;
        }

        public PlaceKind Kind { get; }
        public int Column { get; }
        public int Row { get; }

        public bool Equals(TouchPlace other) => Kind == other.Kind && Column == other.Column && Row == other.Row;
        public override bool Equals(object? obj) => obj is TouchPlace other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, Column, Row);
        public override string ToString() => $"{Kind} {Column}.{Row}";
    }

    /// <summary>What the fingers meant. Whoever hears it decides what comes of it.</summary>
    public interface ITouched
    {
        void Pressed(TouchPlace place, float x, float y);
        void Tapped(TouchPlace place);

        /// <summary>The card was pulled up far enough. In that very moment, not when the finger lifts: whoever swipes waits for an answer (T-258).</summary>
        void Flicked(int column);

        /// <summary>A finger rests on it. The text stays until the finger goes.</summary>
        void Reads(TouchPlace place);
        void ReadIt();
        void DragBegan(TouchPlace item);

        /// <summary>column: over which one the finger let go, or -1.</summary>
        void DragEnded(TouchPlace item, int column);
        void DragLost();
    }

    /// <summary>
    /// Turns fingers into taps, flicks up, drags and holds. Up to four fingers, each on its own: two thumbs play at once. All places in
    /// units of the canvas, y grows downwards; all times on a real clock, because nobody taps slower while the fight is at 2x.
    /// </summary>
    public sealed class Gestures
    {
        /// <summary>A finger that moves less is still tapping.</summary>
        public const float Slip = 20;

        /// <summary>So far up a card has to be pulled, and it counts. Let go before, and nothing happens. A quick flick of a thumb is 150 and more.</summary>
        public const float FlickFrom = 64;

        /// <summary>A finger on a card that went so far to the side without going up means something else. Before that a thumb may begin aslant.</summary>
        public const float Aside = 110;

        /// <summary>It goes up when it goes at least this part as far up as to the side: up to 59 degrees from straight up.</summary>
        private const float Steep = .6f;

        /// <summary>So long a finger rests before the text opens.</summary>
        public const float HoldSeconds = 0.4f;

        public const int Fingers = 4;

        private readonly Finger[] _fingers = new Finger[Fingers];
        private readonly Func<float, float, TouchPlace> _under;
        private readonly Func<float, float, int> _columnAt;
        private readonly ITouched _touched;

        /// <param name="under">What can be pressed at this place.</param>
        /// <param name="columnAt">The column (card and items) at this place, or -1.</param>
        public Gestures(Func<float, float, TouchPlace> under, Func<float, float, int> columnAt, ITouched touched)
        {
            _under = under;
            _columnAt = columnAt;
            _touched = touched;
        }

        /// <summary>
        /// Asked when a finger comes down: it only repeats the tap that let the card before the fight go (SecondTap). Then its tap does nothing, wherever it lifts: no skill, no item, no button (T-270).
        /// A swipe or a drag of the same finger counts.
        /// </summary>
        public Func<bool>? IsSecondTap { get; set; }

        private enum Way
        {
            Free,
            Down,
            /// <summary>Over a card, and it cannot be told yet where to: no tap any more, and no flick yet.</summary>
            Wanders,
            Pull,
            /// <summary>Its flick has counted. One finger is one flick, however far it goes on.</summary>
            Done,
            Drag,
            Reading,
            /// <summary>It moved where it means nothing. It has to go and come again.</summary>
            Lost,
        }

        public void Down(int finger, float x, float y)
        {
            Cancel(finger); // a phone that lost the end of the last one
            var place = _under(x, y);
            if (place.Kind == PlaceKind.None) return;
            for (var i = 0; i < Fingers; i++)
            {
                if (_fingers[i].Way != Way.Free) continue;
                _fingers[i] = new Finger { Way = Way.Down, Id = finger, Place = place, FromX = x, FromY = y, LowX = x, LowY = y, X = x, Y = y, IsSecondTap = IsSecondTap?.Invoke() == true };
                _touched.Pressed(place, x, y);
                return;
            }
        }

        public void Move(int finger, float x, float y)
        {
            var i = Find(finger);
            if (i < 0) return;
            ref var f = ref _fingers[i];
            f.X = x;
            f.Y = y;
            if (f.Place.Kind == PlaceKind.Card)
            {
                Swipe(ref f);
                return;
            }
            float side = x - f.FromX, up = f.FromY - y;
            if (f.Way != Way.Down || side * side + up * up < Slip * Slip) return;
            if (f.Place.Kind == PlaceKind.Item && Has(Way.Drag)) f.Way = Way.Lost; // one item at a time, or nobody knows which columns light up
            else if (f.Place.Kind == PlaceKind.Item)
            {
                f.Way = Way.Drag;
                _touched.DragBegan(f.Place);
            }
            else if (!_under(x, y).Equals(f.Place)) f.Way = Way.Lost;
        }

        /// <summary>
        /// Up from a card. A thumb begins aslant, or sinks a little before it goes up: all of that is still a swipe, and none may be lost (T-258).
        /// A hand with a mouse presses, rests and only then pulls: the text has opened by then, and it is a swipe all the same. It closes, and the Arts comes (played in the real app on 1 January 2027).
        /// </summary>
        private void Swipe(ref Finger f)
        {
            if (f.Way is not (Way.Down or Way.Wanders or Way.Pull or Way.Reading)) return;
            if (f.Y >= f.LowY) (f.LowX, f.LowY) = (f.X, f.Y); // the way up counts from the lowest place
            float aside = f.X - f.FromX, down = f.LowY - f.FromY, up = f.Pull;
            if (f.Way == Way.Down && aside * aside + (f.Y - f.FromY) * (f.Y - f.FromY) >= Slip * Slip) f.Way = Way.Wanders;
            if (f.Way == Way.Wanders && (Math.Abs(aside) > Aside || down > Aside) && up < Slip) f.Way = Way.Lost;
            if (f.Way == Way.Wanders && up >= Slip && up > Math.Abs(f.X - f.LowX) * Steep) f.Way = Way.Pull;
            f.Strays |= f.Way == Way.Reading && Math.Abs(aside) > Aside && up < Slip; // he reads and moves as he likes: that calls nothing any more
            var reads = f.Way == Way.Reading && !f.Strays && up > Math.Abs(f.X - f.LowX) * Steep;
            if ((f.Way != Way.Pull && !reads) || up < FlickFrom) return;
            f.Way = Way.Done;
            if (reads) _touched.ReadIt();
            _touched.Flicked(f.Place.Column);
        }

        public void Up(int finger, float x, float y)
        {
            Move(finger, x, y);
            var i = Find(finger);
            if (i < 0) return;
            var f = _fingers[i];
            _fingers[i] = default;
            switch (f.Way)
            {
                case Way.Down when !f.IsSecondTap:
                    _touched.Tapped(f.Place);
                    break;
                case Way.Drag:
                    _touched.DragEnded(f.Place, _columnAt(x, y));
                    break;
                case Way.Reading:
                    _touched.ReadIt();
                    break;
            }
        }

        /// <summary>A call, the home button: whatever began does nothing.</summary>
        public void CancelAll()
        {
            for (var i = 0; i < Fingers; i++)
                if (_fingers[i].Way != Way.Free) Cancel(_fingers[i].Id);
        }

        public void Cancel(int finger)
        {
            var i = Find(finger);
            if (i < 0) return;
            var way = _fingers[i].Way;
            _fingers[i] = default;
            if (way == Way.Drag) _touched.DragLost();
            if (way == Way.Reading) _touched.ReadIt();
        }

        /// <summary>Once for each picture.</summary>
        public void Pass(float seconds)
        {
            for (var i = 0; i < Fingers; i++)
            {
                if (_fingers[i].Way != Way.Down || _fingers[i].Place.Kind == PlaceKind.Button) continue;
                _fingers[i].Rests += seconds;
                // One text at a time: a second finger that rests does not open another one.
                if (_fingers[i].Rests < HoldSeconds || Has(Way.Reading)) continue;
                (_fingers[i].Way, _fingers[i].LowX, _fingers[i].LowY) = (Way.Reading, _fingers[i].X, _fingers[i].Y);
                _touched.Reads(_fingers[i].Place);
            }
        }

        public bool IsDown(TouchPlace place)
        {
            for (var i = 0; i < Fingers; i++)
                if (_fingers[i].Way != Way.Free && _fingers[i].Way != Way.Lost && _fingers[i].Way != Way.Done && _fingers[i].Place.Equals(place)) return true;
            return false;
        }

        /// <summary>How far a finger pulls this card up now, 0 when none does.</summary>
        public float PullOf(int column)
        {
            for (var i = 0; i < Fingers; i++)
                if (_fingers[i].Way == Way.Pull && _fingers[i].Place.Column == column) return Math.Max(0, _fingers[i].Pull);
            return 0;
        }

        /// <summary>The item that is dragged, and where the finger is.</summary>
        public bool TryDrag(out TouchPlace item, out float x, out float y, out int column)
        {
            for (var i = 0; i < Fingers; i++)
            {
                if (_fingers[i].Way != Way.Drag) continue;
                (item, x, y) = (_fingers[i].Place, _fingers[i].X, _fingers[i].Y);
                column = _columnAt(x, y);
                return true;
            }
            (item, x, y, column) = (default, 0, 0, -1);
            return false;
        }

        private bool Has(Way way)
        {
            for (var i = 0; i < Fingers; i++)
                if (_fingers[i].Way == way) return true;
            return false;
        }

        private int Find(int finger)
        {
            for (var i = 0; i < Fingers; i++)
                if (_fingers[i].Way != Way.Free && _fingers[i].Id == finger) return i;
            return -1;
        }

        private struct Finger
        {
            public Way Way;
            public int Id;
            public TouchPlace Place;
            public bool IsSecondTap;
            public float FromX, FromY, LowX, LowY, X, Y, Rests;
            public bool Strays;

            public readonly float Pull => LowY - Y;
        }
    }
}
