using System;
using System.Collections.Generic;
using Game.BattleOverlay;
using Game.BattleView;
using Game.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>A cut-in over the field and under every control. It is cut off where the controls begin. No finger ever meets it.</summary>
    internal sealed class CutInPainter : IDisposable
    {
        private const string NameRole = "title", LevelRole = "label";

        private readonly GameObject _holder;
        private readonly RectTransform _field;
        private readonly Image[] _drawn;
        private readonly string[] _tints;
        private readonly Dictionary<string, Color> _colors;
        private readonly TextMeshProUGUI _name, _level;
        private readonly ImpactPictures _pictures;
        private readonly KitArt _art;
        private readonly FightWords _words;
        private readonly string[] _names;
        private (int Unit, ActionSlot Level) _says = (-1, ActionSlot.Basic);

        public CutInPainter(RectTransform over, ImpactPictures pictures, KitArt art, Dictionary<string, Color> colors, FightWords words, Fight fight, Piece[] pieces)
        {
            (_pictures, _art, _colors, _words) = (pictures, art, colors, words);
            _names = new string[fight.Figures.Count];
            for (var i = 0; i < _names.Length; i++) _names[i] = fight.Figures[i].IsEnemy ? "" : words.NameOf(fight.Figures[i].Id);
            var holder = Rect("Impact", over);
            _holder = holder.gameObject;
            (holder.anchorMin, holder.anchorMax, holder.offsetMin, holder.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // A canvas of its own: when it moves, nothing else is put together anew.
            _holder.AddComponent<Canvas>().additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            _field = Rect("Field", holder);
            (_field.anchorMin, _field.anchorMax, _field.pivot) = (new Vector2(0, 1), Vector2.one, new Vector2(.5f, 1));
            _field.gameObject.AddComponent<RectMask2D>();
            _drawn = new Image[pieces.Length];
            _tints = new string[pieces.Length];
            for (var i = 0; i < _drawn.Length; i++)
            {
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
            foreach (var name in _names) art.Width(name, art.Look.Role(NameRole));
            foreach (var level in words.Arts) art.Width(level, art.Look.Role(LevelRole));
        }

        public void Paint(ImpactShow show)
        {
            if (_field.sizeDelta.y != show.CutInBottom) _field.sizeDelta = new Vector2(0, show.CutInBottom);
            var pieces = show.Over;
            for (var i = 0; i < pieces.Length; i++)
            {
                ref var piece = ref pieces[i];
                var drawn = _drawn[i];
                var isThere = piece.Alpha > 0;
                if (drawn.enabled != isThere) drawn.enabled = isThere;
                if (!isThere) continue;
                var sprite = _pictures.Of(piece.Picture);
                if (!ReferenceEquals(drawn.sprite, sprite)) drawn.sprite = sprite;
                if (_tints[i] != piece.Tint) drawn.color = _colors[_tints[i] = piece.Tint];
                drawn.canvasRenderer.SetAlpha(piece.Alpha);
                var its = drawn.rectTransform;
                its.anchoredPosition = new Vector2(piece.X, -piece.Y);
                its.sizeDelta = new Vector2(piece.Width, piece.Height);
                its.localEulerAngles = new Vector3(0, 0, piece.Turn);
            }
            var cutIn = show.CutIn;
            if (cutIn.IsOn && _says != (cutIn.Unit, cutIn.Level))
            {
                _says = (cutIn.Unit, cutIn.Level);
                _name.text = _names[cutIn.Unit];
                _level.text = _words.Arts[cutIn.Level - ActionSlot.Arts];
            }
            Lay(_name, show.Name);
            Lay(_level, show.LevelWord);
        }

        public void Dispose()
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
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
