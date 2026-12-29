using UnityEngine;

namespace Game.BattleView
{
    /// <summary>What a figure is to show in this picture.</summary>
    public readonly struct FigureShot
    {
        public FigureShot(Pose pose, float ticks, bool isHelpless, float opacity, int order)
        {
            Pose = pose;
            Ticks = ticks;
            IsHelpless = isHelpless;
            Opacity = opacity;
            Order = order;
        }

        /// <summary>Its name in animation.json: Poses.Name.</summary>
        public Pose Pose { get; }

        /// <summary>Since the pose began, 30 a second. It stands still in a pause and runs twice as fast at 2x.</summary>
        public float Ticks { get; }

        /// <summary>Stunned or Broken.</summary>
        public bool IsHelpless { get; }
        public float Opacity { get; }

        /// <summary>For SpriteRenderer.sortingOrder. The next figure has another one.</summary>
        public int Order { get; }
    }

    /// <summary>The picture of one figure.</summary>
    public interface IFigureLook
    {
        void Show(in FigureShot shot);
    }

    /// <summary>A look that leaves its place on the ground, and so draws its own shadow. Then the stage draws none.</summary>
    public interface IOwnShadow
    {
    }

    /// <summary>
    /// Where the art comes in (T-034). Make puts its sprites under the holder. The holder stands at the feet, is turned to the
    /// right side and has the right size, when a sprite has 100 pixels per unit, its pivot at the feet (Figure.Body) and looks to the
    /// left. The stage gives its sprites the material that keeps every pixel of the art equally large.
    /// </summary>
    public interface IFigureLooks
    {
        /// <summary>Null: there are no pictures of this one. Then it gets a plain shape.</summary>
        IFigureLook? Make(Figure figure, Transform holder);
    }

    public static class BattleLooks
    {
        /// <summary>Set it in the Register method of a feature.</summary>
        public static IFigureLooks? Art { get; set; }

        /// <summary>Asked after Art, for whoever has no pictures there: the heroes that move by code until their own drawings come (FramePlayer/Fight). Without Art nobody is asked.</summary>
        public static IFigureLooks? Second { get; set; }
    }
}
