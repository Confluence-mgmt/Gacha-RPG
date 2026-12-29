using System.Collections.Generic;
using Game.UiKit;
using UnityEngine;

namespace Game.BattleView
{
    /// <summary>One enemy in his own drawings, under the holder of BattleStage. Which one and where: Logic/Enemies.</summary>
    internal sealed class EnemyLook : IFigureLook
    {
        private static readonly Color Down = KitArt.OfASheet(0x9E99B3, 1), Usual = KitArt.OfASheet(0xFFFFFF, 1);

        private readonly Fight _fight;
        private readonly Figure _figure;
        private readonly EnemyBody _kind;
        private readonly Sprite[] _drawings;
        private readonly SpriteRenderer _body;

        private EnemyLook(Fight fight, Figure figure, EnemyBody kind, Sprite[] drawings, PlainPictures pictures, Transform holder, Material pixels)
        {
            (_fight, _figure, _kind, _drawings) = (fight, figure, kind, drawings);
            _body = pictures.Put("Enemy", holder, drawings[0], 0);
            _body.sharedMaterial = pixels;
        }

        /// <summary>Null: he is none of the bodies we have, or his picture is missing. Then he gets a stand-in.</summary>
        public static IFigureLook? Make(Fight fight, Figure figure, bool hasCaptain, PlainPictures pictures, Transform holder, Material pixels)
        {
            if (!figure.IsEnemy || EnemyFigures.BodyOf(figure.Id) is not { } kind) return null;
            if (kind == EnemyBody.Knight && hasCaptain) kind = EnemyBody.Captain;
            var drawings = EnemyFigures.PictureOf(kind, figure.Unit.Config.Element) is { } name ? pictures.Enemy(name) : null;
            return drawings == null ? null : new EnemyLook(fight, figure, kind, drawings, pictures, holder, pixels);
        }

        public void Show(in FigureShot shot)
        {
            var (pose, forward, up) = EnemyMoves.Of(_fight, _figure, _kind, shot.Pose, shot.Ticks);
            _body.sprite = _drawings[(int)pose];
            // The holder turns whoever fights to the right, for heroes look to the left in their pictures. An enemy is drawn looking to the right, so that his light comes from the same side as theirs.
            _body.transform.localPosition = new Vector3(-forward, up, 0) / PlainPictures.PixelsPerUnit;
            _body.transform.localScale = new Vector3(-1, 1, 1);
            var color = pose == EnemyPose.Down ? Down : Usual;
            color.a = shot.Opacity;
            _body.color = color;
            _body.sortingOrder = shot.Order;
        }
    }
}
