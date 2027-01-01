using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Impact
{
    /// <summary>A cut-in over the field and under every control. It is cut off where the controls begin. No finger ever meets it.</summary>
    internal sealed class CutInPainter : IDisposable
    {
        private const string NameRole = "title", LevelRole = "label";

        private readonly GameObject _holder;
        private readonly RectTransform _field;
        private readonly Image?[] _drawn;
        private readonly RawImage?[] _painted; // in their places of the list, for only these can show a part of a picture
        private readonly Func<ShowcaseLayer, Texture2D?> _paintings;
        private readonly string[] _tints;
        private readonly Dictionary<string, Color> _colors;
        private readonly TextMeshProUGUI _name, _level;
        private readonly ImpactPictures _pictures;
        private readonly KitArt _art;

        /// <param name="paintings">The picture of a layer. Null: it is not there.</param>
        /// <param name="names">All that the band will ever say: these letters are made now.</param>
        /// <param name="levels">The same for the small word.</param>
        /// <param name="pieces">A list of CutInShow, as it is drawn later.</param>
        public CutInPainter(RectTransform over, ImpactPictures pictures, Func<ShowcaseLayer, Texture2D?> paintings, KitArt art, Dictionary<string, Color> colors, IEnumerable<string> names, IEnumerable<string> levels, Piece[] pieces)
        {
            (_pictures, _paintings, _art, _colors) = (pictures, paintings, art, colors);
            var holder = Rect("Impact", over);
            _holder = holder.gameObject;
            (holder.anchorMin, holder.anchorMax, holder.offsetMin, holder.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // A canvas of its own: when it moves, nothing else is put together anew.
            _holder.AddComponent<Canvas>().additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            _field = Rect("Field", holder);
            (_field.anchorMin, _field.anchorMax, _field.pivot) = (new Vector2(0, 1), Vector2.one, new Vector2(.5f, 1));
            _field.gameObject.AddComponent<RectMask2D>();
            (_drawn, _painted) = (new Image?[pieces.Length], new RawImage?[pieces.Length]);
            _tints = new string[pieces.Length];
            for (var i = 0; i < _drawn.Length; i++)
            {
                if (CutInShow.IsPainting(i))
                {
                    var painted = _painted[i] = Corner("Painting " + i).gameObject.AddComponent<RawImage>();
                    painted.raycastTarget = false;
                    painted.enabled = false;
                    _tints[i] = "";
                    continue;
                }
                var drawn = Corner("Impact " + i).gameObject.AddComponent<Image>();
                drawn.sprite = pictures.Of(pieces[i].Picture);
                drawn.raycastTarget = false;
                drawn.enabled = false;
                _drawn[i] = drawn;
                _tints[i] = "";
            }
            _name = Word("Impact name", NameRole);
            _level = Word("Impact level", LevelRole);
            // Letters are drawn into the font when somebody asks for them the first time. Now, and not in the middle of the fight.
            foreach (var name in names) art.Width(name, art.Look.Role(NameRole));
            foreach (var level in levels) art.Width(level, art.Look.Role(LevelRole));
        }

        /// <param name="bottom">Nothing may be seen below this.</param>
        /// <param name="says">What the words are. Null: as before.</param>
        public void Paint(Piece[] pieces, float bottom, WordPlace name, WordPlace levelWord, (string Name, string Level)? says)
        {
            if (_field.sizeDelta.y != bottom) _field.sizeDelta = new Vector2(0, bottom);
            for (var i = 0; i < pieces.Length; i++)
            {
                ref var piece = ref pieces[i];
                if (_painted[i] is { } painted)
                {
                    Paint(painted, piece);
                    continue;
                }
                var drawn = _drawn[i]!;
                var isThere = piece.Alpha > 0;
                if (drawn.enabled != isThere) drawn.enabled = isThere;
                if (!isThere) continue;
                var sprite = _pictures.Of(piece.Picture);
                if (!ReferenceEquals(drawn.sprite, sprite)) drawn.sprite = sprite;
                if (piece.Shade != 0)
                {
                    drawn.color = KitArt.OfASheet(piece.Shade, 1);
                    _tints[i] = "";
                }
                else if (_tints[i] != piece.Tint) drawn.color = _colors[_tints[i] = piece.Tint];
                drawn.canvasRenderer.SetAlpha(piece.Alpha);
                var its = drawn.rectTransform;
                its.anchoredPosition = new Vector2(piece.X, -piece.Y);
                its.sizeDelta = new Vector2(piece.Width, piece.Height);
                its.localEulerAngles = new Vector3(0, 0, piece.Turn);
            }
            if (says is { } words)
            {
                if (_name.text != words.Name) _name.text = words.Name;
                if (_level.text != words.Level) _level.text = words.Level;
            }
            Lay(_name, name);
            Lay(_level, levelWord);
        }

        public void Dispose()
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
        }

        private void Paint(RawImage painted, in Piece piece)
        {
            var part = default((float U, float V, float Wide, float High));
            var box = default(LightBox);
            var texture = piece.Alpha > 0 && piece.Layer != null && piece.Shows(out box, out part) ? _paintings(piece.Layer) : null;
            var isThere = texture != null;
            if (painted.enabled != isThere) painted.enabled = isThere;
            if (!isThere) return;
            if (!ReferenceEquals(painted.texture, texture)) painted.texture = texture;
            painted.color = KitArt.OfASheet(piece.Shade, 1);
            painted.canvasRenderer.SetAlpha(piece.Alpha);
            painted.uvRect = new Rect(part.U, part.V, part.Wide, part.High);
            painted.rectTransform.anchoredPosition = new Vector2((box.Left + box.Right) / 2, -(box.Top + box.Bottom) / 2);
            painted.rectTransform.sizeDelta = new Vector2(box.Right - box.Left, box.Bottom - box.Top);
        }

        private static void Lay(TextMeshProUGUI word, WordPlace place)
        {
            var isThere = place.Alpha > 0;
            if (word.enabled != isThere) word.enabled = isThere;
            if (!isThere) return;
            word.canvasRenderer.SetAlpha(place.Alpha);
            word.rectTransform.anchoredPosition = new Vector2(place.X, -place.Y);
            word.rectTransform.localScale = new Vector3(place.Scale, place.Scale, 1);
        }

        private TextMeshProUGUI Word(string name, string role)
        {
            var rect = Corner(name);
            rect.gameObject.SetActive(false);
            var word = rect.gameObject.AddComponent<TextMeshProUGUI>();
            _art.Dress(word, role);
            word.alignment = TextAlignmentOptions.Capline;
            word.textWrappingMode = TextWrappingModes.NoWrap;
            word.raycastTarget = false;
            word.enabled = false;
            rect.sizeDelta = new Vector2(1000, 110);
            rect.gameObject.SetActive(true);
            return word;
        }

        private RectTransform Corner(string name)
        {
            var rect = Rect(name, _field);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            return rect;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
