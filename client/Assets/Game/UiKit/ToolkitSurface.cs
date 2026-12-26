using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UiKit
{
    /// <summary>UI Toolkit: the menus.</summary>
    internal sealed class ToolkitSurface : IKitSurface
    {
        private readonly KitArt _art;
        private readonly VisualElement _root;
        private readonly Dictionary<string, Node> _nodes = new Dictionary<string, Node>();
        private readonly Dictionary<string, List<Line>> _words = new Dictionary<string, List<Line>>();
        private ScrollView? _list;
        private Box _window;
        private bool _wordsShown = true;

        /// <summary>left and top: how far our zero, the corner of the whole canvas, lies outside the safe area of the menu.</summary>
        public ToolkitSurface(VisualElement menu, float left, float top, float width, float height, KitArt art)
        {
            _art = art;
            _root = Place("UiKit", new Box(-left, -top, width, height), default);
            menu.Add(_root);
        }

        public void List(Box window, float height)
        {
            _window = window;
            _list = new ScrollView(ScrollViewMode.Vertical) { name = "List", verticalScrollerVisibility = ScrollerVisibility.Hidden };
            Lay(_list, window, default);
            _list.contentContainer.style.height = height;
            _root.Add(_list);
        }

        public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList)
        {
            if (!_nodes.TryGetValue(part, out var node))
            {
                var holder = Place(part, box, inList ? _window : default);
                (inList ? _list!.contentContainer : _root).Add(holder);
                _nodes.Add(part, node = new Node(holder, box, Place("Pieces", box, box)));
                holder.Add(node.Drawing);
            }
            foreach (var old in node.Pieces) _words.Remove(old.Id);
            node.Pieces = pieces;
            node.Drawing.Clear();
            node.Painted.Clear();
            foreach (var p in pieces)
            {
                if (p.Kind == PieceKind.Word) Word(p, node);
                else Picture(p, node);
            }
            if (!_wordsShown) ShowWords(false);
        }

        public void Touch(string part, Box place, Touch touch)
        {
            var node = _nodes[part];
            var around = CanvasSurface.Around(node.Box);
            node.Ring = Place("Ring", around, node.Box);
            Paint(node.Ring, "tap_ring", _art.Color("ready"));
            node.Ring.style.opacity = 0;
            node.Holder.Add(node.Ring);
            var hand = Place("Touch", place, node.Box);
            hand.pickingMode = PickingMode.Position;
            var holds = node.Holder.GetFirstAncestorOfType<ScrollView>() == null;
            var down = false;
            var start = Vector2.zero;
            float X(IPointerEvent e) => _root.WorldToLocal(e.position).x;
            void Up(bool inside)
            {
                if (!down) return;
                down = false;
                touch.Up(inside);
            }

            hand.RegisterCallback<PointerDownEvent>(e =>
            {
                down = true;
                start = e.position;
                // Held, so that a finger that slides off is still ours. In a list it may want to move the list instead.
                if (holds) hand.CapturePointer(e.pointerId);
                touch.Down(X(e));
            });
            hand.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!down) return;
                if (holds) touch.Move(X(e));
                else if (((Vector2)e.position - start).magnitude > 20) Up(false);
            });
            hand.RegisterCallback<PointerUpEvent>(e =>
            {
                if (hand.HasPointerCapture(e.pointerId)) hand.ReleasePointer(e.pointerId);
                Up(hand.worldBound.Contains(e.position));
            });
            hand.RegisterCallback<PointerCancelEvent>(_ => Up(false));
            hand.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (!holds) Up(false);
            });
            node.Holder.Add(hand);
        }

        public void Pose(string part, Pose pose)
        {
            var node = _nodes[part];
            node.Holder.style.scale = new Scale(new Vector2(pose.Scale, pose.Scale));
            node.Holder.style.translate = new Translate(pose.Side, pose.Move);
            node.Holder.style.opacity = pose.Alpha;
            var light = 1 - pose.Dark;
            foreach (var (element, color) in node.Painted)
                element.style.unityBackgroundImageTintColor = new Color(color.r * light, color.g * light, color.b * light, color.a);
            if (node.Ring == null) return;
            node.Ring.style.opacity = pose.RingAlpha;
            var way = .55f + .45f * pose.RingWay;
            node.Ring.style.scale = new Scale(new Vector2(way, way));
        }

        public IReadOnlyList<Box> InkOf(Piece piece) => _words[piece.Id].SelectMany(l => l.InkBoxes()).ToArray();

        public void ShowWords(bool on)
        {
            _wordsShown = on;
            foreach (var line in _words.Values.SelectMany(w => w)) line.Label.style.opacity = on ? 1 : 0;
        }

        public void Dispose() => _root.RemoveFromHierarchy();

        private void Picture(Piece p, Node node)
        {
            var color = _art.Color(p.Tint);
            if (p.Kind == PieceKind.Ring)
            {
                var ring = new RingElement(_art.Picture(p.Picture).texture, color, p.Share) { name = p.Id, pickingMode = PickingMode.Ignore };
                Lay(ring, p.Box, node.Box);
                node.Drawing.Add(ring);
                return;
            }
            var element = Place(p.Id, p.Box, node.Box);
            Paint(element, p.Picture, color);
            if (p.Cover) element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            node.Drawing.Add(element);
            node.Painted.Add((element, color));
        }

        private void Paint(VisualElement element, string picture, Color color)
        {
            var s = element.style;
            s.backgroundImage = new StyleBackground(_art.Picture(picture).texture);
            s.unityBackgroundImageTintColor = color;
            int side = _art.Look.Slice(picture), end = _art.Look.SliceDown(picture);
            if (side > 0)
            {
                s.unitySliceLeft = s.unitySliceRight = side;
                s.unitySliceTop = s.unitySliceBottom = end;
                s.unitySliceScale = 1f;
                return;
            }
            s.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            s.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            s.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            s.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        }

        private void Word(Piece p, Node node)
        {
            var role = _art.Look.Role(p.Role);
            var lines = new List<Line>();
            foreach (var (text, box) in _art.Lines(p))
            {
                var label = new Label(text) { name = p.Id, pickingMode = PickingMode.Ignore, enableRichText = false };
                Lay(label, box, node.Box);
                var s = label.style;
                s.marginLeft = s.marginTop = s.marginRight = s.marginBottom = 0;
                s.paddingLeft = s.paddingTop = s.paddingRight = s.paddingBottom = 0;
                s.unityFontDefinition = FontDefinition.FromSDFFont(_art.MenuLetters(role));
                s.fontSize = role.Size;
                s.color = _art.Color(p.WordColor == "" ? role.Color : p.WordColor);
                s.whiteSpace = WhiteSpace.NoWrap;
                s.overflow = Overflow.Visible;
                s.unityTextAlign = p.Align == "left" ? TextAnchor.MiddleLeft : p.Align == "right" ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                if (role.Outline != "")
                {
                    s.unityTextOutlineWidth = role.OutlineWidth;
                    s.unityTextOutlineColor = _art.Color(role.Outline);
                    s.textShadow = new TextShadow { offset = new Vector2(0, role.ShadowDown), blurRadius = 0, color = _art.Color(role.Outline) };
                }
                var line = new Line(text, box, role, p.Align, _art, label);
                s.translate = new Translate(0, line.ToMiddle);
                lines.Add(line);
                node.Drawing.Add(label);
            }
            _words.Add(p.Id, lines);
        }

        private static VisualElement Place(string id, Box box, Box from)
        {
            var element = new VisualElement { name = id, pickingMode = PickingMode.Ignore };
            Lay(element, box, from);
            return element;
        }

        private static void Lay(VisualElement element, Box box, Box from)
        {
            var s = element.style;
            s.position = Position.Absolute;
            s.left = box.X - from.X;
            s.top = box.Y - from.Y;
            s.width = box.Width;
            s.height = box.Height;
        }

        /// <summary>
        /// One line of words. UI Toolkit does not say where it drew each letter, so this lays the same letters out again with the glyph
        /// metrics of TextMeshPro for the same font file, as the pen of a font engine does.
        /// </summary>
        private sealed class Line
        {
            private readonly string _text;
            private readonly Box _box;
            private readonly string _align;
            private readonly TMPro.TMP_FontAsset _font;
            private readonly float _scale;

            public Line(string text, Box box, Role role, string align, KitArt art, Label label)
            {
                _text = text;
                _box = box;
                _align = align;
                _font = art.Letters(role);
                Label = label;
                _scale = role.Size / _font.faceInfo.pointSize * _font.faceInfo.scale;
                _font.TryAddCharacters(text);
                ToMiddle = Ink.ToMiddle(_font.faceInfo.ascentLine, _font.faceInfo.descentLine, _font.faceInfo.capLine) * _scale;
            }

            public Label Label { get; }
            public float ToMiddle { get; }

            public IReadOnlyList<Box> InkBoxes()
            {
                var letters = _text.Select(c => _font.characterLookupTable[c].glyph).ToArray();
                var width = letters.Sum(g => g.metrics.horizontalAdvance) * _scale;
                var pen = _box.X + (_align == "left" ? 0 : _align == "right" ? _box.Width - width : (_box.Width - width) / 2);
                var baseline = -(_box.MiddleY + _font.faceInfo.capLine * _scale / 2);
                var glyphs = new List<Glyph>();
                foreach (var g in letters)
                {
                    glyphs.Add(new Glyph(0, pen, baseline, g.metrics.horizontalBearingX, g.metrics.horizontalBearingY, g.metrics.width, g.metrics.height, _scale));
                    pen += g.metrics.horizontalAdvance * _scale;
                }
                return Ink.Lines(glyphs, (x, y) => (x, -y));
            }
        }

        /// <summary>A share of a round picture, from the top, clockwise: UI Toolkit has no filled picture of its own.</summary>
        private sealed class RingElement : VisualElement
        {
            private const int Steps = 64;
            private readonly Texture2D _picture;
            private readonly Color _color;
            private readonly float _share;

            public RingElement(Texture2D picture, Color color, float share)
            {
                _picture = picture;
                _color = color;
                _share = Mathf.Clamp01(share);
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext context)
            {
                var steps = Mathf.CeilToInt(Steps * _share);
                if (steps == 0) return;
                var mesh = context.Allocate(steps + 2, steps * 3, _picture);
                Vertex Corner(float x, float y) => new Vertex
                {
                    position = new Vector3(contentRect.width * (.5f + x), contentRect.height * (.5f + y), Vertex.nearZ),
                    tint = _color,
                    uv = new Vector2(mesh.uvRegion.x + (.5f + x) * mesh.uvRegion.width, mesh.uvRegion.y + (.5f - y) * mesh.uvRegion.height),
                };
                mesh.SetNextVertex(Corner(0, 0));
                for (var i = 0; i <= steps; i++)
                {
                    var angle = 2 * Mathf.PI * Mathf.Min(_share, i / (float)Steps);
                    mesh.SetNextVertex(Corner(.5f * Mathf.Sin(angle), -.5f * Mathf.Cos(angle)));
                }
                for (var i = 0; i < steps; i++)
                {
                    mesh.SetNextIndex(0);
                    mesh.SetNextIndex((ushort)(i + 1));
                    mesh.SetNextIndex((ushort)(i + 2));
                }
            }
        }

        private sealed class Node
        {
            public Node(VisualElement holder, Box box, VisualElement drawing)
            {
                Holder = holder;
                Box = box;
                Drawing = drawing;
            }

            public VisualElement Holder { get; }
            public Box Box { get; }
            public VisualElement Drawing { get; }
            public VisualElement? Ring { get; set; }
            public IReadOnlyList<Piece> Pieces { get; set; } = Array.Empty<Piece>();
            public List<(VisualElement Element, Color Color)> Painted { get; } = new List<(VisualElement, Color)>();
        }
    }
}
