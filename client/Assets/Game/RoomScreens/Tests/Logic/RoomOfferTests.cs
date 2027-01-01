using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Sim;
using Game.Sim.FromConfig;
using NUnit.Framework;
using GameConfig = Game.Config.GameConfig;

namespace Game.RoomScreens.Tests
{
    /// <summary>Who comes along when nobody chooses, on several phones that all decide for themselves.</summary>
    public sealed class RoomOfferTests
    {
        private const string Attacker = "u01", Supporter = "u02", Breaker = "u04", Healer = "u05", Second = "u08";

        /// <summary>The items of the party that the balance is measured with (tools/balance).</summary>
        private static readonly Dictionary<string, string[]> Items = new Dictionary<string, string[]>
        {
            [Attacker] = new[] { "eq_clapper_spear", "eq_cracked_mirror", "eq_warding_bell" },
            [Supporter] = new[] { "eq_storm_glass", "eq_tuning_fork", "eq_warding_bell" },
            [Breaker] = new[] { "eq_yoke_hammer", "eq_warding_bell", "eq_tuning_fork" },
            [Healer] = new[] { "eq_mending_chime", "eq_storm_glass", "eq_warding_bell" },
        };

        private static GameConfig Config => PaperMenu.Config;

        [Test]
        public void TheFirstOneIsWhatTheRoomLacks()
        {
            var all = new[] { Attacker, Second, Supporter, Breaker, Healer };
            Assert.AreEqual(Healer, One(all, Attacker));
            Assert.AreEqual(Breaker, One(all, Healer));
            Assert.AreEqual(Supporter, One(all, Healer, Breaker));
            Assert.AreEqual(Attacker, One(all, Healer, Breaker, Supporter));
            Assert.AreEqual(Attacker, One(all, Healer, Breaker, Supporter, Second), "nothing is missing: the first of his team");
            Assert.AreEqual(Supporter, One(new[] { Attacker, Supporter }, Second), "he has nobody who heals or guards");
            Assert.AreEqual(Attacker, One(new[] { Attacker, Second }, Second));
            // Four are sent in any case, for when the others leave.
            CollectionAssert.AreEqual(new[] { Healer, Attacker, Second, Supporter }, Offer(all, new Dictionary<int, string[]> { [0] = new[] { Breaker }, [1] = new string[0] }, 1, 1));

            string One(string[] liked, params string[] others) =>
                Offer(liked, others.Select((u, i) => (u, i)).ToDictionary(o => o.i, o => new[] { o.u }).Concat(new[] { new KeyValuePair<int, string[]>(9, new string[0]) }).ToDictionary(o => o.Key, o => o.Value), 9, 1)[0];
        }

        /// <summary>Nobody in the game is a defender yet. As soon as there is one, he guards and not the breaker, wherever he stands in the team.</summary>
        [Test]
        public void ADefenderComesBeforeABreaker()
        {
            var files = ConfigFiles.FromFolder(Path.Combine(PaperMenu.Repo, "config"));
            var units = files.Text("units")!;
            StringAssert.Contains("\"sub_attacker\"", units);
            var config = ConfigLoader.Load(files.With("units", units.Replace("\"sub_attacker\"", "\"defender\"")));
            var liked = new[] { Breaker, Second }.Select((kind, i) => FakePlayer.Unit(100 + i, kind, 4, 80)).ToArray();
            CollectionAssert.AreEqual(new long[] { 101, 100 }, RoomOffer.Make(config, liked, new Dictionary<int, string[]> { [0] = new[] { Healer }, [1] = new string[0] }, 1, 1, 4));
        }

        /// <summary>A team that has all four stands as the player made it. One without a healer gets the one he has.</summary>
        [Test]
        public void AloneHeKeepsAGoodTeam()
        {
            var nobody = new Dictionary<int, string[]> { [0] = new string[0] };
            CollectionAssert.AreEqual(new[] { Attacker, Supporter, Breaker, Healer }, Offer(new[] { Attacker, Supporter, Breaker, Healer, Second }, nobody, 0, 4));
            CollectionAssert.AreEquivalent(new[] { Attacker, Supporter, Breaker, Healer }, Offer(new[] { Attacker, Second, Supporter, Breaker, Healer }, nobody, 0, 4));
        }

        [Test]
        public void NobodyHeals()
        {
            Assert.IsTrue(Says(new[] { Attacker }, new[] { Breaker }));
            Assert.IsFalse(Says(new[] { Attacker }, new[] { Healer }));
            Assert.IsFalse(Says(new[] { Attacker }, new string[0]), "he still chooses");
            Assert.IsFalse(Says(new[] { Attacker }, new[] { "u_of_tomorrow" }), "perhaps that one does");
            Assert.IsFalse(Says());

            static bool Says(params string[][] seats) => RoomOffer.NobodyHeals(Config, seats);
        }

