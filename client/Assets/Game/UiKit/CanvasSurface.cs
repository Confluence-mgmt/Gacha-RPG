using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UiKit
{
    /// <summary>uGUI: the battle.</summary>
    internal sealed class CanvasSurface : IKitSurface
    {
        private readonly KitArt _art;
        private readonly RectTransform _root;
        private readonly Dictionary<string, Node> _nodes = new Dictionary<string, Node>();
        private readonly Dictionary<string, List<TextMeshProUGUI>> _words = new Dictionary<string, List<TextMeshProUGUI>>();
        private readonly List<GameObject> _hands = new List<GameObject>();
        private Image? _grip;
        private RectTransform? _list;
        private Box _window;
        private bool _wordsShown = true;
        private float _listTop;

        /// <summary>safe: where the game may put things. all: the whole canvas, whose top left is our zero.</summary>
        public CanvasSurface(RectTransform safe, RectTransform all, KitArt art)
        {
            _art = art;
            _root = Rect("UiKit", safe);
            _root.anchorMin = _root.anchorMax = new Vector2(.5f, .5f);
            _root.pivot = new Vector2(0, 1);
            _root.sizeDelta = all.rect.size;
            _root.position = all.TransformPoint(new Vector3(all.rect.xMin, all.rect.yMax));
        }

        public float ListAt
        {
            get => _list == null ? 0 : _list.anchoredPosition.y - _listTop;
            set
            {
                if (_list != null) _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, _listTop + value);
            }
        }

        public void List(Box window, float height)
        {
            _window = window;
            var view = Rect("List", _root);
            Lay(view, window, default, 0, 1);
            view.gameObject.AddComponent<RectMask2D>();
            // Something to grab between the rows.
            _grip = view.gameObject.AddComponent<Image>();
            _grip.color = UnityEngine.Color.clear;
            _list = Rect("Rows", view);
            Lay(_list, new Box(window.X, window.Y, window.Width, height), window, 0, 1);
            _listTop = _list.anchoredPosition.y;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = _list;
            scroll.horizontal = false;
        }

        public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList)
        {
            if (!_nodes.TryGetValue(part, out var node))
            {
                var parent = inList ? _list! : _root;
                var holder = Rect(part, parent);
                Lay(holder, box, inList ? _window : default, .5f, .5f);
                _nodes.Add(part, node = new Node(holder, box, inList));
            }
            foreach (var old in node.Pieces) _words.Remove(old.Id);
            node.Clear();
            node.Drawn.Clear();
            var drawing = Rect("Pieces", node.Holder);
            Lay(drawing, box, box, .5f, .5f);
            drawing.SetAsFirstSibling();
            node.Drawing = drawing.gameObject;
            node.Pieces = pieces;
            foreach (var p in pieces)
            {
                if (p.Kind == PieceKind.Word) Word(p, drawing, box);
                else node.Drawn[p.Id] = Picture(p, drawing, box);
            }
            node.Graphics = drawing.GetComponentsInChildren<Graphic>(true);
            if (!_wordsShown) ShowWords(false);
        }

        public void Move(string part, Box box)
        {
            var node = _nodes[part];
            var way = new Vector2(box.X - node.Box.X, node.Box.Y - box.Y);
            node.Box = box;
            node.At += way;
            node.Holder.anchoredPosition += way;
        }

        public void Alter(string part, Piece piece)
        {
            var node = _nodes[part];
            if (piece.Kind == PieceKind.Word)
            {
                var word = _words[piece.Id][0];
                Lay(word.rectTransform, piece.Box, node.Box, .5f, .5f);
                word.text = piece.Text;
                word.fontSize = _art.Look.Role(piece).Size;
                return;
            }
            var graphic = node.Drawn[piece.Id];
            Lay(graphic.rectTransform, piece.Box, node.Box, .5f, .5f);
            Turn(graphic.rectTransform, piece);
            if (!(graphic is Image image)) return; // a picture that covers its place only ever keeps it
            if (piece.Kind == PieceKind.Ring)
            {
                image.fillAmount = piece.Share;
                return;
            }
            image.sprite = _art.Picture(piece.Picture);
            image.color = _art.Color(piece.Tint);
            image.type = _art.Look.Slice(piece.Picture) > 0 ? Image.Type.Sliced : Image.Type.Simple;
        }

        public void Touch(string part, Box place, Hand touch)
        {
            var node = _nodes[part];
            var ring = Rect("Ring", node.Holder);
            var light = ring.gameObject.AddComponent<Image>();
            light.sprite = _art.Picture("tap_ring");
            light.color = _art.Color("ready");
            light.raycastTarget = false;
            node.Ring = light;
            light.canvasRenderer.SetAlpha(0);
            var hand = Rect("Touch", node.Holder);
            Lay(hand, place, node.Box, .5f, .5f);
            _hands.Add(hand.gameObject);
            hand.gameObject.AddComponent<Image>().color = UnityEngine.Color.clear;
            var finger = hand.gameObject.AddComponent<Finger>();
            finger.Hand = touch;
            finger.From = node.InList ? _list! : _root;
            if (node.InList)
            {
                finger.Corner = new Vector2(_window.X, _window.Y);
                finger.Scroll = _list!.parent.GetComponent<ScrollRect>();
            }
        }

        /// <summary>No screen of the battle takes the place of another while a finger may be down: only the menus do that (Menu, Layer).</summary>
        public void Hold(string part, IKitSurface before) { }

        public void LetThrough()
        {
            foreach (var hand in _hands)
            {
                hand.SetActive(false); // gone now, although Unity destroys it only at the end of the frame
                UnityEngine.Object.Destroy(hand);
            }
            _hands.Clear();
            if (_grip != null) _grip.raycastTarget = false;
        }

        public void Vanish()
        {
            foreach (var node in _nodes.Values)
            {
                foreach (var g in node.Graphics) g.canvasRenderer.SetAlpha(0);
                if (node.Ring != null) node.Ring.canvasRenderer.SetAlpha(0);
            }
        }

        public void Light(string part, Box place) => Lay(_nodes[part].Ring!.rectTransform, place, _nodes[part].Box, .5f, .5f);

        public void Pose(string part, Pose pose)
        {
            var node = _nodes[part];
            node.Holder.localScale = new Vector3(pose.Scale, pose.Scale, 1);
            node.Holder.anchoredPosition = node.At + new Vector2(pose.Side, -pose.Move);
            node.Alpha.alpha = pose.Alpha;
            var light = 1 - pose.Dark;
            foreach (var g in node.Graphics)
                g.canvasRenderer.SetColor(new Color(light, light, light, g is TextMeshProUGUI && !_wordsShown ? 0 : 1));
            if (node.Ring == null) return;
            node.Ring.canvasRenderer.SetAlpha(pose.RingAlpha);
            var way = .55f + .45f * pose.RingWay;
            node.Ring.rectTransform.localScale = new Vector3(way, way, 1);
        }

        public IReadOnlyList<Box> InkOf(Piece piece) => _words[piece.Id].SelectMany(InkOfLine).ToArray();

        public void ShowWords(bool on)
        {
            _wordsShown = on;
            foreach (var word in _words.Values.SelectMany(w => w)) word.canvasRenderer.SetAlpha(on ? 1 : 0);
        }

        public void Dispose()
        {
            if (_root == null) return; // the scene took it along
            _root.gameObject.SetActive(false); // gone now: Unity destroys it only at the end of the frame, or of the next one when this one is asked from OnDestroy
            UnityEngine.Object.Destroy(_root.gameObject);
        }

        private Graphic Picture(Piece p, RectTransform parent, Box from)
        {
            var rect = Rect(p.Id, parent);
            Lay(rect, p.Box, from, .5f, .5f);
            Turn(rect, p);
            if (p.Cover)
            {
                var raw = rect.gameObject.AddComponent<RawImage>();
                raw.texture = _art.Picture(p.Picture).texture;
                raw.color = _art.Color(p.Tint);
                raw.raycastTarget = false;
                raw.uvRect = Part(raw.texture.width, raw.texture.height, p.Box);
                return raw;
            }
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _art.Picture(p.Picture);
            image.color = _art.Color(p.Tint);
            image.raycastTarget = false;
            if (p.Kind == PieceKind.Ring)
            {
                image.type = Image.Type.Filled;
                image.fillMethod = Image.FillMethod.Radial360;
                image.fillOrigin = (int)Image.Origin360.Top;
                image.fillClockwise = true;
                image.fillAmount = p.Share;
            }
            else if (_art.Look.Slice(p.Picture) > 0) image.type = Image.Type.Sliced;
            return image;
        }

        private void Word(Piece p, RectTransform parent, Box from)
        {
            var words = new List<TextMeshProUGUI>();
            foreach (var (line, box) in _art.Lines(p))
            {
                var rect = Rect(p.Id, parent);
                Lay(rect, box, from, .5f, .5f);
                var holder = rect.gameObject;
                // Off while it is set up: a TextMeshPro that wakes up without a font looks for a default one, and there is none.
                holder.SetActive(false);
                var text = holder.AddComponent<TextMeshProUGUI>();
                _art.Dress(text, p.Role, p.WordColor, p.Bare);
                text.fontSize = _art.Look.Role(p).Size;
                text.fontStyle = _art.Look.Role(p).Slant ? FontStyles.Italic : FontStyles.Normal; // a name in the letters of a number stands
                text.alignment = p.Align == "left" ? TextAlignmentOptions.CaplineLeft : p.Align == "right" ? TextAlignmentOptions.CaplineRight : TextAlignmentOptions.Capline;
                text.text = line;
                holder.SetActive(true);
                words.Add(text);
            }
            _words.Add(p.Id, words);
        }

        private IEnumerable<Box> InkOfLine(TextMeshProUGUI text)
        {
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

        /// <summary>The part of a picture that has the shape of its place, in shares of it, from the middle.</summary>
        private static Rect Part(float width, float height, Box box)
        {
            var wide = Math.Min(1f, box.Width / box.Height / (width / height));
            var high = Math.Min(1f, box.Height / box.Width / (height / width));
            return new Rect((1 - wide) / 2, (1 - high) / 2, wide, high);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Unity's z turns the other way round.</summary>
        private static void Turn(RectTransform rect, Piece p) => rect.localRotation = Quaternion.Euler(0, 0, -p.Turn);

        /// <summary>Puts a rectangle where the box is, inside a parent whose box is "from". The pivot is a share from the bottom left.</summary>
        private static void Lay(RectTransform rect, Box box, Box from, float pivotX, float pivotY)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(pivotX, pivotY);
            rect.sizeDelta = new Vector2(box.Width, box.Height);
            rect.anchoredPosition = new Vector2(box.X - from.X + pivotX * box.Width, -(box.Y - from.Y + (1 - pivotY) * box.Height));
        }

        private sealed class Node
        {
            public Node(RectTransform holder, Box box, bool inList)
            {
                Holder = holder;
                Box = box;
                InList = inList;
                At = holder.anchoredPosition;
                Alpha = holder.gameObject.AddComponent<CanvasGroup>();
            }

            public RectTransform Holder { get; }
            public Box Box { get; set; }
            public bool InList { get; }
            public Vector2 At { get; set; }
            public Dictionary<string, Graphic> Drawn { get; } = new Dictionary<string, Graphic>();
            public CanvasGroup Alpha { get; }
            public Image? Ring { get; set; }
            public GameObject? Drawing { get; set; }
            public IReadOnlyList<Piece> Pieces { get; set; } = Array.Empty<Piece>();
            public Graphic[] Graphics { get; set; } = Array.Empty<Graphic>();

            public void Clear()
            {
                if (Drawing == null) return;
                Drawing.SetActive(false); // gone now, although Unity destroys it only at the end of the frame
                UnityEngine.Object.Destroy(Drawing);
            }
        }

        private sealed class Finger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            /// <summary>The list has taken this finger over.</summary>
            private bool _scrolls;

            public Hand Hand { get; set; } = null!;

            /// <summary>The top left corner of this rectangle is Corner on the canvas. In a list it moves with the list.</summary>
            public RectTransform From { get; set; } = null!;
            public Vector2 Corner { get; set; }
            public ScrollRect? Scroll { get; set; }

            public void OnPointerDown(PointerEventData data)
            {
                var at = At(data);
                Hand.Down(at.x, at.y);
            }

            public void OnPointerUp(PointerEventData data) =>
                Hand.Up(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, data.position, data.pressEventCamera));

            public void OnInitializePotentialDrag(PointerEventData data)
            {
                _scrolls = false;
                if (Scroll != null) Scroll.OnInitializePotentialDrag(data);
            }

            public void OnBeginDrag(PointerEventData data) => OnDrag(data);

            public void OnDrag(PointerEventData data)
            {
                if (_scrolls)
                {
                    Scroll!.OnDrag(data);
                    return;
                }
                var at = At(data);
                if (Hand.Move(at.x, at.y) || Scroll == null) return;
                _scrolls = true;
                Scroll.OnBeginDrag(data);
            }

            public void OnEndDrag(PointerEventData data)
            {
                if (_scrolls) Scroll!.OnEndDrag(data);
                _scrolls = false;
            }

            private void OnApplicationPause(bool pause)
            {
                if (pause) Hand.Cancel();
            }

            private Vector2 At(PointerEventData data)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(From, data.position, data.pressEventCamera, out var at);
                return new Vector2(Corner.x + at.x, Corner.y - at.y);
            }
        }
    }
}
