using System.Collections.Generic;

namespace Game.Comfort
{
    /// <summary>How something is drawn: the graphics card makes its program for a shader together with the layout of the corners.</summary>
    public enum WarmUpAs
    {
        /// <summary>By a SpriteRenderer.</summary>
        Sprite,

        /// <summary>By the meshes of EffectPainter.</summary>
        Effects,

        /// <summary>On a canvas, free and in a window that cuts off (RectMask2D): that is another program.</summary>
        Canvas,
    }

    public readonly struct WarmUpItem
    {
        public WarmUpItem(string shader, WarmUpAs drawnAs, bool isUnitys = false, params string[] words) => (Shader, As, IsUnitys, Words) = (shader, drawnAs, isUnitys, words);

        /// <summary>As the code asks for it: under Resources, or for Shader.Find when it is Unity's.</summary>
        public string Shader { get; }
        public WarmUpAs As { get; }
        public bool IsUnitys { get; }

        /// <summary>The words that the material turns on.</summary>
        public IReadOnlyList<string> Words { get; }
    }

    /// <summary>
    /// Everything that a fight draws with, and the large pictures that it would load in its first moment. WarmUp draws and loads them behind the name of the stage.
    /// Whoever brings a shader into a fight adds its line: WarmUpTests.NothingIsMissing is red without it.
    /// </summary>
    public static class WarmUpList
    {
        /// <summary>What TextMeshPro draws the letters of the kit with.</summary>
        public const string Letters = "TextMeshPro/TMP_SDF-Mobile";

        public static IReadOnlyList<WarmUpItem> All { get; } = new[]
        {
            new WarmUpItem("Sprites/Default", WarmUpAs.Sprite, true),
            new WarmUpItem("Figures", WarmUpAs.Sprite),
            new WarmUpItem("MotionBody", WarmUpAs.Sprite),
            new WarmUpItem("Struck", WarmUpAs.Sprite),
            new WarmUpItem("Effects", WarmUpAs.Effects),
            new WarmUpItem("UI/Default", WarmUpAs.Canvas, true),
            new WarmUpItem(Letters, WarmUpAs.Canvas),
            new WarmUpItem(Letters, WarmUpAs.Canvas, false, "OUTLINE_ON", "UNDERLAY_ON"), // KitArt.LettersMaterial: both or none
        };

        /// <summary>Under Resources. Only for a fight with somebody who has a score sheet: else nobody asks for them.</summary>
        public static IReadOnlyList<string> Pictures { get; } = new[]
        {
            "PaintedEffects/fire/painted_0", "PaintedEffects/fire/painted_1", "PaintedEffects/fire/painted_2", "PaintedEffects/fire/painted_3",
        };

        /// <summary>The score sheet of a unit, as MotionPictures asks for it.</summary>
        public static string SheetOf(string unit) => "Motion/" + unit + "/motion";
    }
}
