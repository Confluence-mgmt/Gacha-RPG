using UnityEngine;

namespace Game.BattleView
{
    /// <summary>The painted giant under the holder of a boss. How he moves: Logic/Places/PaintedGiant.</summary>
    internal sealed class GiantLook : IFigureLook
    {
        private readonly SpriteRenderer _body;

        private GiantLook(PlainPictures pictures, Texture2D texture, Transform holder)
        {
            _body = pictures.Put("Giant", holder, pictures.Giant(texture), 0);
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
            _body.color = new Color(move.Light, move.Light, move.Light, shot.Opacity);
            _body.sortingOrder = shot.Order;
        }
    }
}
