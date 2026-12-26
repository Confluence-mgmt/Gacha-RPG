using System;
using Game.App;
using Game.Boot;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.BattleView
{
    /// <summary>The Battle scene, and one plain button to it until there is a real way through the stages.</summary>
    public sealed class BattleViewFeature : IFeature
    {
        public string Id => "BattleView";

        /// <summary>Before whoever builds on top of it.</summary>
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.Battle) BattleScreen.AnotherScene();
            if (frame.SceneName == SceneNames.Battle) frame.gameObject.AddComponent<BattleScreen>().Begin(frame);
            // The test fight needs no server. So a development build shows it on the start screen too, where a phone without one stays.
            else if (frame.SceneName == SceneNames.Home || (frame.SceneName == SceneNames.Boot && Debug.isDebugBuild))
                frame.gameObject.AddComponent<TestFightButton>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new BattleViewFeature());
    }

    internal sealed class TestFightButton : MonoBehaviour
    {
        private Button? _button;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                var texts = await GameTexts.LoadAsync();
                if (this == null) return;
                _button = PlainControls.Press("test-fight", () => BattleScreen.OpenTest(), false);
                _button.text = texts.Text(TextIds.TestFight);
                _button.style.position = Position.Absolute;
                _button.style.left = _button.style.right = 48;
                _button.style.bottom = 32;
                frame.Menu.Add(_button);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>The screens of Boot come and go, and one that comes later would lie over it and take the taps.</summary>
        private void LateUpdate()
        {
            if (_button?.parent != null && _button.parent.IndexOf(_button) != _button.parent.childCount - 1) _button.BringToFront();
        }
    }
}
