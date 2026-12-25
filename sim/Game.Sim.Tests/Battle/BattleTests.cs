using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    /// <summary>The six modules together, as the game plays them.</summary>
    public class BattleTests
    {
        [Fact]
        public void FullFight()
        {
            Battle won = Start();
            List<BattleEvent> events = won.Events.All().ToList();
            events.AddRange(won.Play());
            Assert.Equal((BattleOutcome.Victory, 2, 0), (won.State.Outcome, won.State.Wave, won.State.Continues));
            Assert.Equal(
                new[]
                {
                    (BattleEventType.BattleStarted, 0), (BattleEventType.WaveStarted, 0), (BattleEventType.WaveCleared, 0), (BattleEventType.WaveStarted, 1),
                    (BattleEventType.WaveCleared, 1), (BattleEventType.WaveStarted, 2), (BattleEventType.BattleEnded, (int)BattleOutcome.Victory),
                },
                events.Where(e => e.Type <= BattleEventType.BattleContinued).Select(e => (e.Type, e.Kind)));
            Assert.All(won.State.Units.Skip(4), enemy => Assert.False(enemy.Alive));

            // It was a real fight: every module had its part, and every kind of action was used.
            foreach (BattleEventType type in new[]
            {
                BattleEventType.Hit, BattleEventType.EtherDropped, BattleEventType.GaugeChanged, BattleEventType.Broken, BattleEventType.BreakRecovered,
                BattleEventType.BossOrbFilled, BattleEventType.StatusLanded, BattleEventType.StatusResisted, BattleEventType.DamageOverTime,
                BattleEventType.BarrierAbsorbed, BattleEventType.CoverRedirected, BattleEventType.Healed, BattleEventType.TauntStarted,
            })
                Assert.Contains(events, e => e.Type == type);
            Assert.Equal(
                new[] { ActionSlot.Basic, ActionSlot.Skill, ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.Equip1 },
                events.Where(e => e.Type == BattleEventType.ActionStarted && e.Source < 4).Select(e => (ActionSlot)e.Kind).Distinct().OrderBy(slot => slot));

            Battle lost = Start(Setup(strengthBp: 100_000));
            events = lost.Play();
            Assert.Equal(BattleOutcome.Defeat, lost.State.Outcome);
            Assert.All(lost.State.Units.Take(4), unit => Assert.False(unit.Alive));
            Assert.Equal((int)BattleOutcome.Defeat, Assert.Single(events, e => e.Type == BattleEventType.BattleEnded).Kind);
        }
    }
}
