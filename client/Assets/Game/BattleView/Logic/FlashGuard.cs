using System;

namespace Game.BattleView
{
    /// <summary>
    /// The one guard for all light of the battle screen: hits, effects, cut-ins, the dark behind an Arts and the big words ask it, each before it
    /// is drawn, and come smaller, without light or later if it says no. Never more than three flashes in any one second (spec 15.5; WCAG 2.3.1),
    /// and of those that fill a large part of the glass never more than two. On a real clock: eyes do not care whether the fight runs at 2x or
    /// stands still.
    /// <para>
    /// Many that are each allowed can still be too much in one place. So it knows of every large change of brightness when and where it is, and
    /// counts for each place of the glass how many there are within a second: getting brighter is one, getting darker again is another. Three
    /// flashes are six of them. Places that have so many may never be more than <see cref="Area"/> together, whoever asks.
    /// </para>
    /// </summary>
    public sealed class FlashGuard
    {
        /// <summary>The limit of the spec. The config may only ask for less.</summary>
        public const int Limit = 3, WholeLimit = 2;

        /// <summary>
        /// In square units of the canvas. WCAG's own share of what the eye sees sharply is 130,000 (WholeScreen.LargeArea in the tests). This is
        /// three quarters of it, for shapes are no boxes.
        /// </summary>
        public const float Area = 97_000;

        // A little more than a second, so that no rounding of picture times makes one more.
        private const double Second = 1.02;

        // Two pictures. What changes within them is one change.
        private const double Together = .035;

        // The glass in squares. More than any phone has: outside of it nothing is ever counted.
        private const int Cell = 60, Columns = 48, Rows = 44;

        private readonly double[] _flashes = new double[Limit];
        private readonly Changed[] _changes = new Changed[96];
        private readonly byte[] _count = new byte[Columns * Rows];
        private int _nextFlash, _nextChange, _open;

        public FlashGuard()
        {
            for (var i = 0; i < _flashes.Length; i++) _flashes[i] = double.NegativeInfinity;
            for (var i = 0; i < _changes.Length; i++) _changes[i].At = double.NegativeInfinity;
        }

        /// <summary>In seconds.</summary>
        public double Now { get; private set; }

        public int PerSecond { get; private set; } = Limit;
        public int WholePerSecond { get; private set; } = WholeLimit;

        /// <summary>What impact.json asks for.</summary>
        public void Allow(int perSecond, int wholePerSecond) => (PerSecond, WholePerSecond) = (Math.Min(perSecond, Limit), Math.Min(wholePerSecond, WholeLimit));

        /// <summary>A small light, on one figure.</summary>
        /// <param name="most">Only if there were fewer than so many: what counts less leaves room for what counts more.</param>
        public bool Ask(int most = Limit)
        {
            var count = 0;
            foreach (var time in _flashes)
                if (Now - time < Second) count++;
            if (count >= Math.Min(most, PerSecond)) return false;
            _flashes[_nextFlash] = Now; // the oldest one, for they come in order
            _nextFlash = (_nextFlash + 1) % _flashes.Length;
            return true;
        }

        /// <summary>A light over a large part of the glass, that is gone after so many seconds.</summary>
        /// <param name="keeps">So many changes must still be free afterwards, for what cannot be refused: a cut-in comes and goes.</param>
        public bool AskWhole(float seconds, int keeps)
        {
            if (!HasRoom(2 + keeps) || !Ask()) return false;
            Change();
            Change(seconds);
            return true;
        }

        /// <summary>Something that comes in one place and is gone after so many seconds, light or dark.</summary>
        /// <param name="keeps">So many changes of the whole glass must still be free afterwards, for something greater that comes within a second.</param>
        /// <returns>False: too much changes there already, so nothing is counted, and it must not come like that.</returns>
        public bool AskHere(in LightBox place, float seconds, int keeps = 0)
        {
            bool comes = !IsKnown(place, Now), goes = !IsKnown(place, Now + seconds);
            if (!HasRoom(place, (comes ? 1 : 0) + (goes ? 1 : 0), keeps)) return false;
            if (comes) Change(place);
            if (goes) Change(place, seconds);
            return true;
        }

