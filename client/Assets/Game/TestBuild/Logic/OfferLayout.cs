#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
using Game.Strings;
using Game.UiKit;

namespace Game.TestBuild
{
    /// <summary>At the foot of the start screen, under its box: where the server comes from, the fight that needs none, another address, and which build this is.</summary>
    public static class OfferLayout
    {
        public const string Fight = "test-fight", Server = "test-server", Build = "test-build";

        public static ScreenLayout For(StringTable words, string build) => new ScreenLayout("test-build", new[]
        {
            new Element { Id = "test-note", Part = "text", At = "bottom", Numbers = new float[] { 60, 1940, 960, 100 }, Text = words.Text("test_build.note"), Role = "body", Align = "center", On = true, Held = true },
            new Element { Id = Fight, Part = "second-button", At = "bottom", Numbers = new float[] { 60, 2056, 470, 132 }, Text = words.Text("test_build.fight"), Held = true },
            new Element { Id = Server, Part = "second-button", At = "bottom", Numbers = new float[] { 550, 2056, 470, 132 }, Text = words.Text("test_build.server"), Held = true },
            new Element { Id = Build, Part = "text", At = "bottom", Numbers = new float[] { 30, 2198, 700, 38 }, Text = build, Role = "smallQuiet", Align = "left", Held = true },
        });
    }
}
#endif
