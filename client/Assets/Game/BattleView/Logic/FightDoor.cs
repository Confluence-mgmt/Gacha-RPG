namespace Game.BattleView
{
    /// <summary>Which fight the Battle scene is to show. One at a time, and never another one than was asked for.</summary>
    public sealed class FightDoor
    {
        /// <summary>Somebody goes through already, and the scene has not started yet.</summary>
        public bool IsTaken { get; private set; }

        private FightOrder? _order;

        /// <param name="order">Null: the test fight, asked for by name (BattleScreen.OpenTest).</param>
        /// <returns>False: another one is on its way, this one is ignored.</returns>
        public bool TryOpen(FightOrder? order)
        {
            if (IsTaken) return false;
            IsTaken = true;
            _order = order;
            return true;
        }

        /// <summary>For the scene that started.</summary>
        /// <returns>False: nobody asked for a fight. Then there is none.</returns>
        public bool TryTake(out FightOrder? order)
        {
            order = _order;
            var asked = IsTaken;
            Close();
            return asked;
        }

        public void Close()
        {
            IsTaken = false;
            _order = null;
        }
    }
}
