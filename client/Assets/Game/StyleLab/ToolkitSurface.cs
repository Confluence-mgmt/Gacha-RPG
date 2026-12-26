using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.StyleLab
{
    /// <summary>UI Toolkit: the menus.</summary>
    internal sealed class ToolkitSurface : ILabSurface
    {
        private readonly VisualElement _root;
        private readonly Dictionary<string, Letters> _words = new Dictionary<string, Letters>();

        /// <summary>left and top: how far our zero, the corner of the whole canvas, lies outside the safe area of the menu.</summary>
        public ToolkitSurface(VisualElement menu, float left, float top, float width, float height)
        {
            _root = Place(null, "StyleLab", new Box(-left, -top, width, height));
            menu.Add(_root);
        }

        public ILabNode Group(string id, Box box, float pivotX, float pivotY)
        {
            var element = Place(null, id, box);
            element.style.transformOrigin = new TransformOrigin(Length.Percent(pivotX * 100), Length.Percent(pivotY * 100));
            _root.Add(element);
            return new Node(element, box);
        }

        public ILabNode Picture(ILabNode? parent, string id, Box box, Texture2D picture, Color tint, Fit fit)
        {
            var element = Place(parent as Node, id, box);
            element.style.backgroundImage = new StyleBackground(picture);
            element.style.unityBackgroundImageTintColor = tint;
            element.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            element.style.backgroundSize = fit == Fit.Stretch
                ? new BackgroundSize(Length.Percent(100), Length.Percent(100))
                : new BackgroundSize(BackgroundSizeType.Cover);
            element.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            element.style.backgroundPositionY = new BackgroundPosition(fit == Fit.CoverFromBelow ? BackgroundPositionKeyword.Bottom : BackgroundPositionKeyword.Center);
            return Add(parent, element, box);
        }

        public ILabNode Block(ILabNode? parent, string id, Box box, Color color)
        {
            var element = Place(parent as Node, id, box);
            element.style.backgroundColor = color;
            return Add(parent, element, box);
        }

        public ILabNode Word(ILabNode? parent, Element element, Box box, Role role, LabArt art)
        {
            var size = art.Tokens.Size(role.Size);
            var label = new Label(element.Text) { name = element.Id, pickingMode = PickingMode.Ignore, enableRichText = false };
            Lay(label, parent as Node, box);
            var s = label.style;
            s.marginLeft = s.marginTop = s.marginRight = s.marginBottom = 0;
            s.paddingLeft = s.paddingTop = s.paddingRight = s.paddingBottom = 0;
            s.unityFontDefinition = FontDefinition.FromSDFFont(art.MenuLetters(role));
            s.fontSize = size;
            s.color = art.Color(role.Color);
            s.whiteSpace = WhiteSpace.NoWrap;
            s.overflow = Overflow.Visible;
            s.unityTextAlign = role.Align == "left" ? TextAnchor.MiddleLeft : role.Align == "right" ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            var outline = OutlineLook.Width(role.Outline, art.Direction);
            if (outline > 0)
            {
                s.unityTextOutlineWidth = outline;
                s.unityTextOutlineColor = art.Color(OutlineLook.Color(role.Outline));
            }
            var shadow = OutlineLook.Shadow(role.Outline, art.Direction);
            if (shadow > 0)
                s.textShadow = new TextShadow
                {
                    offset = new Vector2(0, shadow),
                    blurRadius = art.Direction == "c" ? 0 : 8,
                    color = art.Direction == "c" ? art.Color(OutlineLook.Color(role.Outline)) : new Color(0, 0, 0, .65f),
                };
            var word = new Letters(element.Text!, box, role, art.Letters(role), size, label);
            s.translate = new Translate(0, word.ToMiddle);
            _words.Add(element.Id, word);
            return Add(parent, label, box);
        }

        public void Touch(string id, Box box, Action down, Action up)
        {
            var element = Place(null, id + "/Touch", box);
            element.pickingMode = PickingMode.Position;
            // The finger is held, so that letting go beside the button still counts as letting go of it.
            element.RegisterCallback<PointerDownEvent>(e =>
            {
                element.CapturePointer(e.pointerId);
                down();
            });
            element.RegisterCallback<PointerUpEvent>(e =>
            {
                element.ReleasePointer(e.pointerId);
                up();
            });
            _root.Add(element);
        }

        public IReadOnlyList<Box> InkOf(string id) => _words[id].Lines();

        public void ShowWords(bool on)
        {
            foreach (var word in _words.Values) word.Label.style.opacity = on ? 1 : 0;
        }

        public void Dispose() => _root.RemoveFromHierarchy();

        private ILabNode Add(ILabNode? parent, VisualElement element, Box box)
        {
            var above = parent as Node;
            (above != null ? above.Element : _root).Add(element);
            return new Node(element, box);
        }

        private static VisualElement Place(Node? parent, string id, Box box)
        {
            var element = new VisualElement { name = id, pickingMode = PickingMode.Ignore };
            Lay(element, parent, box);
            return element;
        }

        private static void Lay(VisualElement element, Node? parent, Box box)
        {
            element.style.position = Position.Absolute;
            element.style.left = box.X - (parent?.Box.X ?? 0);
            element.style.top = box.Y - (parent?.Box.Y ?? 0);
            element.style.width = box.Width;
            element.style.height = box.Height;
        }

        /// <summary>
        /// A word of one line. UI Toolkit does not say where it drew each letter, so this lays the same letters out again with the
        /// glyph metrics of TextMeshPro for the same font file, as the pen of a font engine does.
        /// </summary>
        private sealed class Letters
        {
            private readonly string _text;
            private readonly Box _box;
            private readonly Role _role;
            private readonly TMP_FontAsset _font;
            private readonly float _scale;

            public Letters(string text, Box box, Role role, TMP_FontAsset font, float size, Label label)
            {
                _text = text;
                _box = box;
                _role = role;
                _font = font;
                Label = label;
                _scale = size / font.faceInfo.pointSize * font.faceInfo.scale;
                font.TryAddCharacters(text);
                ToMiddle = Ink.ToMiddle(font.faceInfo.ascentLine, font.faceInfo.descentLine, font.faceInfo.capLine) * _scale;
            }

            public Label Label { get; }
            public float ToMiddle { get; }

            public IReadOnlyList<Box> Lines()
            {
                var letters = _text.Select(c => _font.characterLookupTable[c].glyph).ToArray();
                var width = letters.Sum(g => g.metrics.horizontalAdvance) * _scale;
                var pen = _box.X + (_role.Align == "left" ? 0 : _role.Align == "right" ? _box.Width - width : (_box.Width - width) / 2);
                var baseline = -(_box.Y + _box.Height / 2 + _font.faceInfo.capLine * _scale / 2);
                var glyphs = new List<Glyph>();
                foreach (var g in letters)
                {
                    glyphs.Add(new Glyph(0, pen, baseline, g.metrics.horizontalBearingX, g.metrics.horizontalBearingY, g.metrics.width, g.metrics.height, _scale));
                    pen += g.metrics.horizontalAdvance * _scale;
                }
                return Ink.Lines(glyphs, (x, y) => (x, -y));
            }
        }

        private sealed class Node : ILabNode
        {
            public Node(VisualElement element, Box box)
            {
                Element = element;
                Box = box;
            }

            public VisualElement Element { get; }
            public Box Box { get; }

            public void Pose(float scaleX, float scaleY, float degrees, float moveY)
            {
                Element.style.scale = new Scale(new Vector2(scaleX, scaleY));
                Element.style.rotate = new Rotate(degrees);
                Element.style.translate = new Translate(0, moveY);
            }

            public void Dark(float share)
            {
                // A tint is not handed down to children, so each picture gets it.
                var tint = new Color(1 - share, 1 - share, 1 - share, 1);
                Element.Query<VisualElement>().ForEach(e =>
                {
                    if (e.name != null && !e.name.EndsWith("/Shadow", StringComparison.Ordinal)) e.style.unityBackgroundImageTintColor = tint;
                });
            }

            public void Alpha(float alpha) => Element.style.opacity = alpha;
        }
    }
}
