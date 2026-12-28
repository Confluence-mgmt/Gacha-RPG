using System;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;
using Game.Quests.Tests;

namespace Game.RoomScreens.Tests
{
    internal static class Samples
    {
        /// <summary>From home into a room of his own. With the last but one the others come (Guests), and the last is a cross on one of them.</summary>
        public static readonly string[] HostWay = { "Quests", "Back", "Places/Exploring", "Event/ev_test", "Stage/" + QuestCalls.Giant, "Together", "Kind/friends", "Invite", "Remove/1" };

        public static void Guests(FakeRoom room)
        {
            room.Sit(222_222);
            room.Sit(333_333);
            room.Ready(room.Sit(444_444), true); // whoever comes undoes it for all
        }

        /// <summary>What the four of them did best. The player sits at seat, and has the tag of FakeRoom.SitPlayer.</summary>
        public static RoomPraise[] Praises(int seat = 0) => new[]
        {
            (Kind: RoomPraiseKind.Damage, Amount: 1_284_300L, Tag: 222_222), (RoomPraiseKind.Healing, 86_400, 333_333), (RoomPraiseKind.Breaking, 9_100, 444_444), (RoomPraiseKind.Covering, 41_750, 555_555),
        }.Select((p, i) => new RoomPraise { Seat = i, Tag = i == seat ? 100_001 : p.Tag, Kind = p.Kind, Amount = p.Amount }).ToArray();

        /// <summary>What one win brings, given to this player as the server does: first the drops, then the first meeting.</summary>
        public static RoomReward Win(FakePlayer player) => new RoomReward
        {
            Outcome = RoomOutcome.Won,
            Praises = Praises().Take(3).ToArray(),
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
