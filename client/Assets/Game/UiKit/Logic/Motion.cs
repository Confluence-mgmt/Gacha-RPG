using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>How a part stands at one moment. Side and Move are in units, to the right and downwards. Ring: how far the light of a tap is, and how much still shows.</summary>
    public readonly struct Pose
    {
        public Pose(float scale, float side, float move, float alpha, float dark, float ringWay, float ringAlpha)
        {
            Scale = scale;
            Side = side;
            Move = move;
            Alpha = alpha;
            Dark = dark;
            RingWay = ringWay;
            RingAlpha = ringAlpha;
        }

        public float Scale { get; }
        public float Side { get; }
        public float Move { get; }
        public float Alpha { get; }
        public float Dark { get; }
        public float RingWay { get; }
        public float RingAlpha { get; }
        public static Pose Still => new Pose(1, 0, 0, 1, 0, 0, 0);
    }

    /// <summary>The times and curves of the menus (docs/REFERENCE_TOUR.md, where it is silent design add-on 7.1), as numbers over time in milliseconds. The values are tokens.</summary>
    public sealed class Motion
    {
        private readonly float _press, _release, _ring, _close, _popUp, _row, _rowStep, _rows, _fadeOut, _fadeIn, _rollLeast, _rollMost, _lost;
        private readonly Curve _soft, _fast;

        public Motion(Look look)
        {
            _press = look.Time("press");
            _release = look.Time("release");
            _ring = look.Time("ring");
            _close = look.Time("close");
            _row = look.Time("row");
            _rowStep = look.Time("rowStep");
            _rows = look.Time("rows");
            _fadeOut = look.Time("fadeOut");
            _fadeIn = look.Time("fadeIn");
            _popUp = look.Time("popup");
            _rollLeast = look.Time("rollLeast");
            _rollMost = look.Time("rollMost");
            _lost = look.Time("lost");
            _soft = look.Ease("arrive");
            _fast = look.Ease("leave");
        }

        public float CloseTime => _close;

        /// <summary>To 96%, within the time of a press.</summary>
        public float Pressed(float since) => 1 - .04f * _soft.At(since / _press);

        /// <summary>Darker by 38% in the first picture under the finger, and bright again .1 s after it has left (the film of the reference, 326.7 s).</summary>
        public float Darkness(float since) => since < 0 ? 0 : Dark;
        public float Brightens(float since) => Dark * (1 - Math.Min(1, Math.Max(0, since / BrightMs)));

        private const float Dark = .38f, BrightMs = 100;

        /// <summary>Back with a little too much, then exact. from: the size at the moment of the release.</summary>
        public float Released(float since, float from)
        {
            var p = Math.Min(1f, Math.Max(0f, since / _release));
            return from + (1 - from) * p + .035f * (float)Math.Sin(p * Math.PI);
        }

        /// <summary>One ring of light, out and gone.</summary>
        public (float Way, float Alpha) Ring(float since)
        {
            var p = since / _ring;
            return p < 0 || p >= 1 ? (0, 0) : (_soft.At(p), 1 - p);
        }

        /// <summary>What is on a new page and in no list comes in from the right, all of it together (the film of the reference, 326.8 s).</summary>
        public float PageArrived(float since) => _soft.At(since / PageMs);

        private const float PageMs = 170;

        /// <summary>What a tab takes away is out to the right within this time, and then the new comes (27.3 and 28.9 s). What a finger swipes goes together with the new one, in the time of a page.</summary>
        public const float TabMs = 150;
        public const float SwipeMs = PageMs;

        /// <summary>0 while it is all there, 1 when it is out of sight. along: with the one that comes, edge to edge.</summary>
        public float WentAside(float since, bool along) => along ? PageArrived(since) : _fast.At(since / TabMs);

        /// <summary>A grey row shows that something is still on its way, and only when that takes long. Most answers are quicker, and then nobody ever sees one.</summary>
        public static float Waiting(float since) => Math.Min(1, Math.Max(0, (since - GreyAfter) / GreyMs));

        public const float GreyAfter = 300;
        private const float GreyMs = 100;

        /// <summary>After this every way of coming is over.</summary>
        public const float AllCame = 600;

        /// <summary>A row of a list comes in from the right, a step after the one above it. The rows far down come with the last step: a long list does not take longer.</summary>
        public float RowArrived(float since, int index) => _soft.At((since - Math.Min(index * _rowStep, _rows - _row)) / _row);

        public float FadedIn(float since) => Math.Min(1, Math.Max(0, since / _fadeIn));
        public float FadedOut(float since) => Math.Min(1, Math.Max(0, since / _fadeOut));
        public float FadeOutTime => _fadeOut;

        /// <summary>0 while it is all there, 1 when it is gone.</summary>
        public float Left(float since) => _fast.At(since / _close);

        /// <summary>The size of a pop-up: it drops in from 96%.</summary>
        public float PopUp(float since) => .96f + .04f * _soft.At(since / _popUp);

        /// <summary>A number on its way from one value to another. Far ways take longer, never more than the longest time.</summary>
        public long Rolled(long from, long to, float since) => since >= RollTime(from, to) ? to : from + (long)Math.Round((to - from) * (double)_soft.At(since / RollTime(from, to)));

        public float RollTime(long from, long to) => Math.Min(_rollMost, _rollLeast + 100 * (float)Math.Log10(1 + Math.Abs((double)to - from)));

        /// <summary>The same for a bar, from 0 to 1: where it is, and whether it has arrived.</summary>
        public (float Share, bool Over) Ran(float from, float to, float since)
        {
            var p = since / RollTime(0, (long)(100 * Math.Abs(to - from)));
            return (from + (to - from) * _soft.At(p), p >= 1);
        }

        /// <summary>How much of what was just taken away still shows: all of it for half the time, then it shrinks.</summary>
        public float Lost(float since) => 1 - _soft.At((since - _lost / 2) / (_lost / 2));
    }

    /// <summary>
    /// How one part comes or goes when it does not do as its screen does: a page that shows other parts is a new screen in the place of the old one, and nobody may
    /// see that. It never changes: a part gets another one.
    /// </summary>
    public sealed class Entry
    {
        /// <summary>It began so long ago, on the screen before this one, and goes on. In milliseconds.</summary>
        public float Age { get; private set; }

        /// <summary>It begins so much later.</summary>
        public float Wait { get; private set; }

        /// <summary>It slides in also where the page fades. To: as one block, from the right (1) or from the left (-1). 0: from the right as on a new page, rows one after another.</summary>
        public bool Slides { get; private set; }
        public int From { get; private set; }

        /// <summary>A grey row: Motion.Waiting.</summary>
        public bool Waits { get; private set; }

        /// <summary>The screen before this one still shows it.</summary>
        public bool Hidden { get; private set; }

        /// <summary>It leaves, to the right (1) or to the left (-1), and its screen stays. Along: Motion.WentAside.</summary>
        public int Goes { get; private set; }
        public bool Along { get; private set; }

        public static Entry Grey { get; } = new Entry { Waits = true };
        public static Entry Slide(int from, float wait = 0) => new Entry { Slides = true, From = from, Wait = wait };

        public static Entry Older(Entry? it, float age) => With(it, e => e.Age += age);
        public static Entry Hide(Entry? it, bool hidden) => With(it, e => e.Hidden = hidden);
        public static Entry Leave(Entry? it, int to, bool along) => With(it, e => (e.Goes, e.Along) = (to, along));

        private static Entry With(Entry? it, Action<Entry> change)
        {
            var e = it == null ? new Entry() : (Entry)it.MemberwiseClone();
            change(e);
            return e;
        }
    }

    /// <summary>How a screen comes and goes.</summary>
    public enum Way
    {
        /// <summary>To another page of the menus: the old one slides out to the right, then the new one comes in from there as one block, and the rows of its list one after another.</summary>
        Page,

        /// <summary>Through black, between the menus and the quest places.</summary>
        Fade,

        /// <summary>Over the screen that stays behind it.</summary>
        PopUp,
    }

    /// <summary>
    /// Fingers and time on one screen, without anything to draw. Every part can be pressed from the first moment, also while the
    /// screen is still opening: nothing here waits for a movement to end.
    /// </summary>
    public sealed class Stage
    {
        private readonly Motion _motion;
        private readonly Dictionary<string, Actor> _actors = new Dictionary<string, Actor>(StringComparer.Ordinal);
        private readonly Way _way;
        private readonly float _wide;
        private float _opened, _now, _closed = float.PositiveInfinity;

        /// <summary>parts: in the order in which one reads them. wide: the glass, which is how far a page slides.</summary>
        public Stage(Motion motion, IReadOnlyList<Element> parts, float now, Way way = Way.Page, float wide = 1080)
        {
            _motion = motion;
            _way = way;
            _wide = wide;
            _opened = _now = now;
            foreach (var e in parts) _actors.Add(e.Id, new Actor(e));
            // What stands beside each other in a list is one row: a stage and its magnifier. Rows of a grid, as five units, come as one block.
            var rows = new List<List<Element>>();
            var end = float.NegativeInfinity;
            foreach (var e in parts.Where(e => e.At == Placing.List).OrderBy(e => e.Rect.Y))
            {
                if (e.Rect.Y >= end)
                {
                    rows.Add(new List<Element>());
                    end = e.Rect.Bottom;
                }
                rows[rows.Count - 1].Add(e);
            }
            var index = -1;
            var block = false;
            foreach (var row in rows)
            {
                var grid = IsGrid(row);
                if (!(grid && block)) index++;
                block = grid;
                foreach (var e in row) _actors[e.Id].Index = index;
            }
        }

        /// <summary>The largest thing of this row stands there more than once, side by side. Two buttons on one row are no grid.</summary>
        private static bool IsGrid(List<Element> row)
        {
            if (row.Count < 2) return false;
            var first = row.OrderByDescending(e => e.Rect.Width * e.Rect.Height).First();
            return row.Any(e => e != first && e.Part == first.Part && e.Rect.Width.Equals(first.Rect.Width) && e.Rect.Height.Equals(first.Rect.Height) && (e.Rect.X >= first.Rect.Right || first.Rect.X >= e.Rect.Right));
        }

        /// <summary>The part has another state or another value now.</summary>
        public void Change(Element e)
        {
            var a = _actors[e.Id];
            a.Element = e;
            if (e.Enters != null && e.Enters.Goes != 0 && float.IsNaN(a.GoesSince)) a.GoesSince = _now;
        }

        /// <summary>False when nothing happens: the part is locked, is not there yet, or the screen is on its way out.</summary>
        public bool Press(string id, float now)
        {
            var a = _actors[id];
            if (!Parts.Answers(a.Element) || now >= _closed) return false;
            a.Down = true;
            a.PressedAt = now;
            a.RingsAt = now;
            return true;
        }

        /// <summary>This part was pressed on another stage, whose clock says otherwise: it is pressed here since then.</summary>
        public void Hold(string id, Stage before, string was)
        {
            var (a, b) = (_actors[id], before._actors[was]);
            (a.Down, a.PressedAt, a.RingsAt) = (b.Down, _now - (before._now - b.PressedAt), _now - (before._now - b.RingsAt));
            b.Down = false;
        }

        /// <summary>inside: the finger is still on the part. Beside it, letting go takes the press back. True: it was a tap.</summary>
        public bool Release(string id, float now, bool inside = true)
        {
            var a = _actors[id];
            if (!a.Down) return false;
            a.Down = false;
            a.From = _motion.Pressed(now - a.PressedAt);
            a.ReleasedAt = now;
            if (!inside) a.RingsAt = float.NegativeInfinity; // it was no tap
            return inside && now < _closed && Parts.Answers(a.Element);
        }

        public void Close(float now) => _closed = Math.Min(_closed, now);
        public bool Gone(float now) => now - _closed >= (_way == Way.Fade ? _motion.FadeOutTime : _motion.CloseTime);

        /// <summary>To the end of the opening, for pictures.</summary>
        public void Settle() => _opened = float.NegativeInfinity;

        public Pose PoseOf(string id, float now)
        {
            var a = _actors[id];
            _now = now;
            var entry = a.Element.Enters;
            if (entry?.Hidden == true) return new Pose(1, 0, 0, 0, 0, 0, 0);
            if (a.Element.Part == "scrim") return new Pose(1, 0, 0, now < _closed ? 1 : 1 - _motion.Left(now - _closed), 0, 0, 0);
            float size = 1, dark = 0;
            (float Way, float Alpha) ring = (0, 0);
            if (a.Down)
            {
                size = _motion.Pressed(now - a.PressedAt);
                dark = _motion.Darkness(now - a.PressedAt);
            }
            else if (!float.IsNegativeInfinity(a.ReleasedAt))
            {
                size = _motion.Released(now - a.ReleasedAt, a.From);
                dark = _motion.Brightens(now - a.ReleasedAt);
            }
            // At once under the finger, and it goes on when that has left.
            ring = _motion.Ring(now - a.RingsAt);
            var e = a.Element;
            if (e.Part == "art") (size, dark) = (1, 0); // a whole figure does not jump, the light at the finger is enough
            Pose At(float side, float move, float alpha) => new Pose(size, side, move, alpha, dark, ring.Way, ring.Alpha);
            float open = now - _opened + (entry?.Age ?? 0) - (entry?.Wait ?? 0), gone = now < _closed ? -1 : now - _closed;
            var aside = entry == null || entry.Goes == 0 ? 0 : entry.Goes * _wide * _motion.WentAside(float.IsNaN(a.GoesSince) ? float.PositiveInfinity : now - a.GoesSince, entry.Along);
            if (e.Held && gone < 0) return At(aside, 0, 1);
            var seen = entry?.Waits == true ? Motion.Waiting(Math.Min(open, open - gone)) : 1;
            var comes = entry?.Waits == true || e.Held ? 0
                : entry != null && entry.From != 0 ? entry.From * _wide * (1 - _motion.PageArrived(open))
                : _wide * (1 - (e.At == Placing.List ? _motion.RowArrived(open, a.Index) : _motion.PageArrived(open)));
            if (_way == Way.Fade)
            {
                var slides = entry?.Slides == true;
                return At(aside + (slides ? comes : 0), 0, seen * (gone >= 0 ? 1 - _motion.FadedOut(gone) : slides ? 1 : _motion.FadedIn(open)));
            }
            if (_way == Way.PopUp)
            {
                size *= _motion.PopUp(open);
                return At(aside, 24 * Math.Max(0, _motion.Left(gone)), seen * (1 - _motion.Left(gone)));
            }
            // The frame of the menus and the picture behind it all stand still.
            if (e.Still || e.At == "fill") return At(0, 0, 1);
            return At(comes + aside + _wide * _motion.Left(gone), 0, seen);
        }

        private sealed class Actor
        {
            public Actor(Element element) => Element = element;

            public Element Element { get; set; }

            /// <summary>Its row in a list.</summary>
            public int Index { get; set; }
            public bool Down { get; set; }
            public float PressedAt { get; set; }

            /// <summary>Since when it goes to the side (Entry.Goes). When all is built anew in the middle of that, it is gone.</summary>
            public float GoesSince { get; set; } = float.NaN;
            public float RingsAt { get; set; } = float.NegativeInfinity;
            public float ReleasedAt { get; set; } = float.NegativeInfinity;
            public float From { get; set; } = 1;
        }
    }
}
