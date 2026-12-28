#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
using Game.BuildInfo;
using Game.MenuPages;
using Game.Net;
using Game.Strings;
using Game.UiKit;

namespace Game.TestBuild
{
    /// <summary>Over the start screen: where the server is. Nobody can know for sure under which address BlueStacks reaches its computer, and a phone cannot know it at all.</summary>
    public sealed class ServerPage
    {
        public const string Typed = "test-typed", Emulator = "test-emulator", Go = "test-go", Back = "test-back";

        private const int Longest = 32;

        private readonly StringTable _words;
        private readonly Field _field = new Field(Longest, TypingKind.Code);
        private bool _wrong;

        /// <param name="now">The address that is used now.</param>
        public ServerPage(StringTable words, string now)
        {
            _words = words;
            // One that a player cannot type, such as that of a real server, is no help to begin with.
            if (HouseServer.Read(HouseServer.Shown(now)) != null) _field.Set(HouseServer.Shown(now));
        }

        /// <summary>True: it is over. Chosen says with what.</summary>
        public bool IsOver { get; private set; }

        /// <summary>Null: the player went back, and everything stays as it was.</summary>
        public string? Chosen { get; private set; }

        /// <summary>With every picture. True: it looks another way now.</summary>
        public bool Tick()
        {
            if (!_field.Tick()) return false;
            _wrong = false;
            return true;
        }

        public void Tap(string id)
        {
            if (IsOver) return;
            switch (id)
            {
                case Typed: _field.Begin(_words.Text("test_build.server_title")); return;
                case Emulator: End(HouseServer.Usual); return;
                case Back: End(null); return;
                case Go:
                    _field.End(); // what is typed so far counts
                    var address = HouseServer.Read(_field.Text);
                    if (address != null) End(address);
                    else _wrong = true;
                    return;
            }
        }

        private void End(string? address)
        {
            _field.End();
            (Chosen, IsOver) = (address, true);
        }

        public ScreenLayout Layout() => new ScreenLayout("test-build-server", new[]
        {
            Over.Shade(),
            new Element { Id = "test-box", Part = "pop-up", At = "middle", Numbers = new float[] { 60, 560, 960, 1220 }, Text = _words.Text("test_build.server_title") },
            Over.Words("test-body", 710, 230, _words.Text("test_build.server_body"), "body"),
            new Element
            {
                Id = Typed, Part = "list-row", At = "middle", Numbers = new float[] { 104, 960, 872, 150 }, Icon = "settings",
                Text = _field.Text == "" ? _words.Text("test_build.server_type") : _field.Text, Text2 = _words.Text("test_build.server_example"),
            },
            Over.Words("test-wrong", 1130, 130, _wrong ? _words.Text("test_build.server_wrong") : "", "low"),
            new Element { Id = Go, Part = "main-button", At = "middle", Numbers = new float[] { 150, 1280, 780, 132 }, Text = _words.Text("test_build.server_go") },
            new Element { Id = Emulator, Part = "second-button", At = "middle", Numbers = new float[] { 150, 1436, 780, 132 }, Text = _words.Text("test_build.server_emulator") },
            new Element { Id = Back, Part = "second-button", At = "middle", Numbers = new float[] { 150, 1592, 780, 132 }, Text = _words.Text("test_build.back") },
        });
    }

    /// <summary>The app and the server were made from different commits. It is said once for each pair, and the player may go on: often it works all the same.</summary>
    public static class OtherBuild
    {
        public const string GoOn = "test-go-on";

        /// <summary>Only when both say who they are. A real server says nothing.</summary>
        public static bool Is(string? app, string? server) => GitCommit.Short(app) != "?" && GitCommit.Short(server) != "?" && GitCommit.Short(app) != GitCommit.Short(server);

        public static ScreenLayout For(StringTable words, string? app, string? server) => new ScreenLayout("test-build-other", new[]
        {
            Over.Shade(),
            new Element { Id = "test-box", Part = "pop-up", At = "middle", Numbers = new float[] { 60, 700, 960, 900 }, Text = words.Text("test_build.other_title") },
            Over.Words("test-body", 860, 500, words.Text("test_build.other_body", ("app", GitCommit.Short(app)), ("server", GitCommit.Short(server))), "body"),
            new Element { Id = GoOn, Part = "main-button", At = "middle", Numbers = new float[] { 150, 1410, 780, 132 }, Text = words.Text("test_build.other_go") },
        });
    }

    internal static class Over
    {
        /// <summary>It takes every tap beside the box.</summary>
        public static Element Shade() => new Element { Id = "test-shade", Part = "scrim", At = "fill", Numbers = new float[] { 0, 0, 1080, 2340 } };

        public static Element Words(string id, float top, float height, string text, string role) =>
            new Element { Id = id, Part = "text", At = "middle", Numbers = new float[] { 120, top, 840, height }, Text = text, Role = role, Align = "center", On = true };
    }
}
#endif