        /// <summary>
        /// A large part of the glass gets brighter or darker, whatever the reason. Two of them are one flash, and a cut-in or a dark field that
        /// comes and goes is one as well. It is not asked, only counted, so that light gives way to it.
        /// </summary>
        public void Change(float inSeconds = 0) => Add(new Changed { At = Now + inSeconds, IsWhole = true });

        /// <summary>The same in one place alone.</summary>
        public void Change(in LightBox place, float inSeconds = 0) => Add(new Changed { At = Now + inSeconds, Place = place });

        /// <summary>Something over a large part of the glass comes, and nobody knows yet when it goes. From now on its going has its place.</summary>
        public void Open()
        {
            Change();
            _open++;
        }

        /// <summary>What was opened goes now.</summary>
        public void Close()
        {
            if (_open == 0) return;
            _open--;
            Change();
        }

        /// <summary>Whether so many more changes of the whole glass fit into this second.</summary>
        public bool HasRoom(int changes) => Whole() + changes <= 2 * WholePerSecond && Fits(default, changes, 0);

        /// <summary>The same for one place, and for the whole glass together with it.</summary>
        public bool HasRoom(in LightBox place, int changes, int whole = 0) => Whole() + whole <= 2 * WholePerSecond && Fits(place, whole, changes);

        internal void Pass(float seconds)
        {
            if (seconds > 0) Now += seconds; // also for a time that is no number
        }

        /// <summary>The eye sees both as one: something at least as large changes there in the same moment. So many hits in one tick are one.</summary>
        private bool IsKnown(in LightBox place, double at)
        {
            foreach (var other in _changes)
                if (Math.Abs(other.At - at) < Together && (other.IsWhole || (other.Place.Left <= place.Left && other.Place.Top <= place.Top && other.Place.Right >= place.Right && other.Place.Bottom >= place.Bottom))) return true;
            return false;
        }

        private int Whole()
        {
            var whole = _open;
            foreach (var change in _changes)
                if (change.IsWhole && Now - change.At < Second) whole++;
            return whole;
        }

        /// <summary>Whether all places with three flashes together stay small with so many changes more, everywhere and in this place.</summary>
        private bool Fits(in LightBox place, int everywhere, int here)
        {
            const int three = 2 * Limit;
            everywhere += Whole();
            Array.Clear(_count, 0, _count.Length);
            foreach (var change in _changes)
                if (!change.IsWhole && Now - change.At < Second) Count(change.Place, 1);
            Count(place, here);
            var most = (int)(Area / (Cell * Cell));
            foreach (var count in _count)
                if (count > 0 && count + everywhere >= three && --most < 0) return false;
            return everywhere < three;
        }

        private void Count(in LightBox place, int changes)
        {
            // Those whose middle it covers.
            int left = Math.Max(0, (int)Math.Ceiling((place.Left / Cell) - .5f)), right = Math.Min(Columns - 1, (int)Math.Ceiling((place.Right / Cell) - .5f) - 1);
            int top = Math.Max(0, (int)Math.Ceiling((place.Top / Cell) - .5f)), bottom = Math.Min(Rows - 1, (int)Math.Ceiling((place.Bottom / Cell) - .5f) - 1);
            for (var row = top; row <= bottom; row++)
                for (var column = left; column <= right; column++) _count[(row * Columns) + column] += (byte)changes;
        }

        private void Add(in Changed change)
        {
            _changes[_nextChange] = change; // the oldest one gives way, and with so many nobody has been allowed anything for long
            _nextChange = (_nextChange + 1) % _changes.Length;
        }

        private struct Changed
        {
            public double At;
            public bool IsWhole;
            public LightBox Place;
        }
    }

    /// <summary>Where something changes, in units of the canvas, y downward.</summary>
    public readonly struct LightBox
    {
        public LightBox(float left, float top, float right, float bottom) => (Left, Top, Right, Bottom) = (left, top, right, bottom);

        public float Left { get; }
        public float Top { get; }
        public float Right { get; }
        public float Bottom { get; }

        public static LightBox Everywhere => new LightBox(-1e6f, -1e6f, 1e6f, 1e6f);

        public static LightBox Around(float x, float y, float width, float height) => new LightBox(x - (width / 2), y - (height / 2), x + (width / 2), y + (height / 2));
    }
}
