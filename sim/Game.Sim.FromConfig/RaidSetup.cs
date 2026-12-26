using System;
using System.Collections.Generic;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>Something that is different about a fight of the Weekly Raid, as data for the sim.</summary>
    /// <param name="Boss">What the boss has from the start to the end.</param>
    /// <param name="Team">What every unit of the players has.</param>
    public sealed record RaidRule(string Id, IReadOnlyList<EffectConfig> Boss, IReadOnlyList<EffectConfig> Team);

    /// <summary>
    /// Puts the rules of a week into a battle. The server and the phone both do it, or they play different fights: the fingerprint of the
    /// start tells.
    /// </summary>
    public static class RaidSetup
    {
        /// <summary>The rule of raids.json with this id.</summary>
        /// <exception cref="ConfigToSimException">There is none, or one of its effects is none.</exception>
        public static RaidRule RuleOf(C.GameConfig config, string id)
        {
            IReadOnlyList<C.WeeklyRaidRule> rows = config.WeeklyRaid?.BossRules ?? Array.Empty<C.WeeklyRaidRule>();
            C.WeeklyRaidRule row = rows[ActionFromConfig.IndexOf(rows, id, rule => rule.Id)];
            return new RaidRule(id, Effects(row.Boss), Effects(row.Team));

            EffectConfig[] Effects(IReadOnlyList<string> names) => Units.Map(names, name =>
            {
                int index = ActionFromConfig.IndexOf(config.Tables.EffectTable.All, name, effect => effect.Id);
                // For whom it is does not stand in the row: it is on whoever has it, like a passive.
                var applied = new C.AppliedEffect { Effect = name, ChanceBp = SimInfo.FullBp, Target = C.EffectTarget.Self };
                return EffectFromConfig.Make(config.Tables.EffectTable.All[index], index + 1, applied, isPassive: true);
            });
        }

        /// <param name="setup">As the stage and the party make it. It stays as it is.</param>
        /// <exception cref="ArgumentException">There is no boss, so the rules would do nothing.</exception>
        public static BattleSetup With(BattleSetup setup, IReadOnlyList<RaidRule> rules)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            var (boss, team) = (new List<EffectConfig>(), new List<EffectConfig>());
            foreach (RaidRule rule in rules)
            {
                boss.AddRange(rule.Boss);
                team.AddRange(rule.Team);
            }
            var there = false;
            WaveSetup[] waves = Units.Map(setup.Waves, wave => wave with
            {
                Enemies = Units.Map(wave.Enemies, enemy =>
                {
                    there |= enemy.Unit.IsBoss;
                    return enemy.Unit.IsBoss ? Add(enemy, boss) : enemy;
                }),
            });
            if (!there) throw new ArgumentException("a raid without a boss", nameof(setup));
            return setup with { Players = Units.Map(setup.Players, unit => Add(unit, team)), Waves = waves };
        }

        private static UnitSetup Add(UnitSetup unit, List<EffectConfig> effects)
        {
            var all = new List<EffectConfig>(unit.Unit.Passives);
            all.AddRange(effects);
            return unit with { Unit = unit.Unit with { Passives = all.ToArray() } };
        }
    }
}
