using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.StyleLab
{
    /// <summary>uGUI: the battle.</summary>
    internal sealed class CanvasSurface : ILabSurface
    {
        private readonly RectTransform _root;
        private readonly Dictionary<string, TextMeshProUGUI> _words = new Dictionary<string, TextMeshProUGUI>();

        /// <summary>safe: where the game may put things. all: the whole canvas, whose top left is our zero.</summary>
        public CanvasSurface(RectTransform safe, RectTransform all)
        {
            _root = new GameObject("StyleLab", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(safe, false);
            _root.anchorMin = _root.anchorMax = new Vector2(.5f, .5f);
            _root.pivot = new Vector2(0, 1);
            _root.sizeDelta = all.rect.size;
            _root.position = all.TransformPoint(new Vector3(all.rect.xMin, all.rect.yMax));
        }

        public ILabNode Group(string id, Box box, float pivotX, float pivotY) => Place(null, id, box, pivotX, pivotY);

        public ILabNode Picture(ILabNode? parent, string id, Box box, Texture2D picture, Color tint, Fit fit)
        {
            var node = Place(parent, id, box, .5f, .5f);
            var image = node.Rect.gameObject.AddComponent<RawImage>();
            image.texture = picture;
            image.color = tint;
            image.raycastTarget = false;
            if (fit != Fit.Stretch) image.uvRect = Cover(picture.width, picture.height, box, fit == Fit.CoverFromBelow);
            return node;
        }

        public ILabNode Block(ILabNode? parent, string id, Box box, Color color)
        {
            var node = Place(parent, id, box, .5f, .5f);
            var image = node.Rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return node;
        }

        public ILabNode Word(ILabNode? parent, Element element, Box box, Role role, LabArt art)
        {
            var node = Place(parent, element.Id, box, .5f, .5f);
            var holder = node.Rect.gameObject;
            // Off while it is set up: a TextMeshPro that wakes up without a font looks for a default one, and there is none.
            holder.SetActive(false);
            var text = holder.AddComponent<TextMeshProUGUI>();
            text.font = art.Letters(role);
            text.fontSharedMaterial = art.LettersMaterial(role);
            text.fontSize = art.Tokens.Size(role.Size);
            text.color = art.Color(role.Color);
            text.richText = false;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = role.Align == "left" ? TextAlignmentOptions.CaplineLeft
                : role.Align == "right" ? TextAlignmentOptions.CaplineRight : TextAlignmentOptions.Capline;
            text.text = element.Text;
            holder.SetActive(true);
            _words.Add(element.Id, text);
            return node;
        }

        public void Touch(string id, Box box, Action down, Action up)
        {
            var node = Place(null, id + "/Touch", box, .5f, .5f);
            var image = node.Rect.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            var finger = node.Rect.gameObject.AddComponent<Finger>();
            finger.Down = down;
            finger.Up = up;
        }

        public IReadOnlyList<Box> InkOf(string id)
        {
            var text = _words[id];
            text.ForceMeshUpdate();
            var info = text.textInfo;
            var glyphs = info.characterInfo.Take(info.characterCount).Where(c => c.isVisible).Select(c =>
            {
                var m = c.textElement.glyph.metrics;
                return new Glyph(c.lineNumber, c.origin, c.baseLine, m.horizontalBearingX, m.horizontalBearingY, m.width, m.height, c.scale);
            });
            return Ink.Lines(glyphs, (x, y) =>
            {
                var p = _root.InverseTransformPoint(text.rectTransform.TransformPoint(new Vector3(x, y)));
                return (p.x, -p.y);
            });
        }

        public void ShowWords(bool on)
        {
            foreach (var word in _words.Values) word.canvasRenderer.SetAlpha(on ? 1 : 0);
        }

        public void Dispose() => UnityEngine.Object.Destroy(_root.gameObject);

        /// <summary>Only the part of a picture that has the shape of its place, in shares of it, from the bottom left as uGUI counts.</summary>
        private static Rect Cover(float width, float height, Box box, bool fromBelow)
        {
            var wide = Math.Min(1f, box.Width / box.Height / (width / height));
            var high = Math.Min(1f, box.Height / box.Width / (height / width));
            return new Rect((1 - wide) / 2, fromBelow ? 0 : (1 - high) / 2, wide, high);
        }

        private Node Place(ILabNode? parent, string id, Box box, float pivotX, float pivotY)
        {
            var rect = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>();
            var above = parent as Node;
            rect.SetParent(above != null ? above.Rect : _root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(pivotX, 1 - pivotY);
            rect.sizeDelta = new Vector2(box.Width, box.Height);
            var zero = above != null ? new Vector2(above.Box.X, above.Box.Y) : Vector2.zero;
            rect.anchoredPosition = new Vector2(box.X - zero.x + pivotX * box.Width, -(box.Y - zero.y + pivotY * box.Height));
            return new Node(rect, box);
        }

        private sealed class Node : ILabNode
        {
            private readonly Vector2 _at;
            private (Graphic Graphic, Color Color)[]? _colors;
            private CanvasGroup? _alpha;

            public Node(RectTransform rect, Box box)
            {
                Rect = rect;
                Box = box;
                _at = rect.anchoredPosition;
            }

            public RectTransform Rect { get; }
            public Box Box { get; }

            public void Pose(float scaleX, float scaleY, float degrees, float moveY)
            {
                Rect.localScale = new Vector3(scaleX, scaleY, 1);
                Rect.localEulerAngles = new Vector3(0, 0, -degrees);
                Rect.anchoredPosition = _at + new Vector2(0, -moveY);
            }

            public void Dark(float share)
            {
                _colors ??= Rect.GetComponentsInChildren<Graphic>(true).Select(g => (g, g.color)).ToArray();
                foreach (var (graphic, color) in _colors)
                    graphic.color = new Color(color.r * (1 - share), color.g * (1 - share), color.b * (1 - share), color.a);
            }

            public void Alpha(float alpha)
            {
                if (_alpha == null) _alpha = Rect.gameObject.AddComponent<CanvasGroup>();
                _alpha.alpha = alpha;
                _alpha.blocksRaycasts = false;
            }
        }

        private sealed class Finger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action? Down { get; set; }
            public Action? Up { get; set; }

            public void OnPointerDown(PointerEventData data) => Down?.Invoke();
            public void OnPointerUp(PointerEventData data) => Up?.Invoke();
        }
    }
}
