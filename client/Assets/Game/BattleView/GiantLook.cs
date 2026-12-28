using Game.UiKit;
using UnityEngine;

namespace Game.BattleView
{
    /// <summary>The painted giant under the holder of a boss. How he moves: Logic/Places/PaintedGiant.</summary>
    internal sealed class GiantLook : IFigureLook
    {
        /// <summary>Of the shadows in BattleStage: over the ground, under every figure.</summary>
        private const int UnderAll = 0;

        private readonly SpriteRenderer[] _feet = new SpriteRenderer[PaintedGiant.Feet.Length];
        private readonly SpriteRenderer _body;

        private GiantLook(PlainPictures pictures, Texture2D texture, Transform holder)
        {
            for (var i = 0; i < _feet.Length; i++) _feet[i] = pictures.Put("Foot", holder, pictures.Dot, UnderAll);
            _body = pictures.Put("Giant", holder, pictures.Giant(texture), 0); // last: Impact lays its dark and its rim over the last sprite under the holder
        }

        /// <summary>Null: this one is no boss, or the picture is missing. Then he gets the plain shape.</summary>
        public static IFigureLook? Make(Figure figure, PlainPictures pictures, Transform holder)
        {
            if (!PaintedGiant.StandsFor(figure)) return null;
            var texture = Resources.Load<Texture2D>(PaintedGiant.Picture);
            return texture == null ? null : new GiantLook(pictures, texture, holder);
        }

        public void Show(in FigureShot shot)
        {
            var move = PaintedGiant.MoveOf(shot.Pose, shot.Ticks, shot.IsHelpless);
            // The holder makes everything ArtPixel times as large and turns him: forward is to the left in it, and he is painted looking to the right.
            const float unit = 1 / (FieldLayout.ArtPixel * PlainPictures.PixelsPerUnit), size = PaintedGiant.Wide / PaintedGiant.PictureWide / FieldLayout.ArtPixel;
            _body.transform.localPosition = new Vector3(-move.Forward, move.Up, 0) * unit;
            _body.transform.localEulerAngles = new Vector3(0, 0, move.Lean);
            _body.transform.localScale = new Vector3(-size * move.Wide, size * move.High, 1);
            _body.color = KitArt.OfASheet((int)(move.Light * 255) * 0x010101, shot.Opacity);
            _body.sortingOrder = shot.Order;
            for (var i = 0; i < _feet.Length; i++)
            {
                var (right, up, wide) = PaintedGiant.Feet[i];
                _feet[i].transform.localPosition = new Vector3(-(move.Forward + (right * PaintedGiant.Wide)), up * PaintedGiant.Wide, 0) * unit;
                _feet[i].transform.localScale = new Vector3(wide, wide * PaintedGiant.FootFlat, 1) * (PaintedGiant.Wide * unit);
                _feet[i].color = KitArt.OfASheet(0, PaintedGiant.FootShadow * shot.Opacity);
            }
        }
    }
}
