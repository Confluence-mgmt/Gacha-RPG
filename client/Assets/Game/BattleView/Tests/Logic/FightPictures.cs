using System;
using System.Linq;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>The moments of the test fight that are drawn for people: BattleSceneTests. The same dice in every run, so that two pictures can be compared.</summary>
    internal static class FightPictures
    {
        public const ulong Seed = 7;

        /// <summary>The party comes in.</summary>
        public static bool Opening(Fight fight) => fight.Clock.Time >= 24;

        /// <summary>In the middle of the first battle, when somebody is hit.</summary>
        public static bool Middle(Fight fight) => fight.State.Tick >= 60 && fight.Strikes.Any(s => fight.Clock.Time - s.Since < 4);

        /// <summary>Lets it run without waiting for a clock, and holds it there.</summary>
        public static void Stop(Fight fight, Func<Fight, bool> there)
        {
            for (var i = 0; i < 1000 && !there(fight); i++) fight.Pass(1f / 30);
            Assert.IsTrue(there(fight), "the fight never came there");
            fight.Clock.Set(Hold.CutIn, true);
        }
    }
}
