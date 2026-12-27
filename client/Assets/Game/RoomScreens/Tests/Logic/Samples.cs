using System;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.RoomScreens.Tests
{
    internal static class Samples
    {
        /// <summary>What one win brings, given to this player as the server does: first the drops, then the first meeting.</summary>
        public static RoomReward Win(FakePlayer player) => new RoomReward
        {
            Outcome = RoomOutcome.Won,
            Received = player.Got(FakePlayer.Goods(("gold", 1200), ("giant_ember", 3))),
            Loot = new StageLoot { Own = new[] { new DropThing { Kind = DropKind.Currency, Id = "gold", Count = 1200 }, new DropThing { Kind = DropKind.Material, Id = "giant_ember", Count = 3 } } },
            Rank = new RankEarned { Gained = 90, Before = new RankProgress { Rank = 42, Xp = 5030, Need = 8120 }, After = new RankProgress { Rank = 42, Xp = 5120, Need = 8120 } },
            First = new FirstBattleInfo
            {
                Gives = FakePlayer.Goods(("crystals", 1)),
                Balances = player.Got(FakePlayer.Goods(("crystals", 1))).Balances,
                People = new[] { new MetInfo { Id = Guid.NewGuid(), Tag = 222_222 }, new MetInfo { Id = Guid.NewGuid(), Tag = 333_333, IsFriend = true } },
            },
        };
    }
}
