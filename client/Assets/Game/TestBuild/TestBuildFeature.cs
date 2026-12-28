#if UNITY_EDITOR || GAME_TEST_BUILD
using System;
using Game.App;
using Game.BattleView;
using Game.Boot;
using Game.BuildInfo;
using Game.UiKit;
using UnityEngine;

namespace Game.TestBuild
{
    /// <summary>
    /// Only in a test build (BuildOrder, GAME_TEST_BUILD): one fight that needs no server and no account, offered on the start screen for as
    /// long as nobody is signed in, and which build this is. A build for the store does not even hold this file: TestBuildTests.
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
            Features.Add(new TestBuildFeature());
        }
    }

    internal sealed class FightOffer : MonoBehaviour
    {
        /// <summary>Over the start screen, which has 100.</summary>
        private const int Layer = 110;

        private SceneFrame? _frame;
        private ScreenLayout _layout = null!;
        private KitScreen? _screen;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                var words = await Words.LoadAsync();
                var line = await BuildLine.ReadAsync();
                if (this == null) return; // the scene is gone already
                _layout = OfferLayout.For(words, line);
                _frame = frame;
            }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        /// <summary>Whatever the start screen says, but for the way into the game and the question for the age, which fills the glass.</summary>
        private void Update()
        {
            if (_frame == null) return;
            var isOffered = BootFeature.Flow.Step is not (StartStep.Ready or StartStep.AgeQuestion);
            if (isOffered == (_screen != null)) return;
            if (isOffered)
            {
                _screen = KitScreen.Open(_frame, _layout, KitSystem.Menu, Way.Fade, layer: Layer);
                _screen.Tapped += id => { if (id == OfferLayout.Fight) BattleScreen.OpenTest(); };
            }
            else
            {
                _screen!.Close(); // it takes itself away
                _screen = null;
            }
        }
    }
}
#endif
