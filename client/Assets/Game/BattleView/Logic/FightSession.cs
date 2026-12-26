using Game.Sim;

namespace Game.BattleView
{
    /// <summary>The fight of one scene and whether the player stopped it, also when it is not loaded yet.</summary>
    public sealed class FightSession
    {
        private bool _paused;

        /// <summary>Null while it loads.</summary>
        public Fight? Fight { get; private set; }

        /// <summary>A call during loading counts too: the fight then waits at its start.</summary>
        public void Pause() => Set(Fight == null || !Fight.IsOver);

        public void GoOn() => Set(false);

        public void Bring(Fight fight)
        {
            Fight = fight;
            Set(_paused);
        }

        private void Set(bool paused)
        {
            _paused = paused;
            Fight?.Clock.Set(Hold.Player, paused);
        }
    }
}
