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
        private readonly float _press, _release, _ring, _open, _step, _close, _popUp, _row, _rowStep, _rows, _fadeOut, _fadeIn, _rollLeast, _rollMost, _lost;
        private readonly Curve _soft, _fast;

        public Motion(Look look)
        {
            _press = look.Time("press");
            _release = look.Time("release");
            _ring = look.Time("ring");
            _open = look.Time("open");
            _step = look.Time("step");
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

        /// <summary>To 96% and darker, within the time of a press.</summary>
        public float Pressed(float since) => 1 - .04f * _soft.At(since / _press);
        public float Darkness(float since) => .18f * _soft.At(since / _press);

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

        /// <summary>
        /// A part of a screen that opens: it comes up from below, one step after the part before it. All are there when the time of
        /// opening is over, so with many parts the steps get shorter.
        /// </summary>
        public float Arrived(float since, int index, int parts)
        {
            var one = _open * .6f;
            var step = parts < 2 ? 0 : Math.Min(_step, (_open - one) / (parts - 1));
            return _soft.At((since - index * step) / one);
        }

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

        /// <summary>How much of what was just taken away still shows: all of it for half the time, then it shrinks.</summary>
        public float Lost(float since) => 1 - _soft.At((since - _lost / 2) / (_lost / 2));
    }

    /// <summary>How a screen comes and goes.</summary>
    public enum Way
    {
        /// <summary>To another page of the menus: the old one slides out to the right, the rows of the new one come in from there.</summary>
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
        private readonly int _others;
        private float _opened, _closed = float.PositiveInfinity;

        /// <summary>parts: in the order in which one reads them. wide: the glass, which is how far a page slides.</summary>
        public Stage(Motion motion, IReadOnlyList<Element> parts, float now, Way way = Way.Page, float wide = 1080)
        {
            _motion = motion;
            _way = way;
            _wide = wide;
            _opened = now;
            foreach (var e in parts) _actors.Add(e.Id, new Actor(e, e.At == Placing.List ? 0 : _others++));
            // What stands beside each other in a list is one row: a stage and its magnifier, five units.
            var row = -1;
            var end = float.NegativeInfinity;
            foreach (var e in parts.Where(e => e.At == Placing.List).OrderBy(e => e.Rect.Y))
            {
                if (e.Rect.Y >= end)
                {
                    row++;
                    end = e.Rect.Bottom;
                }
                _actors[e.Id].Index = row;
            }
        }

        /// <summary>The part has another state or another value now.</summary>
        public void Change(Element e) => _actors[e.Id].Element = e;

        /// <summary>False when nothing happens: the part is locked, is not there yet, or the screen is on its way out.</summary>
        public bool Press(string id, float now)
        {
            var a = _actors[id];
            if (!Parts.Answers(a.Element) || now >= _closed) return false;
            a.Down = true;
            a.PressedAt = now;
            return true;
        }

        /// <summary>inside: the finger is still on the part. Beside it, letting go takes the press back. True: it was a tap.</summary>
        public bool Release(string id, float now, bool inside = true)
        {
            var a = _actors[id];
            if (!a.Down) return false;
            a.Down = false;
            a.From = _motion.Pressed(now - a.PressedAt);
            a.ReleasedAt = now;
            a.Rings = inside;
            return inside && now < _closed && Parts.Answers(a.Element);
        }

        public void Close(float now) => _closed = Math.Min(_closed, now);
        public bool Gone(float now) => now - _closed >= (_way == Way.Fade ? _motion.FadeOutTime : _motion.CloseTime);

        /// <summary>To the end of the opening, for pictures.</summary>
        public void Settle() => _opened = float.NegativeInfinity;

        public Pose PoseOf(string id, float now)
        {
            var a = _actors[id];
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
                if (a.Rings) ring = _motion.Ring(now - a.ReleasedAt);
            }
            var e = a.Element;
            if (e.Part == "art") (size, dark) = (1, 0); // a whole figure does not jump, the light at the finger is enough
            Pose At(float side, float move, float alpha) => new Pose(size, side, move, alpha, dark, ring.Way, ring.Alpha);
            float open = now - _opened, gone = now < _closed ? -1 : now - _closed;
            if (e.Held && gone < 0) return At(0, 0, 1);
            if (_way == Way.Fade) return At(0, 0, gone < 0 ? _motion.FadedIn(open) : 1 - _motion.FadedOut(gone));
            if (_way == Way.PopUp)
            {
                size *= _motion.PopUp(open);
                return At(0, 24 * Math.Max(0, _motion.Left(gone)), 1 - _motion.Left(gone));
            }
            // The frame of the menus and the picture behind it all stand still.
            if (e.Still || e.At == "fill") return At(0, 0, 1);
            var away = _wide * _motion.Left(gone);
            if (e.At == Placing.List) return At(_wide * (1 - _motion.RowArrived(open, a.Index)) + away, 0, 1);
            var here = _motion.Arrived(open, a.Index, _others);
            return At(away, 40 * (1 - here), Math.Min(1, here * 2));
        }

        private sealed class Actor
        {
            public Actor(Element element, int index)
            {
                Element = element;
                Index = index;
            }

            public Element Element { get; set; }
            public int Index { get; set; }
            public bool Down { get; set; }
            public bool Rings { get; set; }
            public float PressedAt { get; set; }
            public float ReleasedAt { get; set; } = float.NegativeInfinity;
            public float From { get; set; } = 1;
        }
    }
}
