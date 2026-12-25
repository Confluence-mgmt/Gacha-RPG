using System;

namespace Game.Sim
{
    public enum BattleOutcome { Running, Victory, Defeat }

    /// <summary>Everything that can change during a battle, and nothing else. All of it is in the hash.</summary>
    public sealed class BattleState : IHashed
    {
        public BattleState(BattleSetup setup, ulong seed)
        {
            Rng = new RngStreams(seed);
            PlayerCount = setup.Players.Length;
            WaveCount = setup.Waves.Length;
            if (PlayerCount == 0 || WaveCount == 0) throw new ArgumentException("A battle needs players and waves.", nameof(setup));

            int count = PlayerCount;
            foreach (WaveSetup wave in setup.Waves)
            {
                if (wave.Enemies.Length == 0) throw new ArgumentException("A wave needs enemies.", nameof(setup));
                count += wave.Enemies.Length;
            }

            Units = new UnitState[count];
            int index = 0;
            for (int slot = 0; slot < PlayerCount; slot++, index++)
                Units[index] = new UnitState(index, Side.Players, slot, 0, setup.Players[slot]);
            for (int wave = 0; wave < WaveCount; wave++)
                for (int slot = 0; slot < setup.Waves[wave].Enemies.Length; slot++, index++)
                    Units[index] = new UnitState(index, Side.Enemies, slot, wave, setup.Waves[wave].Enemies[slot]);
        }

        /// <summary>0 before the first Step.</summary>
        public int Tick;

        /// <summary>The present wave, from 0.</summary>
        public int Wave;
        public BattleOutcome Outcome;

        /// <summary>Number of the last action that was started. Every action gets its own.</summary>
        public int LastActionSerial;

        /// <summary>
        /// Step 12 writes it. It is itself part of the next hash, so the last hash of a battle stands for every tick before
        /// it: two battles that differed once never have the same hash again, even when their states meet.
        /// </summary>
        public ulong Hash;
        public RngStreams Rng { get; }

        /// <summary>
        /// Players first, then the enemies of wave 0, 1, 2. The place never changes and is never used twice, so an Index
        /// names one unit for the whole battle. Going through it from front to back IS the rule for ties: side, then slot.
        /// Skip units that are not <see cref="UnitState.Present"/>.
        /// </summary>
        public UnitState[] Units { get; }
        public int PlayerCount { get; }
        public int WaveCount { get; }

        /// <summary>The unit of a side with this slot that is here now, or null.</summary>
        public UnitState? Find(Side side, int slot)
        {
            foreach (UnitState unit in Units)
                if (unit.Present && unit.Side == side && unit.Slot == slot) return unit;
            return null;
        }

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(Tick);
            hash.Add(Wave);
            hash.Add((int)Outcome);
            hash.Add(LastActionSerial);
            hash.Add(unchecked((long)Hash));
            Rng.AddTo(ref hash);
            foreach (UnitState unit in Units)
            {
                hash.Add(unit.Present);
                if (unit.Present) unit.AddTo(ref hash);
            }
        }
    }
}
