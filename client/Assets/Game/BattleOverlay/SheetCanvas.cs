using System;
using System.Collections.Generic;
using System.Linq;
using Game.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.BattleOverlay
{
    /// <summary>
    /// Paints a <see cref="Sheet"/> with uGUI. Every mark gets its picture or word once, and after that only what is new. Nothing is made while
    /// the fight runs, except for a group that comes new: the text of an item.
    /// </summary>
    internal sealed class SheetCanvas : IDisposable
    {
        private readonly KitArt _art;
        private readonly Dictionary<int, RectTransform> _layers = new Dictionary<int, RectTransform>();
        private readonly List<Painted> _groups = new List<Painted>();
        private int _version = -1;

        /// <summary>safe: a child of the canvas. all: the whole canvas, whose top left is our zero.</summary>
        public SheetCanvas(Sheet sheet, RectTransform safe, RectTransform all, KitArt art)
        {
            Sheet = sheet;
            _art = art;
            Root = Rect("Overlay", safe);
            Root.anchorMin = Root.anchorMax = new Vector2(.5f, .5f);
            Root.pivot = new Vector2(0, 1);
            Root.sizeDelta = all.rect.size;
            Root.position = all.TransformPoint(new Vector3(all.rect.xMin, all.rect.yMax));
            Paint();
        }

        public Sheet Sheet { get; }
        public RectTransform Root { get; }

        /// <summary>Once for each picture, after the overlay has said what is new.</summary>
        public void Paint()
        {
            if (_version != Sheet.Version) Sync();
            for (var i = 0; i < _groups.Count; i++) _groups[i].Paint(_art);
        }

        /// <summary>First what draws goes, then what it draws can.</summary>
        public void Dispose()
        {
            if (Root == null) return; // the scene is gone, and took it along
            Root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(Root.gameObject);
        }

        private void Sync()
        {
            _version = Sheet.Version;
            for (var i = _groups.Count - 1; i >= 0; i--)
            {
                if (Sheet.Groups.Contains(_groups[i].Group)) continue;
                _groups[i].Holder.gameObject.SetActive(false); // gone now, although Unity destroys it only at the end of the frame
                UnityEngine.Object.Destroy(_groups[i].Holder.gameObject);
                _groups.RemoveAt(i);
            }
            var known = new HashSet<Group>(_groups.Select(g => g.Group));
            foreach (var group in Sheet.Groups)
                if (!known.Contains(group)) _groups.Add(new Painted(group, Layer(group.Layer), _art));
        }

        /// <summary>A canvas in the canvas: when a number moves, the cards are not put together anew.</summary>
        private RectTransform Layer(int layer)
        {
            if (_layers.TryGetValue(layer, out var rect)) return rect;
            rect = Rect("Layer " + layer, Root);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.AddComponent<Canvas>().additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            return _layers[layer] = rect;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Lay(RectTransform rect, Box box, Box from)
        {
            rect.sizeDelta = new Vector2(box.Width, box.Height);
            rect.anchoredPosition = new Vector2(box.MiddleX - from.X, from.Y - box.MiddleY);
        }

        private static RectTransform Corner(string name, Transform parent)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            return rect;
        }

        private sealed class Painted
        {
            private readonly CanvasGroup _alpha;
            private readonly Vector2 _at;
            private readonly Drawn[] _marks;
            private int _version = -1;
            private float _dark = -1;

            public Painted(Group group, RectTransform layer, KitArt art)
            {
                Group = group;
                Holder = Corner(group.Id, layer);
                Lay(Holder, group.Box, default);
                _at = Holder.anchoredPosition;
                _alpha = Holder.gameObject.AddComponent<CanvasGroup>();
                _alpha.blocksRaycasts = false;
                _marks = group.Marks.Select(m => new Drawn(m, Holder, group.Box, art)).ToArray();
            }

            public Group Group { get; }
            public RectTransform Holder { get; }

            public void Paint(KitArt art)
            {
                if (_version != Group.Version)
                {
                    _version = Group.Version;
                    if (Holder.gameObject.activeSelf != Group.On) Holder.gameObject.SetActive(Group.On);
                    Holder.anchoredPosition = _at + new Vector2(Group.X, -Group.Y);
                    Holder.localScale = new Vector3(Group.Scale, Group.Scale, 1);
                    Holder.localRotation = Quaternion.Euler(0, 0, Group.Turn);
                    _alpha.alpha = Group.Alpha;
                }
                if (!Group.On) return;
                var isDark = _dark != Group.Dark;
                _dark = Group.Dark;
                for (var i = 0; i < _marks.Length; i++) _marks[i].Paint(Group, art, isDark);
            }
        }

        private sealed class Drawn
        {
            private readonly Mark _mark;
            private readonly Image? _image;
            private readonly TextMeshProUGUI[] _words = Array.Empty<TextMeshProUGUI>();
            private readonly RectTransform _rect;
            private int _version = -1, _said = -1;
            private string _picture = "", _tint = "", _wordColor = "";

            public Drawn(Mark mark, RectTransform parent, Box from, KitArt art)
            {
                _mark = mark;
                _tint = mark.Tint;
                _wordColor = mark.WordColor;
                if (mark.Kind == PieceKind.Word)
                {
                    var piece = new Piece(mark.Id, mark.Kind, mark.Box) { Text = mark.Text, Role = mark.Role, Lines = mark.Lines };
                    _words = art.Lines(piece).Select(line => Word(line.Text, line.Box, mark, parent, from, art)).ToArray();
                    _rect = _words[0].rectTransform;
                    if (mark.Lines) _said = mark.Said; // a text of several lines stays as it is
                    return;
                }
                _rect = Corner(mark.Id, parent);
                Lay(_rect, mark.Box, from);
                _image = _rect.gameObject.AddComponent<Image>();
                _image.raycastTarget = false;
                _image.color = art.Color(_tint);
                if (mark.Kind != PieceKind.Ring) return;
                _image.sprite = art.Picture(_picture = mark.Picture);
                _image.type = Image.Type.Filled;
                _image.fillMethod = Image.FillMethod.Radial360;
                _image.fillOrigin = (int)Image.Origin360.Top;
                _image.fillClockwise = true;
            }

            public void Paint(Group group, KitArt art, bool isDark)
            {
                if (_image == null && _said != _mark.Said) // a picture has no words
                {
                    _said = _mark.Said;
                    if (_mark.Count > 0) _words[0].SetCharArray(_mark.Letters, 0, _mark.Count);
                    else _words[0].text = "";
                    _words[0].maxVisibleCharacters = _mark.Seen;
                }
                if (_version == _mark.Version && !isDark) return;
                _version = _mark.Version;
                if (_rect.gameObject.activeSelf != _mark.On)
                    for (var i = 0; i < Math.Max(1, _words.Length); i++) (_image != null ? _rect : _words[i].rectTransform).gameObject.SetActive(_mark.On);
                if (!_mark.On) return;
                var light = 1 - group.Dark;
                if (_image != null)
                {
                    Lay(_rect, _mark.Box, group.Box);
                    if (_picture != _mark.Picture)
                    {
                        _picture = _mark.Picture;
                        _image.sprite = art.Picture(_picture);
                        _image.type = art.Look.Slice(_picture) > 0 ? Image.Type.Sliced : Image.Type.Simple;
                    }
                    if (_tint != _mark.Tint) _image.color = art.Color(_tint = _mark.Tint);
                    if (_mark.Kind == PieceKind.Ring) _image.fillAmount = _mark.Share;
                    _image.canvasRenderer.SetColor(Light(light, _mark.Alpha));
                    return;
                }
                if (!_mark.Lines) Lay(_rect, _mark.Box, group.Box);
                foreach (var word in _words)
                {
                    if (_wordColor != _mark.WordColor) word.color = art.Color(_mark.WordColor == "" ? art.Look.Role(_mark.Role).Color : _mark.WordColor);
                    word.canvasRenderer.SetColor(Light(light, _mark.Alpha));
                }
                _wordColor = _mark.WordColor;
            }

            /// <summary>Not a color of its own: how much of the painted one comes through.</summary>
            private static Color Light(float light, float alpha)
            {
                var through = Color.clear;
                through.r = through.g = through.b = light;
                through.a = alpha;
                return through;
            }

            private static TextMeshProUGUI Word(string text, Box box, Mark mark, RectTransform parent, Box from, KitArt art)
            {
                var rect = Corner(mark.Id, parent);
                Lay(rect, box, from);
                rect.gameObject.SetActive(false);
                var word = rect.gameObject.AddComponent<TextMeshProUGUI>();
                art.Dress(word, mark.Role, mark.WordColor);
                word.alignment = mark.Align == "left" ? TextAlignmentOptions.CaplineLeft : mark.Align == "right" ? TextAlignmentOptions.CaplineRight : TextAlignmentOptions.Capline;
                word.text = text;
                rect.gameObject.SetActive(true);
                return word;
            }
        }
    }
}
