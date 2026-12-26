using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.StyleLab
{
    /// <summary>One screen on one surface: puts up every element of a layout and moves them. All times in milliseconds.</summary>
    internal sealed class LabStage : IDisposable
    {
        private static readonly string[] Flat = { "bell", "figure", "halo", "place_home", "place_field", "giant", "event", "ready1", "ready2", "burst", "swirl0", "swirl1" };
        private readonly ILabSurface _surface;
        private readonly ScreenLayout _layout;
        private readonly LabArt _art;
        private readonly Answer _answer;
        private readonly Dictionary<string, ILabNode> _nodes = new Dictionary<string, ILabNode>();
        private readonly List<Finger> _fingers = new List<Finger>();
        private ILabNode? _wave;
        private float _blow = float.NegativeInfinity;
        private float _dim = float.NegativeInfinity;
        private float _swing = float.NegativeInfinity;
        private float _now;

        public LabStage(ILabSurface surface, ScreenLayout layout, LabArt art, Placing placing, float height, Action<string> tapped)
        {
            _surface = surface;
            _layout = layout;
            _art = art;
            _answer = new Answer(art.Tokens);
            var groups = new Dictionary<string, ILabNode>();
            foreach (var e in layout.Elements)
            {
                var box = placing.Rect(e);
                var owner = layout.OwnerOf(e);
                ILabNode? parent = null;
                if (owner != null && !groups.TryGetValue(owner.Id, out parent))
                {
                    var at = placing.Rect(owner);
                    parent = surface.Group(owner.Id, at, .5f, owner.Swings ? 20 / at.Height : .5f);
                    groups.Add(owner.Id, parent);
                }
                else if (owner == null) parent = _nodes[e.Id] = surface.Group(e.Id, box, .5f, e.At == "field" && e.Kind == "art" ? .95f : .5f);
                Draw(e, box, parent!, height);
            }
            foreach (var owner in layout.Elements.Where(e => groups.ContainsKey(e.Id)))
            {
                var at = placing.Rect(owner);
                var wide = Math.Max(at.Width, at.Height) * 1.9f;
                var ring = surface.Group(owner.Id + "/Ring", Around(at, wide), .5f, .5f);
                surface.Picture(ring, owner.Id + "/Ring/Line", Around(at, wide), art.Picture("ring_of_tap"), RingColor(), Fit.Stretch);
                ring.Alpha(0);
                var finger = new Finger(owner, groups[owner.Id], ring, Math.Min(at.Width, at.Height) * .9f / wide);
                _fingers.Add(finger);
                if (!owner.Swings) continue;
                _wave = surface.Group("Wave", Around(at, height * 1.44f), .5f, .5f);
                surface.Picture(_wave, "Wave/Line", Around(at, height * 1.44f), art.Picture("ring_of_tap"), RingColor(), Fit.Stretch);
                _wave.Alpha(0);
            }
            foreach (var finger in _fingers)
            {
                var f = finger;
                surface.Touch(f.Owner.Id, placing.Hit(f.Owner)!.Value, () => f.Press(_now), () =>
                {
                    f.Release(_now, _answer.Pressed(_now - f.PressedAt));
                    Answered(f.Owner);
                    tapped(f.Owner.Id);
                });
            }
        }

        public ScreenLayout Layout => _layout;

        public IReadOnlyList<Box> InkOf(Element e) => _surface.InkOf(e.Id);
        public void ShowWords(bool on) => _surface.ShowWords(on);
        public void Dispose() => _surface.Dispose();

        /// <summary>For tests: a finger goes down on this and comes up again.</summary>
        public void Press(string id) => _fingers.Single(f => f.Owner.Id == id).Press(_now);

        public void Release(string id)
        {
            var f = _fingers.Single(x => x.Owner.Id == id);
            f.Release(_now, _answer.Pressed(_now - f.PressedAt));
            Answered(f.Owner);
        }

        public void Show(float now)
        {
            _now = now;
            Idle(now);
            foreach (var f in _fingers) Move(f, now);
            if (_wave != null)
            {
                var p = (now - _swing) / 760;
                _wave.Alpha(p >= 0 && p < 1 ? (1 - p) * .9f : 0);
                if (p >= 0 && p < 1) _wave.Pose(.1f + .9f * p, .1f + .9f * p);
            }
            Blow(now);
        }

        private void Answered(Element owner)
        {
            if (owner.Swings) _swing = _now;
            if (owner.Part == "unit-card" || owner.Part == "item-button") _blow = _now + 200;
            if (_nodes.ContainsKey("Place") && _layout.Elements.Any(e => e.Id == owner.Id + "/Word")) _dim = _now;
        }

        private void Move(Finger f, float now)
        {
            float size = 1, dark = 0;
            if (f.Down)
            {
                size = _answer.Pressed(now - f.PressedAt);
                dark = _answer.Darkness(now - f.PressedAt);
            }
            else if (now - f.ReleasedAt < 1000) size = _answer.Released(now - f.ReleasedAt, f.From);
            var degrees = f.Owner.Swings ? _answer.Swing(now - f.ReleasedAt) : 0;
            f.Node.Pose(size, size, degrees);
            if (dark != f.Dark) f.Node.Dark(f.Dark = dark);
            var ring = f.Down ? null : _answer.Ring(now - f.ReleasedAt);
            f.Ring.Alpha(ring?.Alpha ?? 0);
            if (ring == null) return;
            var way = f.Start + (1 - f.Start) * ring.Value.Way;
            f.Ring.Pose(way, way);
        }

        private void Idle(float now)
        {
            var turn = now / 3000 * 2 * Mathf.PI;
            if (_nodes.TryGetValue("Ring", out var halo)) halo.Pose(1, 1, now * .006f);
            if (_nodes.TryGetValue("Figure", out var figure)) figure.Pose(1, 1 + .004f * Mathf.Sin(turn));
            if (_nodes.TryGetValue("Swirl/Back", out var back)) back.Alpha(.78f + .22f * Mathf.Sin(turn * 2 + .9f));
            if (_nodes.TryGetValue("Swirl/Front", out var front)) front.Alpha(.78f + .22f * Mathf.Sin(turn * 2 + 1));
            for (var i = 0; i < 4; i++)
                if (_nodes.TryGetValue("Fighter " + (i + 1), out var fighter))
                {
                    var breath = Mathf.Sin(turn * 2 + i * 1.3f);
                    fighter.Pose(1 - .012f * breath, 1 + .016f * breath);
                }
        }

        /// <summary>A blow: the light, the numbers and a short shudder of the boss. At rest they stand still, so that a picture shows them.</summary>
        private void Blow(float now)
        {
            if (!_nodes.TryGetValue("Burst", out var burst)) return;
            var since = now - _blow;
            var place = _nodes["Place"];
            var dim = now - _dim;
            place.Dark(dim >= 0 && dim < 1000 ? .5f * Mathf.Min(1, dim / 120, (1000 - dim) / 300) : 0);
            if (since < 0) return;
            burst.Alpha(Mathf.Clamp01(1.6f - since / 700));
            var pop = .6f + .4f * Mathf.Clamp01(since / 160);
            burst.Pose(pop, pop, since < 700 ? since * .02f : 0);
            _nodes["Boss"].Pose(1, 1, since < 280 ? Mathf.Sin(since * .13f) * 1.2f * (1 - since / 280) : 0);
            foreach (var e in _layout.Elements)
                if (e.Id.StartsWith("Hits/", StringComparison.Ordinal))
                {
                    var big = 1.7f - .7f * Mathf.Clamp01(since / 120);
                    _nodes[e.Id].Pose(big, big);
                }
            if (since > 1200)
            {
                burst.Alpha(1);
                burst.Pose(1, 1);
                _blow = float.NegativeInfinity;
            }
        }

        private void Draw(Element e, Box box, ILabNode parent, float height)
        {
            if (e.Kind == "text")
            {
                _surface.Word(parent, e, box, _art.Roles[e.Role!], _art);
                return;
            }
            if (e.PlateName != null) _surface.Picture(parent, e.Id + "/Plate", box, _art.Picture(e.PlateName), Color.white, Fit.Stretch);
            if (e.Bar != null)
            {
                var color = _art.Color(e.Bar);
                if (e.Cooling)
                {
                    _surface.Block(parent, e.Id + "/Fill", box, new Color(color.r, color.g, color.b, .5f));
                    _surface.Block(parent, e.Id + "/Edge", new Box(box.X, box.Y, box.Width, 3), color);
                }
                else
                {
                    _surface.Block(parent, e.Id + "/Fill", box, color);
                    _surface.Picture(parent, e.Id + "/Gloss", box, _art.Picture("gloss"), Color.white, Fit.Stretch);
                }
            }
            if (e.Picture == null) return;
            Shadow(e, box, parent);
            var fit = e.Fit != "cover" ? Fit.Stretch : _layout.Screen == "battle" || height < 2200 ? Fit.CoverFromBelow : Fit.Cover;
            _surface.Picture(parent, e.Id + "/Picture", box, _art.Picture(e.Picture + (e.Dim ? "_dim" : "")), Color.white, fit);
        }

        private void Shadow(Element e, Box box, ILabNode parent)
        {
            var name = e.Picture!;
            var boss = name == "giant";
            if (boss || name.StartsWith("fighter", StringComparison.Ordinal))
            {
                var under = boss ? new Box(box.X + box.Width * .04f, box.Y + box.Height * .82f, box.Width * .92f, box.Height * .18f)
                    : new Box(box.X + box.Width * .14f, box.Y + box.Height * .88f, box.Width * .66f, box.Height * .14f);
                var dark = _art.Color(OutlineLook.Color(""));
                _surface.Picture(parent, e.Id + "/Shadow", under, _art.Picture("shade"), new Color(dark.r, dark.g, dark.b, _art.Direction == "a" ? .75f : .5f), Fit.Stretch);
                return;
            }
            if (_art.Direction == "b" || Flat.Contains(name) || name.StartsWith("face", StringComparison.Ordinal)
                || name.StartsWith("st_", StringComparison.Ordinal) || name.StartsWith("target", StringComparison.Ordinal)) return;
            var ink = _art.Color("outline");
            _surface.Picture(parent, e.Id + "/Shadow", new Box(box.X, box.Y + Math.Max(2, box.Height * .04f), box.Width, box.Height),
                _art.Picture(name + (e.Dim ? "_dim" : "")), new Color(ink.r * .2f, ink.g * .2f, ink.b * .2f, .5f), Fit.Stretch);
        }

        private Color RingColor() => _art.Color("tapRing");

        private static Box Around(Box at, float size) => new Box(at.X + (at.Width - size) / 2, at.Y + (at.Height - size) / 2, size, size);

        private sealed class Finger
        {
            public Finger(Element owner, ILabNode node, ILabNode ring, float start)
            {
                Owner = owner;
                Node = node;
                Ring = ring;
                Start = start;
            }

            public Element Owner { get; }
            public ILabNode Node { get; }
            public ILabNode Ring { get; }
            public float Start { get; }
            public bool Down { get; private set; }
            public float PressedAt { get; private set; } = float.NegativeInfinity;
            public float ReleasedAt { get; private set; } = float.NegativeInfinity;
            public float From { get; private set; } = 1;
            public float Dark { get; set; }

            public void Press(float now)
            {
                Down = true;
                PressedAt = now;
            }

            public void Release(float now, float from)
            {
                Down = false;
                ReleasedAt = now;
                From = from;
            }
        }
    }
}
