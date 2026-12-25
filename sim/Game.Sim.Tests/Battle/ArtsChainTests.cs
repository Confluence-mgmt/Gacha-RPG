using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>Arts of different players soon after each other hit harder: spec 13.3.</summary>
    public class ArtsChainTests
    {
        /// <summary>
        /// Written down on 2026-12-25 from the sim before it knew the Arts Chain: every state, by its hash, and every event of 60
        /// wild fights and of the full fight of four players. Another change of the fight rules or of these fights changes them
        /// too. Then take the new numbers, but only after you know why.
        /// </summary>
        private const ulong WildBefore = 4_817_279_115_128_268_610, FullBefore = 22_510_604_697_478_417;

        // ---- Off

        [Fact]
        public void OffChangesNothing()
        {
            var wild = new StateHasher();
            for (int number = 0; number < 60; number++) new WildBattle(number, 400).Play(battle => Add(ref wild, battle), Kit.Config);

            BattleSetup setup = FightKit.Setup();
            Battle full = FightKit.Start(setup with { Players = setup.Players.Select((unit, i) => unit with { PlayerSlot = i, UnitSlot = 0 }).ToArray() });
            var fight = new StateHasher();
            while (full.State.Outcome == BattleOutcome.Running)
            {
                full.Step();
                Add(ref fight, full);
            }

            Assert.Equal((WildBefore, FullBefore), (wild.Value, fight.Value));
        }

        private static void Add(ref StateHasher all, Battle battle)
        {
            all.Add(unchecked((long)battle.StateHash()));
            foreach (BattleEvent e in battle.Events.All())
                foreach (long value in new[] { (long)e.Type, e.Source, e.Target, e.ActionId, e.ActionSerial, e.HitIndex, e.Kind, e.Amount, e.Extra, (long)e.Flags })
                    all.Add(value);
        }
    }
}
