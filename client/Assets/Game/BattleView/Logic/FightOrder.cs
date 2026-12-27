using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Game.Config;
using Game.Sim.FromConfig;

namespace Game.BattleView
{
    /// <summary>Which fight to show: what the server says at the start of a battle.</summary>
    public sealed class FightOrder
    {
        /// <summary>The Fire Giant: three waves, all kinds of enemies, and a boss as large as they get.</summary>
        public const string TestStage = "fire_giant_advanced";

        private Fight? _standing;

        /// <param name="standing">This very fight, in the middle: it goes on there, once. Null: it begins.</param>
        public FightOrder(string stage, IReadOnlyList<PlayerUnit> party, ulong seed, Fight? standing = null)
        {
            _standing = standing;
            Stage = stage;
            Party = party;
            Seed = seed;
        }

        public string Stage { get; }
        public IReadOnlyList<PlayerUnit> Party { get; }
        public ulong Seed { get; }

        /// <summary>Set up the same way as on the server (Game.Server/Battles/Replay.Begin), so it is the same fight.</summary>
        public Fight Start(GameConfig config) => Interlocked.Exchange(ref _standing, null) ?? new Fight(
            RulesFromConfig.Make(config), SetupFromConfig.Make(config, Stage, Party), Seed, Ids(config).ToArray(), config.Combat.Auto.SoloSpeeds);

        /// <summary>
        /// A fight to look at, before anybody can pick a stage: the first units of the config as far grown as they can be, each with
        /// items that fit, on a stage of the config. It gives nothing, so nobody asks the server.
        /// </summary>
        public static FightOrder Test(GameConfig config, ulong seed)
        {
            var stages = config.Tables.StageTable.All;
            if (!stages.Any(s => s.Id == TestStage)) throw new InvalidOperationException($"The test fight needs the stage {TestStage}, and the config has none. Choose another one: FightOrder.TestStage");
            var party = config.Tables.UnitTable.All.Take(config.Combat.Battle.UnitsPerParty).Select((unit, place) =>
            {
                var worn = new List<Equipment?>();
                foreach (var slot in unit.Slots)
                {
                    var item = config.Tables.EquipmentTable.All.FirstOrDefault(e => e.Type == slot.Type && e.Stars <= slot.Max && !worn.Contains(e));
                    worn.Add(item); // null: the slot stays empty
                }
                return new PlayerUnit
                {
                    UnitId = unit.Id,
                    MaxHealth = unit.Stats90.Hp + worn.Sum(e => (long)(e?.Stats.Hp ?? 0)),
                    Attack = unit.Stats90.Atk + worn.Sum(e => (long)(e?.Stats.Atk ?? 0)),
                    Defense = unit.Stats90.Def + worn.Sum(e => (long)(e?.Stats.Def ?? 0)),
                    Equipment = worn.Select(e => e?.Id).ToArray(),
                    UnitSlot = place,
                };
            }).ToArray();
            return new FightOrder(TestStage, party, seed);
        }

        /// <summary>In the order of BattleState.Units: the party, then wave after wave.</summary>
        private IEnumerable<string> Ids(GameConfig config) => Party.Select(unit => unit.UnitId).Concat(
            config.Tables.StageTable.FindById(Stage).Waves.SelectMany(wave => wave.Enemies)
                .Select(spawn => spawn.Boss == null ? spawn.Enemy! : config.Tables.BossTable.FindById(spawn.Boss).Enemy));
    }
}
