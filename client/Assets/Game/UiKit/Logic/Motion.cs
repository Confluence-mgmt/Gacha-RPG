using System;
using System.Collections.Generic;

namespace Game.UiKit
{
    /// <summary>How a part stands at one moment. Move is in units, downwards. Ring: how far the light of a tap is, and how much still shows.</summary>
    public readonly struct Pose
    {
        public Pose(float scale, float move, float alpha, float dark, float ringWay, float ringAlpha)
        {
            Scale = scale;
            Move = move;
            Alpha = alpha;
            Dark = dark;
            RingWay = ringWay;
            RingAlpha = ringAlpha;
        }

        public float Scale { get; }
        public float Move { get; }
        public float Alpha { get; }
        public float Dark { get; }
        public float RingWay { get; }
        public float RingAlpha { get; }
        public static Pose Still => new Pose(1, 0, 1, 0, 0, 0);
    }

    /// <summary>The times and curves of the menus (design add-on 7.1), as numbers over time in milliseconds. The values are tokens.</summary>
    public sealed class Motion
    {
        private readonly float _press, _release, _ring, _open, _step, _close, _popUp, _rollLeast, _rollMost, _lost;
        private readonly Curve _soft, _fast;

        public Motion(Look look)
        {
            _press = look.Time("press");
            _release = look.Time("release");
            _ring = look.Time("ring");
            _open = look.Time("open");
            _step = look.Time("step");
            _close = look.Time("close");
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

    /// <summary>
    /// Fingers and time on one screen, without anything to draw. Every part can be pressed from the first moment, also while the
    /// screen is still opening: nothing here waits for a movement to end.
    /// </summary>
    public sealed class Stage
    {
        private readonly Motion _motion;
        private readonly Dictionary<string, Actor> _actors = new Dictionary<string, Actor>(StringComparer.Ordinal);
        private readonly bool _popUp;
        private float _opened, _closed = float.PositiveInfinity;

        /// <summary>parts: in the order in which one reads them.</summary>
        public Stage(Motion motion, IReadOnlyList<Element> parts, float now, bool popUp = false)
        {
            _motion = motion;
            _popUp = popUp;
            _opened = now;
            foreach (var e in parts) _actors.Add(e.Id, new Actor(e, _actors.Count));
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
            return inside && Parts.Answers(a.Element);
        }

        public void Close(float now) => _closed = Math.Min(_closed, now);
        public bool Gone(float now) => now - _closed >= _motion.CloseTime;

        /// <summary>To the end of the opening, for pictures.</summary>
        public void Settle() => _opened = float.NegativeInfinity;

        public Pose PoseOf(string id, float now)
        {
            var a = _actors[id];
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
            // Pictures that fill the place stay where they are: only things on them arrive.
            if (a.Element.At == "fill") return new Pose(size, 0, 1, dark, ring.Way, ring.Alpha);
            var here = _popUp ? 1 : _motion.Arrived(now - _opened, a.Index, _actors.Count);
            if (_popUp) size *= _motion.PopUp(now - _opened);
            var left = now < _closed ? 0 : _motion.Left(now - _closed);
            return new Pose(size, 40 * (1 - here) + 24 * left, Math.Min(1, here * 2) * (1 - left), dark, ring.Way, ring.Alpha);
        }

        private sealed class Actor
        {
            public Actor(Element element, int index)
            {
                Element = element;
                Index = index;
            }

            public Element Element { get; set; }
            public int Index { get; }
            public bool Down { get; set; }
            public bool Rings { get; set; }
            public float PressedAt { get; set; }
            public float ReleasedAt { get; set; } = float.NegativeInfinity;
            public float From { get; set; } = 1;
        }
    }
}
