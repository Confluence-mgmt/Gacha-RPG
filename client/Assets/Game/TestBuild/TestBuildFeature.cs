#if UNITY_EDITOR || GAME_TEST_BUILD
using System;
using Game.App;
using Game.BattleView;
using Game.Boot;
using Game.BuildInfo;
using Game.Net;
using Game.Strings;
using Game.UiKit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.TestBuild
{
    /// <summary>
    /// Only in a test build (BuildOrder, GAME_TEST_BUILD): one fight that needs no server and no account, offered on the start screen for as
    /// long as nobody is signed in, another address for the server, a word when the server is of another version, and which build this is. A build for the store does not even hold this file: TestBuildTests.
    /// </summary>
    public sealed class TestBuildFeature : IFeature
    {
        /// <summary>The editor has it off, so that everybody sees there what players see. A test turns it on.</summary>
        public static bool IsOn { get; set; }

        public string Id => "TestBuild";

        /// <summary>After the start screen.</summary>
        public int Order => 20;

        public void OnScene(SceneFrame frame)
        {
            // After the fight Home comes, and there the start screen stands in front again.
            if (IsOn && (frame.SceneName == SceneNames.Boot || frame.SceneName == SceneNames.Home)) frame.gameObject.AddComponent<FightOffer>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
#if GAME_TEST_BUILD
            IsOn = true;
#else
            IsOn = false;
#endif
            FightOffer.Forget();
            Features.Add(new TestBuildFeature());
        }
    }

    internal sealed class FightOffer : MonoBehaviour
    {
        /// <summary>Over the start screen, which has 100.</summary>
        private const int Layer = 110, PageLayer = 120;

        /// <summary>For which server it was said already that it is of another version. Not again in every scene.</summary>
        private static string? _told;

        private SceneFrame? _frame;
        private StringTable _words = null!;
        private ScreenLayout _layout = null!;
        private string _commit = "";
        private KitScreen? _screen, _over;
        private ServerPage? _page;

        public static void Forget() => _told = null;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                _words = await Words.LoadAsync();
                var line = await BuildLine.ReadAsync();
                _commit = await BuildLine.CommitAsync();
                if (this == null) return; // the scene is gone already
                _layout = OfferLayout.For(_words, line);
                _frame = frame;
            }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        /// <summary>Whatever the start screen says, but for the way into the game and the question for the age, which fills the glass.</summary>
        private void Update()
        {
            if (_frame == null) return;
            if (_page != null && _page.Tick()) Show(_page.Layout());
            if (_over == null && HearsTheCommit.Heard is { } server && server != _told && OtherBuild.Is(_commit, server)) Tell(server);
            var isOffered = BootFeature.Flow.Step is not (StartStep.Ready or StartStep.AgeQuestion);
            if (isOffered == (_screen != null)) return;
            if (isOffered)
            {
                _screen = KitScreen.Open(_frame, _layout, KitSystem.Menu, Way.Fade, layer: Layer);
                _screen.Tapped += Tapped;
            }
            else
            {
                _screen!.Close(); // it takes itself away
                _screen = null;
            }
        }

        private void Tapped(string id)
        {
            if (_over != null) return;
            if (id == OfferLayout.Fight) BattleScreen.OpenTest();
            else if (id == OfferLayout.Server) Ask();
        }

        private void Ask()
        {
            var page = _page = new ServerPage(_words, GameNet.Address);
            _over = KitScreen.Open(_frame!, page.Layout(), KitSystem.Menu, Way.Fade, layer: PageLayer);
            _over.Tapped += id =>
            {
                page.Tap(id);
                if (!page.IsOver) Show(page.Layout());
                else if (_page == page) Leave(page.Chosen);
            };
        }

        /// <summary>The parts stay the same ones, only their words change.</summary>
        private void Show(ScreenLayout layout)
        {
            foreach (var e in layout.Elements)
                if (_over!.Part(e.Id).Text != e.Text) _over.Change(e.Id, now => now.Text = e.Text);
        }

        private void Leave(string? address)
        {
            Close();
            if (address == null) return;
            GameNet.Choose(address);
            BootFeature.Forget(); // the start begins anew, with the new server
            SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
        }

        private void Tell(string server)
        {
            _over = KitScreen.Open(_frame!, OtherBuild.For(_words, _commit, server), KitSystem.Menu, Way.Fade, layer: PageLayer);
            _over.Tapped += id =>
            {
                if (id != OtherBuild.GoOn) return;
                _told = server;
                Close();
            };
        }

        private void Close()
        {
            if (_over != null) _over.Close();
            (_over, _page) = (null, null);
        }
    }
}
#endif
