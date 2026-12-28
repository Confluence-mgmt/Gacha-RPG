#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
using Game.Strings;
using Game.UiKit;

namespace Game.TestBuild
{
    /// <summary>At the foot of the start screen, under its box: why there is no server, the fight, and which build this is.</summary>
    public static class OfferLayout
    {
        public const string Fight = "test-fight", Build = "test-build";

        public static ScreenLayout For(StringTable words, string build) => new ScreenLayout("test-build", new[]
        {
            new Element { Id = "test-note", Part = "text", At = "bottom", Numbers = new float[] { 60, 1940, 960, 100 }, Text = words.Text("test_build.note"), Role = "body", Align = "center", On = true, Held = true },
            new Element { Id = Fight, Part = "main-button", At = "bottom", Numbers = new float[] { 150, 2056, 780, 132 }, Text = words.Text("test_build.fight"), Held = true },
            new Element { Id = Build, Part = "text", At = "bottom", Numbers = new float[] { 30, 2198, 700, 38 }, Text = build, Role = "smallQuiet", Align = "left", Held = true },
        });
    }
}
#endif