        /// <summary>
        /// All phones decide at the same moment, or some of them, from any beginning, with any heroes. It always comes to rest, and then somebody
        /// heals if anybody in the room has a healer.
        /// </summary>
        [Test]
        public void PhonesNeverSwapForEver()
        {
            var dice = new Random(224);
            var kinds = new[] { Attacker, Supporter, Breaker, Healer, Second };
            for (var game = 0; game < 2000; game++)
            {
                var players = dice.Next(2, 5);
                var boxes = Enumerable.Range(0, players).Select(_ => kinds.OrderBy(k => dice.Next()).Take(dice.Next(4, 6)).ToArray()).ToArray();
                if (dice.Next(2) == 0) boxes = boxes.Select(b => b.Where(k => k != Healer || dice.Next(3) == 0).ToArray()).ToArray();
                int Brings(int seat) => 4 / players + (seat == 0 ? 4 % players : 0);
                var room = Enumerable.Range(0, players).ToDictionary(s => s, s => dice.Next(3) == 0 ? new string[0] : boxes[s].Take(Brings(s)).ToArray());
                var quiet = 0;
                for (var round = 0; quiet < 2; round++)
                {
                    Assert.Less(round, 40, "they swap for ever: " + string.Join(" | ", boxes.Select(b => string.Join(" ", b))));
                    var seen = room.ToDictionary(s => s.Key, s => s.Value);
                    var everybody = round % 2 == 1; // in between only some have heard the news already
                    var moved = false;
                    for (var seat = 0; seat < players; seat++)
                    {
                        if (!everybody && dice.Next(2) == 0) continue;
                        var next = Offer(boxes[seat], seen, seat, Brings(seat)).Take(Brings(seat)).ToArray();
                        moved |= !next.OrderBy(u => u).SequenceEqual(seen[seat].OrderBy(u => u));
                        room[seat] = next;
                    }
                    quiet = moved ? 0 : everybody ? quiet + 1 : quiet;
                }
                Assert.AreEqual(boxes.Any(b => b.Contains(Healer)), room.Values.Any(u => u.Contains(Healer)));
            }
        }

        /// <summary>
        /// Two players on auto at the giant, both with the same four heroes in the same order, as after the first days. By hand they would take one
        /// of each. Before, both brought the first two of their team.
        /// </summary>
        [Test]
        public void TheDefaultChoiceBeatsTheGiant()
        {
            var team = new[] { Attacker, Supporter, Breaker, Healer };
            var room = new Dictionary<int, string[]> { [0] = team.Take(2).ToArray(), [1] = new string[0] };
            for (var round = 0; round < 6; round++)
            {
                var seen = room.ToDictionary(s => s.Key, s => s.Value);
                foreach (var seat in new[] { 0, 1 }) room[seat] = Offer(team, seen, seat, 2).Take(2).ToArray();
            }
            CollectionAssert.AreEquivalent(team, room.Values.SelectMany(u => u));
            var (offered, byHand, before) = (Wins(room[0], room[1]), Wins(new[] { Attacker, Supporter }, new[] { Breaker, Healer }), Wins(new[] { Attacker, Supporter }, new[] { Attacker, Supporter }));
            TestContext.WriteLine($"of {Fights}: offered {offered}, by hand {byHand}, the first two of each {before}");
            // The same four heroes. Who sits where moves a fight now and then, which is not what this is about.
            Assert.GreaterOrEqual(offered, byHand - Fights / 20);
            Assert.Greater(offered, before);
        }

        private const int Fights = 40;

        private static int Wins(params string[][] seats)
        {
            var units = seats.SelectMany((kinds, seat) => kinds.Select((kind, slot) => Unit(kind, seat, slot))).ToArray();
            var (rules, setup) = (RulesFromConfig.Make(Config), SetupFromConfig.Make(Config, "fire_giant_advanced", units));
            return Enumerable.Range(1, Fights).Count(seed =>
            {
                var battle = Battle.Create(rules, setup, (ulong)seed);
                while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
                return battle.State.Outcome == BattleOutcome.Victory;
            });
        }

        /// <summary>At the level of the giant, 70: a share of the stats of level 90, as tools/balance counts it.</summary>
        private static PlayerUnit Unit(string kind, int seat, int slot)
        {
            var all = Items[kind].Select(i => Config.Tables.EquipmentTable.FindById(i).Stats).Append(Config.Tables.UnitTable.FindById(kind).Stats90).ToArray();
            long At70(Func<Stats, int> of) => (long)Math.Round(all.Sum(of) * (0.15m + 0.85m * 69 / 89), MidpointRounding.AwayFromZero);
            return new PlayerUnit
            {
                UnitId = kind,
                Tier = Tier.Awakened,
                MaxHealth = At70(s => s.Hp),
                Attack = At70(s => s.Atk),
                Defense = At70(s => s.Def),
                Equipment = Items[kind],
                PlayerSlot = seat,
                UnitSlot = slot,
            };
        }

        /// <summary>By their kinds, the most liked first.</summary>
        private static string[] Offer(string[] liked, IReadOnlyDictionary<int, string[]> room, int me, int brings)
        {
            var units = liked.Select((kind, i) => FakePlayer.Unit(100 + i, kind, 4, 80)).ToArray();
            return RoomOffer.Make(Config, units, room, me, brings, 4).Select(id => units.Single(u => u.Id == id).Unit).ToArray();
        }
    }
}
