using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Game.Config;
using Game.Sim.FromConfig;
using BattleConfig = Game.Sim.BattleConfig;
using BattleSetup = Game.Sim.BattleSetup;

namespace Game.BattleView
{
    /// <summary>What a fight has besides when several play it and the server runs it.</summary>
    public sealed class Together
    {
        /// <param name="player">Whose phone this is, by PlayerUnit.PlayerSlot.</param>
        /// <param name="rules">The ids of the rules of this raid. None: a plain one.</param>
        public Together(IFightSource source, int player, (int Ticks, int StepBp, int MostBp) artsChain, IReadOnlyList<string> rules) =>
            (Source, Player, ArtsChain, Rules) = (source, player, artsChain, rules);

        public IFightSource Source { get; }
        public int Player { get; }
        public (int Ticks, int StepBp, int MostBp) ArtsChain { get; }
        public IReadOnlyList<string> Rules { get; }
    }

    /// <summary>Which fight to show: what the server says at the start of a battle.</summary>
    public sealed class FightOrder
    {
        /// <summary>The Fire Giant: three waves, all kinds of enemies, and a boss as large as they get.</summary>
        public const string TestStage = "fire_giant_advanced";

        /// <summary>Who plays it: Kaeda, Maren, Rusk and Oriel. By name, so that a new hero with a lower number does not push the healer out.</summary>
        private static readonly string[] TestTeam = { "u01", "u02", "u04", "u05" };

        private Fight? _standing;

        /// <param name="standing">This very fight, in the middle: it goes on there, once. Null: it begins.</param>
        public FightOrder(string stage, IReadOnlyList<PlayerUnit> party, ulong seed, Fight? standing = null)
        {
            _standing = standing;
            Stage = stage;
            Party = party;
            Seed = seed;
        }

        /// <summary>One that the server runs. It begins where it is by now.</summary>
        public FightOrder(string stage, IReadOnlyList<PlayerUnit> party, ulong seed, Together together) : this(stage, party, seed) => Together = together;

        /// <summary>Null: this phone runs the fight, for one player.</summary>
        public Together? Together { get; }

        /// <summary>Whose cards stand below the field.</summary>
        public int Player => Together?.Player ?? 0;

        /// <summary>One of many that follow each other, and not the first: nobody tapped for it.</summary>
        public bool FollowsByItself { get; set; }

        public string Stage { get; }
        public IReadOnlyList<PlayerUnit> Party { get; }
        public ulong Seed { get; }

        /// <summary>Set up the same way as on the server (Game.Server/Battles/Replay.Begin), so it is the same fight.</summary>
        public Fight Start(GameConfig config)
        {
            if (Interlocked.Exchange(ref _standing, null) is { } standing) return standing;
            var (rules, setup) = Make(config);
            var fight = new Fight(rules, setup, Seed, Ids(config).ToArray(), Together == null ? config.Combat.Auto.SoloSpeeds : config.Combat.Auto.CoopSpeeds, Together?.Source);
            if (EnemyFigures.HasCaptain(config, Stage))
                foreach (var figure in fight.Figures.Where(f => f.IsEnemy && EnemyFigures.BodyOf(f.Id) == EnemyBody.Knight)) figure.WearComb();
            fight.SkipAll();
            return fight;
        }

        /// <summary>What the server looks at with BattleFingerprint.</summary>
        /// <exception cref="ConfigToSimException">The server knows something that this app does not.</exception>
        public ulong Fingerprint(GameConfig config)
        {
            var (rules, setup) = Make(config);
            return BattleFingerprint.Of(rules, setup, Seed);
        }

        private (BattleConfig Rules, BattleSetup Setup) Make(GameConfig config)
        {
            var (rules, setup) = (RulesFromConfig.Make(config), SetupFromConfig.Make(config, Stage, Party));
            if (Together is not { } all) return (rules, setup);
            rules = rules with { Flow = rules.Flow with { ArtsChainTicks = all.ArtsChain.Ticks, ArtsChainStepBp = all.ArtsChain.StepBp, ArtsChainMaxBp = all.ArtsChain.MostBp } };
            return (rules, all.Rules.Count == 0 ? setup : RaidSetup.With(setup, all.Rules.Select(id => RaidSetup.RuleOf(config, id)).ToArray()));
        }

#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
        /// <summary>
        /// A fight to look at, before anybody can pick a stage: four units of the config as far grown as they can be, each with
        /// items that fit, on a stage of the config. It gives nothing, so nobody asks the server.
        /// </summary>
        public static FightOrder Test(GameConfig config, ulong seed)
        {
            var stages = config.Tables.StageTable.All;
            if (!stages.Any(s => s.Id == TestStage)) throw new InvalidOperationException($"The test fight needs the stage {TestStage}, and the config has none. Choose another one: FightOrder.TestStage");
            // One of each: who strikes, who fills the gauge, who breaks, who heals. A config of a test that has not all of them gives its first units.
            var units = config.Tables.UnitTable.All;
            var named = units.Where(u => TestTeam.Contains(u.Id)).ToArray();
            var party = (named.Length == TestTeam.Length ? named : units.AsEnumerable()).Take(config.Combat.Battle.UnitsPerParty).Select((unit, place) =>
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
#endif

        /// <summary>In the order of BattleState.Units: the party, then wave after wave.</summary>
        private IEnumerable<string> Ids(GameConfig config) => Party.Select(unit => unit.UnitId).Concat(
            config.Tables.StageTable.FindById(Stage).Waves.SelectMany(wave => wave.Enemies)
                .Select(spawn => spawn.Boss == null ? spawn.Enemy! : config.Tables.BossTable.FindById(spawn.Boss).Enemy));
    }
}
