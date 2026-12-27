using System;
using Game.App;
using Game.BattleView;
using UnityEngine;

namespace Game.Motion
{
    /// <summary>
    /// The sheets and the bodies of the fight in this scene. Whoever paints effects (T-160) or moves the camera (T-161) finds them here:
    /// <c>frame.GetComponent&lt;MotionScreen&gt;()</c>, after <c>BattleScreen.WhenReady</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotionScreen : MonoBehaviour
    {
        private MotionLooks _looks = null!;

        /// <summary>Null until the fight is loaded, and when it could not be made: then everybody stands as the sim has him.</summary>
        public MotionShow? Show { get; private set; }
        public BodyShow? Bodies { get; private set; }

        internal async void Begin(SceneFrame frame, MotionLooks looks)
        {
            try
            {
                _looks = looks;
                var screen = frame.GetComponent<BattleScreen>();
                var config = await GameConfigText.LoadAsync();
                if (this == null) return; // the scene is gone already
                screen.WhenReady(() =>
                {
                    // BattleScreen calls this in the middle of its own start: nothing may come out of here.
                    try
                    {
                        if (this == null) return;
                        var fight = screen.Fight!;
                        Show = new MotionShow(fight, config, looks.SheetsOf, text => Debug.LogWarning("Motion: " + text, this));
                        Bodies = new BodyShow(fight, Show, looks.SheetsOf);
                        looks.Follow(Bodies, screen, frame.Camera);
                    }
                    catch (Exception e) { Debug.LogException(e, this); }
                });
            }
            catch (Exception e) { Debug.LogException(e); } // the fight goes on without it
        }

        private void OnDestroy()
        {
            Bodies?.Stop();
            Show?.Stop();
            _looks?.Free();
        }
    }
}
