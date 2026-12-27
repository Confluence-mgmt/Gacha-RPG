using Game.BattleView;
using Game.Resume;
using UnityEngine;

namespace Game.ArenaScreens
{
    /// <summary>The thin part that needs Unity, as FightKeeper of Resume: the recorder lives as long as the scene, and hears when the app goes to the back.</summary>
    [DisallowMultipleComponent]
    public sealed class ArenaKeeper : MonoBehaviour
    {
        /// <summary>Null: this is no fight of the Arena, or it is not loaded yet.</summary>
        public FightRecorder? Recorder { get; private set; }

        internal void Begin(BattleScreen screen) => screen.WhenReady(() =>
        {
            if (this == null) return;
            Recorder = ArenaFights.Began(screen.Order, screen.Fight!);
            if (Recorder != null && screen.Fight!.State.Tick > 0) screen.Pause(); // nobody comes back into a fight that runs already
        });

        private void OnApplicationPause(bool paused)
        {
            if (paused) Recorder?.Settle();
        }

        private void OnDestroy() => Recorder?.Dispose();
    }
}
