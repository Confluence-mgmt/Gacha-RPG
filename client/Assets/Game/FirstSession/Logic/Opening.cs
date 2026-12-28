using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using BattleSetup = Game.Sim.BattleSetup;
using GameConfig = Game.Config.GameConfig;

namespace Game.FirstSession
{
    /// <summary>
    /// The first fight. The phone alone plays it: it gives nothing, so nobody asks the server. It is made as every fight is, and then the giant gets
    /// its numbers of config/opening.json, and the gauges of the heroes fill faster.
    /// </summary>
    public static class Opening
    {
        /// <summary>Opens the Battle scene. FirstSessionFeature sets it, a test its own.</summary>
        public static Func<FightOrder, bool> Open { get; set; } = _ => false;

        /// <summary>The text of config/opening.json.</summary>
        public static Func<Task<string>> Read { get; set; } = () => throw new InvalidOperationException("nobody reads the opening");

        /// <summary>What goes wrong with it, for whoever reads the log. No player is held up by it.</summary>
        public static Action<Exception> Report { get; set; } = _ => { };

        /// <summary>The one that was opened last, with its file. Null: none since the app runs.</summary>
        public static (FightOrder Order, OpeningFile File, PlayerSession Player)? Now { get; private set; }

        /// <summary>False: it did not begin, because another scene is loading already.</summary>
        internal static bool Begin(FightOrder order, OpeningFile file, PlayerSession player)
        {
            if (!Open(order)) return false;
            (Now, player.OpeningHasBegun) = ((order, file, player), true);
            return true;
        }

        /// <summary>
        /// For BattleOverlayFeature.Ended, in every phase after the last blow. It is over from that blow on, however it ended: nobody fights it twice
        /// against his will.
        /// </summary>
        /// <returns>False: this fight is another one.</returns>
        public static bool Ended(FightOrder order, Fight fight, EndPhase phase)
        {
            if (!(Now is { } now) || !ReferenceEquals(now.Order, order)) return false;
            now.Player.OpeningIsOver();
            return true;
        }

        public static FightOrder Make(GameConfig config, OpeningFile file)
        {
            var party = file.Heroes.Select((id, place) => Grown(config, id, place)).ToArray();
            var setup = SetupFromConfig.Make(config, file.Stage, party);
            var last = setup.Waves[setup.Waves.Length - 1];
            var giants = config.Tables.StageTable.FindById(file.Stage).Waves.Last().Enemies;
            setup = new BattleSetup
            {
                Players = setup.Players.Select(p => p with { Unit = p.Unit with { BaseStats = p.Unit.BaseStats.Append(new StatValue(StatKind.GaugeGainUp, file.GaugeGainBp)).ToArray() } }).ToArray(),
                Waves = new[] { last with { Enemies = last.Enemies.Select(e => e.Unit.IsBoss ? Giant(e, file.Giant) : e).ToArray() } },
            };
            var ids = file.Heroes.Concat(giants.Select(s => s.Boss == null ? s.Enemy! : config.Tables.BossTable.FindById(s.Boss).Enemy)).ToArray();
            // Standing: the scene takes this very fight, which stands at its start, and makes none of its own.
            var fight = new Fight(RulesFromConfig.Make(config), setup, file.Seed, ids, config.Combat.Auto.SoloSpeeds);
            return new FightOrder(file.Stage, party, file.Seed, fight);
        }

        private static UnitSetup Giant(UnitSetup e, OpeningGiant giant) => e with
        {
            Unit = e.Unit with
            {
                MaxHealth = giant.Health,
                Attack = e.Unit.Attack * giant.AttackBp / SimInfo.FullBp,
                Break = e.Unit.Break with { BarMax = giant.BreakBar, OrbTicks = giant.OrbMs * SimInfo.TicksPerSecond / 1000 },
            },
        };

        /// <summary>
        /// At level 90, with the best item that fits into each slot. Not awakened: so there is one Arts and one way to call it, whoever saves his gauge and
        /// whoever does not need about the same time, and the stronger ones are still to come. Nothing happens by itself: the player begins.
        /// </summary>
        private static PlayerUnit Grown(GameConfig config, string id, int place)
        {
            var unit = config.Tables.UnitTable.FindById(id);
            var worn = new List<Equipment?>();
            foreach (var slot in unit.Slots) worn.Add(config.Tables.EquipmentTable.All.Where(e => e.Type == slot.Type && e.Stars <= slot.Max && !worn.Contains(e)).OrderByDescending(e => e.Stars).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault());
            return new PlayerUnit
            {
                UnitId = id,
                Tier = Tier.Star5,
                MaxHealth = unit.Stats90.Hp + worn.Sum(e => (long)(e?.Stats.Hp ?? 0)),
                Attack = unit.Stats90.Atk + worn.Sum(e => (long)(e?.Stats.Atk ?? 0)),
                Defense = unit.Stats90.Def + worn.Sum(e => (long)(e?.Stats.Def ?? 0)),
                Equipment = worn.Select(e => e?.Id).ToArray(),
                UnitSlot = place,
                Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() },
            };
        }
    }
}
