using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Comfort;
using UnityEngine;

namespace Game.Motion
{
    /// <summary>The enemies of a fight who have drawings, and how they stand. MotionLooks asks it.</summary>
    internal sealed class EnemyLooks
    {
        private readonly Dictionary<string, EnemyPictures?> _pictures = new Dictionary<string, EnemyPictures?>(StringComparer.Ordinal);
        private EnemyShow? _show;
        private BattleScreen? _screen;

        /// <summary>Null: he has none and stays a plain shape.</summary>
        public EnemyPictures? Of(string enemy)
        {
            if (_pictures.TryGetValue(enemy, out var pictures)) return pictures;
            try { pictures = EnemyPictures.Load(enemy); }
            catch (Exception e) { Debug.LogException(e); } // he stays a plain shape
            _pictures.Add(enemy, pictures);
            return pictures;
        }

        public EnemyParts? PartsOf(string enemy) => _pictures.TryGetValue(enemy, out var known) ? known?.Parts : null;

        public void Follow(EnemyShow show, BattleScreen screen) => (_show, _screen) = (show, screen);

        /// <summary>Null: the fight is not there yet, and he stands.</summary>
        public EnemyShot? ShotOf(int figure)
        {
            if (_show == null || _screen == null || _screen.Layout is not { } layout) return null;
            (_show.ReducedFlashes, _show.ReducedShake) = (GameComfort.Settings.ReducedFlashes, GameComfort.Settings.ReducedShake);
            _show.Fit(layout);
            return _show.Of(figure);
        }

        /// <summary>The scene goes.</summary>
        public void Free()
        {
            foreach (var one in _pictures.Values) one?.Free();
            _pictures.Clear();
            (_show, _screen) = (null, null);
        }
    }

    /// <summary>One enemy: his body and his shadow, under the holder that BattleStage puts at his place in the fight.</summary>
    internal sealed class EnemyLook : IFigureLook, IOwnShadow
    {
        /// <summary>Of the shadows in BattleStage: over the ground, under every figure.</summary>
        private const int UnderAll = 0;

        private readonly EnemyLooks _looks;
        private readonly EnemyPictures _pictures;
        private readonly Figure _figure;
        private readonly Transform _holder;
        private readonly Material _plain;
        private readonly SpriteRenderer _body, _shadow;
        private readonly float _shadowWide, _shadowHigh;
        private bool _isDressed;

        public EnemyLook(EnemyLooks looks, EnemyPictures pictures, Figure figure, Transform holder, Material plain, Sprite shadow)
        {
            (_looks, _pictures, _figure, _holder, _plain) = (looks, pictures, figure, holder, plain);
            var size = pictures.Parts.Of(EnemyDrawing.Stand).WholeWidth * pictures.Parts.Pixel / EnemyShot.ShadowFor;
            (_shadowWide, _shadowHigh) = (EnemyShot.ShadowWide * size, EnemyShot.ShadowHigh * size);
            _shadow = Put("Shadow");
            _shadow.sprite = shadow;
            _body = Put("Body"); // last: Impact lays its dark and its rim over the last sprite under the holder (StruckPainter, T-161)
        }

        public void Show(in FigureShot shot)
        {
            Dress();
            var place = _looks.ShotOf(_figure.Unit.Index) ?? new EnemyShot(EnemyDrawing.Stand, 0, 0, 0, 1, 1, 0, 0);
            float across = _holder.localScale.x, up = _holder.localScale.y;
            var (wide, high, turn) = place.Under(across < 0);
            var size = _pictures.Parts.Pixel / up;
            _body.sprite = _pictures.Of(place.Drawing);
            _body.transform.localPosition = new Vector3(place.X / (across * 100), (place.Up - place.Lower) / (up * 100), -_figure.Unit.Index * .01f);
            _body.transform.localScale = new Vector3(wide * size, high * size, 1);
            _body.transform.localEulerAngles = new Vector3(0, 0, turn);
            // A color of a renderer is written as in a picture, so this is the film's own share.
            var light = _body.color;
            (light.r, light.g, light.b, light.a) = (1 - place.Dark, 1 - place.Dark, 1 - place.Dark, shot.Opacity);
            _body.color = light;
            _body.sortingOrder = shot.Order;

            _shadow.transform.localPosition = new Vector3(place.X / (across * 100), -place.Lower / (up * 100), 0);
            _shadow.transform.localScale = new Vector3(_shadowWide, _shadowHigh, 1) / (up * 100);
            var under = _shadow.color; // its picture is black already
            under.a = BodyLight.Shadow(EnemyShot.ShadowStrong) * shot.Opacity;
            _shadow.color = under;
            _shadow.sortingOrder = UnderAll;
        }

        /// <summary>BattleStage gives everything under the holder the material of the pixel figures, after it was made. He is painted, not made of pixels.</summary>
        private void Dress()
        {
            if (_isDressed) return;
            _isDressed = true;
            _body.sharedMaterial = _shadow.sharedMaterial = _plain;
        }

        private SpriteRenderer Put(string name)
        {
            var made = new GameObject(name);
            made.transform.SetParent(_holder, false);
            return made.AddComponent<SpriteRenderer>();
        }
    }
}
