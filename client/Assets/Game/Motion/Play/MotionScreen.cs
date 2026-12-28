using System;
using System.Collections.Generic;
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
        private readonly List<string> _unfit = new List<string>();
        private MotionLooks _looks = null!;

        /// <summary>Null until the fight is loaded, and when it could not be made: then everybody stands as the sim has him.</summary>
        public MotionShow? Show { get; private set; }
        public BodyShow? Bodies { get; private set; }

        /// <summary>The enemies who have drawings (Enemy/README.md).</summary>
        public EnemyShow? Enemies { get; private set; }

        /// <summary>
        /// What in the sheets does not belong to this config, in words: such an action has no sheet and is shown as ever. It is no fault of the fight, so it is a warning only
        /// for somebody who looks on, and no scene test of others hears of it. For the shipped files SheetTests asks without Unity.
        /// </summary>
        public IReadOnlyList<string> Unfit => _unfit;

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
                        Show = new MotionShow(fight, config, looks.SheetsOf, Say);
                        Bodies = new BodyShow(fight, Show, looks.SheetsOf);
                        Enemies = new EnemyShow(fight, Show, looks.PartsOf);
                        looks.Follow(Bodies, Enemies, screen, frame.Camera);
                    }
                    catch (Exception e) { Debug.LogException(e, this); }
                });
            }
            catch (Exception e) { Debug.LogException(e); } // the fight goes on without it
        }

        private void Say(string text)
        {
            _unfit.Add(text);
            if (!Application.isBatchMode) Debug.LogWarning("Motion: " + text, this);
        }

        private void OnDestroy()
        {
            Bodies?.Stop();
            Enemies?.Stop();
            Show?.Stop();
            _looks?.Free();
        }
    }
}
