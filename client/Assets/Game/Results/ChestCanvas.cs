using System.Collections.Generic;
using Game.App;
using Game.UiKit;
using UnityEngine;
using UnityEngine.UIElements;
using Box = Game.UiKit.Box;

namespace Game.Results
{
    /// <summary>
    /// Paints the show of the chests into the page of the drops, as FigureOnStage does with a hero: what lies over the page lies over it too. Each spot gets its element once. After that only its place, size,
    /// turn and light are told anew, by transform and not by layout, so nothing is measured or made while it runs.
    /// </summary>
    internal sealed class ChestCanvas : IChestCanvas
    {
        /// <summary>An element is as large as its picture is shown at rest, and then only scaled.</summary>
        private sealed class Painted
        {
            public VisualElement Element = null!;
            public string Picture = "";
            public Box Box;
            public float Alpha = -1, Turn;
            public float Width, Height;
        }

        private readonly KitArt _art = new KitArt();
        private readonly VisualElement _all = new VisualElement { name = "Chests", pickingMode = PickingMode.Ignore };
        private readonly List<Painted> _painted = new List<Painted>();

        public ChestCanvas() => _all.style.position = Position.Absolute;

        public void Draw(string ground, float below, ChestSpot[] spots)
        {
            if (_all.panel == null || _all.parent?.name != ground)
            {
                // The first picture, or the page was built anew.
                var frame = Object.FindFirstObjectByType<SceneFrame>();
                var on = frame == null ? null : frame.Menu.Q(ground);
                if (on == null) return;
                on.Add(_all);
            }
            if (_painted.Count == 0) Make(spots);
            for (var i = 0; i < spots.Length; i++) Paint(_painted[i], spots[i], below);
        }

        /// <summary>The elements stay where they are and go with the page. Their textures belong to Unity, only the sprites were ours.</summary>
        public void Drop() => _art.Dispose();

        private void Make(ChestSpot[] spots)
        {
            foreach (var spot in spots)
            {
                var element = new VisualElement { name = spot.Id, pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                element.style.position = Position.Absolute;
                element.style.left = element.style.top = 0;
                element.style.opacity = 0;
                element.style.unityBackgroundImageTintColor = _art.Color(spot.Tint);
                _all.Add(element);
                _painted.Add(new Painted { Element = element });
            }
        }

        private void Paint(Painted p, ChestSpot spot, float below)
        {
            var s = p.Element.style;
            if (p.Alpha != spot.Alpha) s.opacity = p.Alpha = spot.Alpha;
            if (spot.Alpha <= 0) return;
            if (p.Picture != spot.Picture)
            {
                p.Picture = spot.Picture;
                var picture = _art.Picture(spot.Picture);
                s.backgroundImage = new StyleBackground(picture.texture);
                int side = _art.Look.Slice(spot.Picture), end = _art.Look.SliceDown(spot.Picture);
                s.unitySliceLeft = s.unitySliceRight = side;
                s.unitySliceTop = s.unitySliceBottom = side > 0 ? end : 0;
                s.unitySliceScale = 1f;
                // What keeps its corners is laid out as large as a card, so that they are as thick as on the card that takes its place.
                (p.Width, p.Height) = side > 0 ? (CardSize, CardSize) : (picture.rect.width, picture.rect.height);
                s.width = p.Width;
                s.height = p.Height;
                if (side <= 0) s.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                p.Box = default;
            }
            if (p.Turn != spot.Turn)
            {
                p.Turn = spot.Turn;
                s.rotate = new Rotate(Angle.Degrees(spot.Turn)); // around its middle
            }
            if (p.Box.Equals(spot.Box)) return;
            p.Box = spot.Box;
            s.translate = new Translate(spot.Box.MiddleX - p.Width / 2, spot.Box.MiddleY - p.Height / 2 - below);
            s.scale = new Scale(new Vector2(spot.Box.Width / p.Width, spot.Box.Height / p.Height));
        }

        private const float CardSize = 168;
    }
}
