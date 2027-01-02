using System;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// Who gives way to whom over the field, so that every name, word and number can be read (README.md, "Who gives way"). Made anew for each picture: first what stands still takes its place, then
    /// everything else asks in the order of its weight. Whoever finds his place taken goes to the nearest free one, and who finds none near by is not shown.
    /// </summary>
    internal sealed class Board
    {
        /// <summary>Between two things, when one of them looks for a place. Who has his place stays there with half of it.</summary>
        public const float Air = 12;

        /// <summary>A step aside is seen more than one up or down.</summary>
        private const float Aside = 1.4f;

        // More than all that can be there: buttons, ring, strip, rules, words, way, loot, chain, twenty enemies, twelve items, eight numbers.
        private const int Most = 64;

        private readonly Box[] _taken = new Box[Most], _spared = new Box[Most];
        private readonly float[] _xs = new float[(2 * Most) + 1], _ys = new float[(2 * Most) + 1];
        private Box _all;
        private int _count, _sparedCount;

        /// <param name="all">Nothing goes beyond this.</param>
        public void Clear(Box all) => (_all, _count, _sparedCount) = (all, 0, 0);

        /// <summary>Nothing goes beyond this. Whoever needs more air at the sides makes it narrower for himself, and puts it back.</summary>
        public Box All
        {
            get => _all;
            set => _all = value;
        }

        /// <summary>From now on nothing else comes here.</summary>
        public void Take(Box box)
        {
            if (_count < Most) _taken[_count++] = box;
        }

        /// <summary>Whoever looks for a new place leaves this free if he can: a face, or a number that is being read.</summary>
        public void Spare(Box box)
        {
            if (_sparedCount < Most) _spared[_sparedCount++] = box;
        }

        /// <summary>How many are spared. Setting it lower forgets the last ones.</summary>
        public int Spared
        {
            get => _sparedCount;
            set => _sparedCount = Math.Min(_sparedCount, value);
        }

        /// <summary>Also leaves so much free around all that is spared now: whoever stands there may walk. Spared says how to forget it.</summary>
        public void SpareAround(float by)
        {
            for (int i = 0, count = _sparedCount; i < count; i++) Spare(_spared[i].Grown(by));
        }

        /// <summary>It would cover a face.</summary>
        public bool IsSpared(Box box)
        {
            for (var i = 0; i < _sparedCount; i++)
                if (Meets(box, _spared[i], 0)) return true;
            return false;
        }

        /// <param name="spares">Nothing that is spared either.</param>
        public bool IsFree(Box box, float air = Air / 2, bool spares = false) => FreeOf(box, air, spares ? _sparedCount : 0);

        /// <summary>So much air is enough over and under what settles into a gap, and with so much it stays there.</summary>
        internal const float TightAir = 4, KeptAir = 1;

        /// <summary>
        /// Something hangs a little into this place from above, and under it is a gap that is hardly higher than what goes in there. Then that is its place, with less air. So far down it is, 0: it stays as it was.
        /// </summary>
        /// <param name="most">So far down it may go.</param>
        /// <param name="last">So far down it was in the picture before. It stays there as long as that is free, or it would tremble at the edge of the gap.</param>
        public float IntoGap(Box wants, float most, float last = 0)
        {
            if (last > 0 && Fits(last, KeptAir)) return last;
            if (IsFree(Inside(wants), spares: true)) return 0;
            float first = 0, end = 0;
            for (var down = 1; down <= most; down++)
            {
                if (Fits(down, TightAir)) (first, end) = (first > 0 ? first : down, down);
                else if (first > 0) break;
            }
            return (first + end) / 2; // in the middle of the gap: both of its edges move

            bool Fits(float down, float air) => IsFree(Inside(wants.Moved(0, down)), air, true);
        }

        /// <summary>The nearest free place, for whoever cannot stay where he wants to be. False: there is none.</summary>
        /// <param name="near">Its middle stays in here, or nobody knows any more whose it is.</param>
        /// <param name="mustSpare">Rather no place than one over something that is spared.</param>
        public bool Find(Box wants, Box near, out float x, out float y, bool mustSpare = false)
        {
            var at = Inside(wants);
            return Find(at, near, _sparedCount, out x, out y) || (!mustSpare && Find(at, near, 0, out x, out y));
        }

        public Box Inside(Box box) => box.Moved(Math.Max(_all.X, Math.Min(_all.Right - box.Width, box.X)) - box.X, Math.Max(_all.Y, Math.Min(_all.Bottom - box.Height, box.Y)) - box.Y);

        /// <summary>Whatever is moved as little as can be ends beside something: so only the edges of the others are looked at.</summary>
        private bool Find(Box wants, Box near, int spares, out float x, out float y)
        {
            int xs = 0, ys = 0;
            Add(_xs, ref xs, wants.X, wants.Width, near.X, near.Right, _all.X, _all.Right);
            Add(_ys, ref ys, wants.Y, wants.Height, near.Y, near.Bottom, _all.Y, _all.Bottom);
            var around = near.Grown(Math.Max(wants.Width, wants.Height));
            for (var i = 0; i < _count + spares; i++)
            {
                var other = i < _count ? _taken[i] : _spared[i - _count];
                if (other.Right < around.X || other.X > around.Right || other.Bottom < around.Y || other.Y > around.Bottom) continue;
                if (xs + 2 > _xs.Length || ys + 2 > _ys.Length) break;
                Add(_xs, ref xs, other.X - Air - wants.Width, wants.Width, near.X, near.Right, _all.X, _all.Right);
                Add(_xs, ref xs, other.Right + Air, wants.Width, near.X, near.Right, _all.X, _all.Right);
                Add(_ys, ref ys, other.Y - Air - wants.Height, wants.Height, near.Y, near.Bottom, _all.Y, _all.Bottom);
                Add(_ys, ref ys, other.Bottom + Air, wants.Height, near.Y, near.Bottom, _all.Y, _all.Bottom);
            }
            var best = float.PositiveInfinity;
            (x, y) = (wants.X, wants.Y);
            for (var i = 0; i < xs; i++)
            {
                var aside = Math.Abs(_xs[i] - wants.X) * Aside;
                if (aside >= best) continue;
                for (var k = 0; k < ys; k++)
                {
                    var far = aside + Math.Abs(_ys[k] - wants.Y);
                    if (far >= best || !FreeOf(new Box(_xs[i], _ys[k], wants.Width, wants.Height), Air - .01f, spares)) continue;
                    (best, x, y) = (far, _xs[i], _ys[k]);
                }
            }
            return best < float.PositiveInfinity;
        }

        private static void Add(float[] to, ref int count, float at, float size, float from, float until, float first, float last)
        {
            if (at + (size / 2) >= from && at + (size / 2) <= until && at >= first && at + size <= last) to[count++] = at;
        }

        private bool FreeOf(Box box, float air, int spares)
        {
            for (var i = 0; i < _count; i++)
                if (Meets(box, _taken[i], air)) return false;
            for (var i = 0; i < spares; i++)
                if (Meets(box, _spared[i], air)) return false;
            return true;
        }

        private static bool Meets(Box one, Box other, float air) => one.X < other.Right + air && one.Right > other.X - air && one.Y < other.Bottom + air && one.Bottom > other.Y - air;
    }

    /// <summary>Where one of them stands beside the place that it wants, from picture to picture: what stands stays, and does not jump to and fro.</summary>
    internal sealed class Berth
    {
        /// <summary>So long its own place has to be free before it goes back there.</summary>
        private const double WaitsTicks = 10;

        /// <summary>So far up is still close to whom it belongs.</summary>
        private const float CloseUp = 85;

        private readonly float _aside, _up, _down;
        private readonly bool _goesBack, _leavesFaces;
        private float _x, _y, _nearer;
        private double _freeSince;

        /// <param name="aside">So far it may be from where it wants to be, or nobody knows any more whose it is.</param>
        /// <param name="goesBack">It belongs to its own place, as a name over a head. A number stays where it is read.</param>
        /// <param name="leavesFaces">It also goes when a face comes under it: the name of an enemy is there as long as the fight, and whoever strikes him stands under it. What is soon gone stays.</param>
        public Berth(float aside, float up, float down, bool goesBack, bool leavesFaces = false) => (_aside, _up, _down, _goesBack, _leavesFaces) = (aside, up, down, goesBack, leavesFaces);

        public bool IsPlaced { get; private set; }

        public void Leave() => (_x, _y, _nearer, IsPlaced) = (0, 0, 0, false);

        /// <summary>It has a place, and nobody took it.</summary>
        public bool Stands(Board board, Box wants) => IsPlaced && board.IsFree(board.Inside(wants.Moved(_x, _y)));

        /// <summary>It is where it wants to be, or keeps its distance from there, or finds another place. Null: there is none, and it gives way.</summary>
        /// <param name="longer">So much further aside it may be, because he to whom it belongs is longer than usual.</param>
        /// <param name="lower">So much further down it may go to leave a face.</param>
        /// <param name="gap">So far down its own place may move into a gap (Board.IntoGap). Only its own place: who stands aside keeps his distance from where he wanted to be, whatever opens or closes there.</param>
        public Box? Put(Board board, Box wants, double now, float longer = 0, float lower = 0, float gap = 0)
        {
            var isAway = _x != 0 || _y != 0;
            // Into the gap as he comes, not later: a name that is being read makes no step.
            _nearer = gap > 0 && (!IsPlaced || isAway || _nearer > 0) ? board.IntoGap(wants, gap, isAway ? 0 : _nearer) : 0;
            var air = _nearer > 0 ? Board.KeptAir : Board.Air / 2;
            var own = board.Inside(wants.Moved(0, _nearer));
            if (!isAway && (IsPlaced || _goesBack) && board.IsFree(own, air, _goesBack || _leavesFaces)) return Take(board, own);
            if (isAway && _goesBack)
            {
                if (!board.IsFree(own, _nearer > 0 ? Board.TightAir : Board.Air, true)) _freeSince = now;
                else if (now - _freeSince > WaitsTicks)
                {
                    (_x, _y) = (0, 0);
                    return Take(board, own);
                }
            }
            var from = board.Inside(wants);
            var near = new Box(from.MiddleX - _aside - longer, from.MiddleY - _up, 2 * (_aside + longer), _up + _down);
            var at = board.Inside(wants.Moved(_x, _y));
            // A name stays close to him, and rather goes beside him or under his feet than far over his head: there it lay at the edge of the glass, and nobody knew whose it was.
            // A sum (T-275) leaves faces too, and has the whole sky: it belongs to no place.
            var up = _leavesFaces && _goesBack ? Math.Min(_up, CloseUp) : _up;
            var close = new Box(near.X, near.Y + _up - up, near.Width, near.Height - _up + up);
            if (IsPlaced && new Box(close.X, close.Y, close.Width, close.Height + lower).Holds(at.MiddleX, at.MiddleY) && board.IsFree(at, spares: _leavesFaces)) return Take(board, at);
            float x, y;
            if (_leavesFaces)
            {
                // Beside the face, else under his feet, else where it stands: it is never away because of a face.
                var low = new Box(close.X, close.Y, close.Width, close.Height + lower);
                if (!board.Find(at, close, out x, out y, true) && !board.Find(at, low, out x, out y, true) && !board.Find(at, near, out x, out y, true) && !board.Find(at, near, out x, out y)) return null;
            }
            else if (!board.Find(at, near, out x, out y)) return null;
            (_x, _y, _freeSince) = (x - wants.X, y - wants.Y, now);
            return Take(board, new Box(x, y, wants.Width, wants.Height));
        }

        private Box Take(Board board, Box box)
        {
            IsPlaced = true;
            board.Take(box);
            return box;
        }
    }
}
