using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.UiKit;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>Sparks, light and dark in the field, among the figures, and the field that shakes. One sprite for each piece, made once.</summary>
    internal sealed class FieldPainter : IDisposable
    {
        private const float PixelsPerUnit = 100;
        // Between those of BattleStage: the place is at -10, shadows at 0, figures from 10, the way to the next battle from 20,000.
        private const int Behind = -5, Floor = 2, Hits = 15_000, Light = 19_000, Lights = 2;

        private readonly Transform _root;
        private readonly GameObject _holder;
        private readonly SpriteRenderer[] _drawn;
        private readonly string[] _tints;
        private readonly ImpactPictures _pictures;
        private readonly Dictionary<string, Color> _colors; // KitArt.Color makes a string each time

        public FieldPainter(Transform root, ImpactPictures pictures, Dictionary<string, Color> colors, Piece[] pieces)
        {
            (_root, _pictures, _colors) = (root, pictures, colors);
            _holder = new GameObject("Impact");
            _holder.transform.SetParent(root, false);
            _drawn = new SpriteRenderer[pieces.Length];
            _tints = new string[pieces.Length];
            for (var i = 0; i < _drawn.Length; i++)
            {
                var made = new GameObject("Impact " + i);
                made.transform.SetParent(_holder.transform, false);
                var drawn = made.AddComponent<SpriteRenderer>();
                drawn.sharedMaterial = pictures.Material;
                drawn.sprite = pictures.Of(pieces[i].Picture);
                drawn.sortingOrder = i < ImpactShow.BehindTheFigures ? Behind : i < ImpactShow.UnderTheFigures ? Floor : i < _drawn.Length - Lights ? Hits : Light;
                drawn.enabled = false;
                _drawn[i] = drawn;
                _tints[i] = "";
            }
        }

        public void Paint(ImpactShow show, FieldLayout layout)
        {
            var focus = At(show.FocusX, show.FocusY, layout);
            var zoom = show.Zoom;
            _root.localScale = new Vector3(zoom, zoom, 1);
            _root.localPosition = (new Vector3(show.ShakeX, -show.ShakeY, 0) / PixelsPerUnit) - (focus * (zoom - 1));

            var pieces = show.Field;
            for (var i = 0; i < pieces.Length; i++)
            {
                ref var piece = ref pieces[i];
                var drawn = _drawn[i];
                var isThere = piece.Alpha > 0;
                if (drawn.enabled != isThere) drawn.enabled = isThere;
                if (!isThere) continue;
                var sprite = _pictures.Of(piece.Picture);
                if (!ReferenceEquals(drawn.sprite, sprite)) drawn.sprite = sprite;
                var its = drawn.transform;
                its.localPosition = At(piece.X, piece.Y, layout);
                its.localEulerAngles = new Vector3(0, 0, piece.Turn);
                var (width, height) = Painter.SizeOf(piece.Picture);
                its.localScale = new Vector3(piece.Width / PixelsPerUnit, piece.Height / PixelsPerUnit * width / height, 1);
                var color = drawn.color;
                if (piece.Shade != 0)
                {
                    color = new Color(FilmColor.PartOf(piece.Shade, 0), FilmColor.PartOf(piece.Shade, 1), FilmColor.PartOf(piece.Shade, 2));
                    _tints[i] = "";
                }
                else if (_tints[i] != piece.Tint) color = _colors[_tints[i] = piece.Tint];
                color.a = piece.Alpha;
                drawn.color = color;
            }
        }

        public void Dispose()
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            if (_root == null) return;
            // Nobody else puts the field back.
            _root.localPosition = Vector3.zero;
            _root.localScale = Vector3.one;
        }

        private static Vector3 At(float x, float y, FieldLayout layout) => new Vector3(x - (layout.Width / 2), (layout.Height / 2) - y, 0) / PixelsPerUnit;
    }
}
