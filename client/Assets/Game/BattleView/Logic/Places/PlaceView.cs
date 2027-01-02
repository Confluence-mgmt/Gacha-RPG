using System;
using Game.UiKit;

namespace Game.BattleView
{
    /// <summary>Where the layers of a place lie, in units of the canvas, x from the left and y from the top. The sizes are those of Paint~/places.py: change both.</summary>
    public static class PlaceView
    {
        /// <summary>The ground begins so far above the feet of the last row.</summary>
        public const float BehindTheLastRow = 70;

        /// <summary>
        /// So far the place goes on beyond the field: a shake moves it, and the camera of an ability may look beside the field. The numbers of PR 274 (FieldLayout.GoesOnAbove, GoesOnBeside,
        /// GoesOnBelow). There each picture goes on as its own mirror image.
        /// </summary>
        public const float Above = 560, Beside = 900, Below = 90;

        /// <summary>Rows of the far picture above the ground, and rows of the middle one that go on under it: so no gap opens when they move against each other.</summary>
        public const float FarHorizon = 787, MiddleFoot = 40, FarFoot = 120;

        /// <summary>How dark the shadow under a figure is. On painted ground a weak one is lost, and whoever has none seems to float.</summary>
        public const float Shadow = .62f;

        /// <summary>The shadow under a figure lies around its feet: how wide and high it is, and how dark. 0: there is none, for he is not there or draws his own.</summary>
        public static (float Wide, float High, float Dark) ShadowOf(in FigurePlace place, float opacity, bool hasOwn) => (place.Width * 1.1f, place.Width * .3f, hasOwn ? 0 : Shadow * opacity);

        /// <summary>No mirror image comes into sight while the camera rests or only shakes a little.</summary>
        private const float Edge = 40;

        public static (int Wide, int High) SizeOf(PlaceLayer layer) => layer switch
        {
            PlaceLayer.Far => (1180, 1573),
            PlaceLayer.Middle => (1080, 700),
            _ => (1458, 775),
        };

        public static float HorizonOf(FieldLayout field) => Math.Min(field.BandTop - BehindTheLastRow, field.BandBottom - (Highest * Math.Min(1, field.FieldHeight / HighEnough)) - Further);

        /// <summary>On a glass with more room the heroes stand further apart than the rows of the sim (Impact, Casting), and the ground begins behind the last of them there too: nobody has his feet before the sky. 90 would do for that; with 180 they keep their places also when the camera is near, and less of a tall glass is sky.</summary>
        public const float Highest = 590, HighEnough = 1285, Further = 180;

        /// <summary>The picture itself: in the middle, never narrower than the glass.</summary>
        public static Box PictureOf(PlaceLayer layer, FieldLayout field)
        {
            var (wide, high) = SizeOf(layer);
            var horizon = HorizonOf(field);
            var scale = Math.Max(1, (field.Width + Edge) / wide);
            if (layer == PlaceLayer.Ground) scale = Math.Max(scale, (field.FieldHeight + Below - horizon) / high); // to the foot of the field
            var above = layer switch { PlaceLayer.Far => FarHorizon, PlaceLayer.Middle => high - MiddleFoot, _ => 0 };
            return new Box((field.Width - (wide * scale)) / 2, horizon - (above * scale), wide * scale, high * scale);
        }

        /// <summary>All that is drawn, with the mirror images beside the picture, and above the far one.</summary>
        public static Box CoverOf(PlaceLayer layer, FieldLayout field)
        {
            var picture = PictureOf(layer, field);
            var (top, bottom) = layer == PlaceLayer.Far ? (-Above, HorizonOf(field) + FarFoot) : (picture.Y, picture.Bottom);
            return new Box(-Beside, top, field.Width + (2 * Beside), bottom - top);
        }

        /// <summary>
        /// The camera has moved the field so far on the glass: so much of it this layer does not go along. It nears an end softly, so a wide move of the camera tears nothing
        /// apart, and it is a smooth line through zero, so nothing jumps and what rests lies still.
        /// </summary>
        public static (float X, float Y) StaysBack(PlaceLayer layer, float x, float y) => layer switch
        {
            PlaceLayer.Far => (Back(x, .5f, 48), Back(y, .4f, 16)),
            PlaceLayer.Middle => (Back(x, .25f, 24), Back(y, .2f, 8)),
            _ => (0, 0),
        };

        private static float Back(float way, float share, float most) => -way * share * most / (most + (Math.Abs(way) * share));
    }
}
