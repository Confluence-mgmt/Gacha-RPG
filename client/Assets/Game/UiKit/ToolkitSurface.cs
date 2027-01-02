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
        private float? _listWanted;

        /// <summary>layer: a later one lies over an earlier one, whenever it was opened. left and top: how far our zero, the corner of the whole canvas, lies outside the safe area of the menu.</summary>
        public ToolkitSurface(VisualElement menu, float left, float top, float width, float height, KitArt art, int layer = 0)
        {
            _art = art;
            _root = Place("UiKit", new Box(-left, -top, width, height), default);
            _root.userData = layer;
            var at = menu.childCount;
            while (at > 0 && menu[at - 1].userData is int other && other > layer) at--;
            menu.Insert(at, _root);
        }

        public float ListAt
        {
            get => _listWanted ?? _list?.scrollOffset.y ?? 0;
            set
            {
                if (_list == null) return;
                _listWanted = value;
                Scroll();
            }
        }

        /// <summary>Unity does not move a list whose height it has not laid out yet. Then it is done right after that.</summary>
        private void Scroll()
        {
            if (_listWanted is not { } y || _list!.contentContainer.layout.height is not > 0) return;
            _list.scrollOffset = new Vector2(0, y);
            _listWanted = null;
        }

        /// <summary>
        /// UI Toolkit copies small pictures into one large one that it draws itself. With -nographics, as in the tests, that fails and Unity
        /// says so as an error. There nothing is drawn, so it keeps none. Before the first picture is there.
        /// </summary>
        public static void WithoutGraphics(VisualElement menu)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null && menu.panel is IRuntimePanel panel)
                panel.panelSettings.dynamicAtlasSettings.customFilter = (Texture2D picture, ref DynamicAtlasFilters filters) => false;
        }

        public void List(Box window, float height)
        {
            _window = window;
            _list = new ScrollView(ScrollViewMode.Vertical) { name = "List", verticalScrollerVisibility = ScrollerVisibility.Hidden, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            Lay(_list, window, default);
            _list.contentContainer.style.height = height;
            _list.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => Scroll());
            _root.Add(_list);
        }

        public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList)
        {
            if (!_nodes.TryGetValue(part, out var node))
            {
                var holder = Place(part, box, inList ? _window : default);
                (inList ? _list!.contentContainer : _root).Add(holder);
                _nodes.Add(part, node = new Node(holder, box, inList, Place("Pieces", box, box)));
                holder.Add(node.Drawing);
            }
            foreach (var old in node.Pieces) _words.Remove(old.Id);
            node.Pieces = pieces;
            node.Drawing.Clear();
            node.Painted.Clear();
            node.Drawn.Clear();
            foreach (var p in pieces)
            {
                if (p.Kind == PieceKind.Word) Word(p, node);
                else Picture(p, node);
            }
            if (!_wordsShown) ShowWords(false);
        }

        public void Move(string part, Box box)
        {
            var node = _nodes[part];
            foreach (var p in node.Pieces)
                if (p.Kind == PieceKind.Word)
                    foreach (var line in _words[p.Id]) line.Move(box.X - node.Box.X, box.Y - node.Box.Y);
            node.Box = box;
            Lay(node.Holder, box, node.InList ? _window : default);
        }

        public void Alter(string part, Piece piece)
        {
            var node = _nodes[part];
            if (piece.Kind == PieceKind.Word)
            {
                var layers = _words[piece.Id][0].Layers;
                var role = _art.Look.Role(piece);
                var line = new Line(piece.Text, piece.Box, role, piece.Align, _art, layers);
                var kinds = MenuLettering.For(role);
                for (var i = 0; i < layers.Count; i++)
                {
                    layers[i].text = piece.Text;
                    Lay(layers[i], piece.Box, node.Box);
                    Size(layers[i], role, kinds[i].Outline, line.ToMiddle + kinds[i].Down);
                }
                _words[piece.Id][0] = line;
                return;
            }
            var element = node.Drawn[piece.Id];
            Lay(element, piece.Box, node.Box);
            if (element is RingElement ring)
            {
                ring.Share = piece.Share;
                return;
            }
            element.style.rotate = new Rotate(Angle.Degrees(piece.Turn));
            if (piece.Cover) return; // it only ever keeps its picture
            var color = _art.Color(piece.Tint);
            Paint(element, piece.Picture, color);
            var painted = node.Painted.FindIndex(p => p.Element == element);
            node.Painted[painted] = (element, color);
        }

        public void Touch(string part, Box place, Hand touch)
        {
            var node = _nodes[part];
            node.Ring = Place("Ring", node.Box, node.Box);
            Paint(node.Ring, "tap_ring", _art.Color("ready"));
            node.Ring.style.opacity = 0;
            node.Holder.Add(node.Ring);
            var hand = Place("Touch", place, node.Box);
            hand.pickingMode = PickingMode.Position;
            var list = node.InList ? _list : null;
            // Inside a list its corner moves with the list.
            Vector2 At(IPointerEvent e) => list == null
                ? _root.WorldToLocal(e.position)
                : list.contentContainer.WorldToLocal(e.position) + new Vector2(_window.X, _window.Y);
            hand.RegisterCallback<PointerDownEvent>(e =>
            {
                var at = At(e);
                // Held, so that a finger that slides off is still ours. In a list it may want to move the list instead.
                if (list == null) hand.CapturePointer(e.pointerId);
                node.Pointer = e.pointerId;
                touch.Down(at.x, at.y);
            });
            hand.RegisterCallback<PointerMoveEvent>(e =>
            {
                var at = At(e);
                // To the side it is ours, also in a list: then the list gets no more of it.
                if (touch.Move(at.x, at.y) && list != null && touch.Sideways && !hand.HasPointerCapture(e.pointerId)) hand.CapturePointer(e.pointerId);
                // It was taken over from another screen and held for that, and wants to move the list now.
                else if (list != null && !touch.IsDown && hand.HasPointerCapture(e.pointerId)) hand.ReleasePointer(e.pointerId);
            });
            hand.RegisterCallback<PointerUpEvent>(e =>
            {
                if (hand.HasPointerCapture(e.pointerId)) hand.ReleasePointer(e.pointerId);
                touch.Up(hand.worldBound.Contains(e.position));
            });
            hand.RegisterCallback<PointerCancelEvent>(_ => touch.Cancel());
            hand.RegisterCallback<PointerLeaveEvent>(e =>
            {
                if (list != null && !hand.HasPointerCapture(e.pointerId)) touch.Cancel();
            });
            node.Holder.Add(hand);
            node.Hand = hand;
        }

        /// <summary>Held, also in a list: the finger came down on another element, and no event of it would find this one by itself once it has moved.</summary>
        public void Hold(string part, IKitSurface before)
        {
            if (!(before is ToolkitSurface other) || !other._nodes.TryGetValue(part, out var from) || from.Pointer is not { } pointer) return;
            var node = _nodes[part];
            node.Pointer = pointer;
            node.Hand!.CapturePointer(pointer);
        }

        /// <summary>A finger that is down on one of them stays with it until it lifts: it is held (CapturePointer).</summary>
        public void LetThrough() => _root.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);

        /// <summary>Here nothing can come back: Dispose takes all of it out in one go.</summary>
        public void Vanish() { }

        public void Light(string part, Box place) => Lay(_nodes[part].Ring!, place, _nodes[part].Box);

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
            foreach (var label in _words.Values.SelectMany(w => w).SelectMany(l => l.Layers)) label.style.opacity = on ? 1 : 0;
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
                node.Drawn.Add(p.Id, ring);
                return;
            }
            var element = Place(p.Id, p.Box, node.Box);
            if (p.Turn != 0) element.style.rotate = new Rotate(Angle.Degrees(p.Turn)); // around its middle, where Unity's transform-origin is
            Paint(element, p.Picture, color);
            if (p.Cover) element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            node.Drawing.Add(element);
            node.Drawn.Add(p.Id, element);
            node.Painted.Add((element, color));
        }

        private void Paint(VisualElement element, string picture, Color color)
        {
            var s = element.style;
            s.backgroundImage = new StyleBackground(_art.Picture(picture).texture);
            s.unityBackgroundImageTintColor = color;
            int side = _art.Look.Slice(picture), end = _art.Look.SliceDown(picture);
            // Also when there is nothing to slice: another picture may have been here before.
            s.unitySliceLeft = s.unitySliceRight = side;
            s.unitySliceTop = s.unitySliceBottom = side > 0 ? end : 0;
            if (side > 0)
            {
                s.backgroundRepeat = StyleKeyword.Null;
                s.backgroundSize = StyleKeyword.Null;
                s.backgroundPositionX = StyleKeyword.Null;
                s.backgroundPositionY = StyleKeyword.Null;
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
            var role = _art.Look.Role(p);
            var lines = new List<Line>();
            foreach (var (text, box) in _art.Lines(p))
            {
                var kinds = MenuLettering.For(role);
                var line = new Line(text, box, role, p.Align, _art, kinds.Select(k => Letters(p, role, text, k.Outline)).ToArray());
                for (var i = 0; i < kinds.Count; i++)
                {
                    Lay(line.Layers[i], box, node.Box);
                    Size(line.Layers[i], role, kinds[i].Outline, line.ToMiddle + kinds[i].Down);
                    node.Drawing.Add(line.Layers[i]);
                }
                lines.Add(line);
            }
            _words.Add(p.Id, lines);
        }

        /// <summary>One layer of a line of words. outline: 0 for the letters themselves, else what lies behind them: MenuLettering.</summary>
        private Label Letters(Piece p, Role role, string text, float outline)
        {
            var label = new Label(text) { name = outline > 0 ? MenuLettering.Behind : p.Id, pickingMode = PickingMode.Ignore, enableRichText = false };
            var s = label.style;
            s.marginLeft = s.marginTop = s.marginRight = s.marginBottom = 0;
            s.paddingLeft = s.paddingTop = s.paddingRight = s.paddingBottom = 0;
            s.unityFontDefinition = FontDefinition.FromSDFFont(_art.MenuLetters(role));
            s.color = _art.Color(outline > 0 ? role.Outline : p.WordColor == "" ? role.Color : p.WordColor);
            s.whiteSpace = WhiteSpace.NoWrap;
            s.overflow = Overflow.Visible;
            s.unityTextAlign = p.Align == "left" ? TextAnchor.MiddleLeft : p.Align == "right" ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            if (outline == 0 && role.Fall != "" && p.WordColor == "")
            {
                Color top = _art.Color(role.Color), foot = _art.Color(role.Fall);
                var space = MenuLettering.Padding * role.Size / Lettering.Sampled;
                label.PostProcessTextVertices = glyphs => Fall(glyphs, top, foot, space);
            }
            return label;
        }

        /// <summary>
        /// From one color at the top of the letters to another at their foot (Role.Fall). Each letter is a square with room around it, for its outline: space.
        /// So the color at a corner lies beyond the one that the letter begins or ends with. https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/uielements/textelement/postprocesstextvertices
        /// </summary>
        private static void Fall(TextElement.GlyphsEnumerable glyphs, Color top, Color foot, float space)
        {
            float from = float.MaxValue, to = float.MinValue;
            foreach (var glyph in glyphs)
                for (var i = 0; i < glyph.vertices.Length; i++)
                {
                    var y = glyph.vertices[i].position.y;
                    (from, to) = (Mathf.Min(from, y), Mathf.Max(to, y));
                }
            (from, to) = (from + space, to - space);
            if (to <= from) return;
            foreach (var glyph in glyphs)
            {
                var corners = glyph.vertices;
                for (var i = 0; i < corners.Length; i++)
                {
                    var corner = corners[i];
                    var color = Color.LerpUnclamped(top, foot, (corner.position.y - from) / (to - from));
                    corner.tint = new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), corner.tint.a / 255f);
                    corners[i] = corner;
                }
            }
        }

        /// <summary>What goes with the size of the letters: it can be new when the words are.</summary>
        private void Size(Label label, Role role, float outline, float down)
        {
            var s = label.style;
            s.fontSize = role.Size;
            s.unityFontStyleAndWeight = role.Slant ? FontStyle.Italic : FontStyle.Normal;
            s.translate = new Translate(0, down);
            if (outline > 0)
            {
                s.unityTextOutlineWidth = outline;
                s.unityTextOutlineColor = _art.Color(role.Outline);
            }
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
        /// metrics of TextMeshPro for the same font file, as the pen of a font engine does. How wide the whole line came out it does say: pairs
        /// like "To" stand closer than their advances, and the glyphs do not tell that.
        /// </summary>
        private sealed class Line
        {
            private readonly string _text;
            private Box _box;
            private readonly string _align;
            private readonly TMPro.TMP_FontAsset _font;
            private readonly float _scale;

            public Line(string text, Box box, Role role, string align, KitArt art, IReadOnlyList<Label> layers)
            {
                _text = text;
                _box = box;
                _align = align;
                _font = art.Letters(role);
                Layers = layers;
                _scale = role.Size / _font.faceInfo.pointSize * _font.faceInfo.scale;
                KitArt.Learn(_font, text);
                ToMiddle = Ink.ToMiddle(_font.faceInfo.ascentLine, _font.faceInfo.descentLine, _font.faceInfo.capLine) * _scale;
            }

            /// <summary>From the back to the front. The last one is the letters: MenuLettering.</summary>
            public IReadOnlyList<Label> Layers { get; }
            public float ToMiddle { get; }
            public void Move(float x, float y) => _box = _box.Moved(x, y);

            public IReadOnlyList<Box> InkBoxes()
            {
                var letters = _text.Select(c => _font.characterLookupTable[c].glyph).ToArray();
                var advances = letters.Sum(g => g.metrics.horizontalAdvance) * _scale;
                const VisualElement.MeasureMode Free = VisualElement.MeasureMode.Undefined;
                var closer = Ink.Closer(advances, Layers[Layers.Count - 1].MeasureTextSize(_text, float.NaN, Free, float.NaN, Free).x, letters.Length);
                var width = advances + closer * (letters.Length - 1);
                var pen = _box.X + (_align == "left" ? 0 : _align == "right" ? _box.Width - width : (_box.Width - width) / 2);
                var baseline = -(_box.MiddleY + _font.faceInfo.capLine * _scale / 2);
                var glyphs = new List<Glyph>();
                foreach (var g in letters)
                {
                    glyphs.Add(new Glyph(0, pen, baseline, g.metrics.horizontalBearingX, g.metrics.horizontalBearingY, g.metrics.width, g.metrics.height, _scale));
                    pen += g.metrics.horizontalAdvance * _scale + closer;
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
            private float _share;

            public RingElement(Texture2D picture, Color color, float share)
            {
                _picture = picture;
                _color = color;
                _share = Mathf.Clamp01(share);
                generateVisualContent += Draw;
            }

            public float Share
            {
                set
                {
                    _share = Mathf.Clamp01(value);
                    MarkDirtyRepaint();
                }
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
                    uv = new Vector2(.5f + x, .5f - y),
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
            public Node(VisualElement holder, Box box, bool inList, VisualElement drawing)
            {
                Holder = holder;
                Box = box;
                InList = inList;
                Drawing = drawing;
            }

            public VisualElement Holder { get; }
            public Box Box { get; set; }
            public bool InList { get; }
            public VisualElement Drawing { get; }
            public Dictionary<string, VisualElement> Drawn { get; } = new Dictionary<string, VisualElement>();
            public VisualElement? Ring { get; set; }
            public VisualElement? Hand { get; set; }

            /// <summary>The finger that came down here last.</summary>
            public int? Pointer { get; set; }
            public IReadOnlyList<Piece> Pieces { get; set; } = Array.Empty<Piece>();
            public List<(VisualElement Element, Color Color)> Painted { get; } = new List<(VisualElement, Color)>();
        }
    }
}
