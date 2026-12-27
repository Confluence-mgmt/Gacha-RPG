using Game.BattleView;
using UnityEngine;

namespace Game.Resume
{
    /// <summary>The thin part that needs Unity: the recorder lives as long as the scene, and hears when the app goes to the back.</summary>
    [DisallowMultipleComponent]
    public sealed class FightKeeper : MonoBehaviour
    {
        /// <summary>Null: this fight is not kept, or not loaded yet.</summary>
        public FightRecorder? Recorder { get; private set; }

        internal void Begin(BattleScreen screen) => screen.WhenReady(() =>
        {
            if (this == null) return;
            var fight = screen.Fight!;
            Recorder = ResumeFeature.Fights.Began(screen.Order, fight);
            // Nobody comes back into a fight that runs already.
            if (Recorder != null && fight.State.Tick > 0) screen.Pause();
        });

        /// <summary>From here on the phone may end the app without a word.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused) Recorder?.Settle();
        }

        private void OnDestroy() => Recorder?.Dispose();
    }
}
