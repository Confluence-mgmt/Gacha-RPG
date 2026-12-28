using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.AutoSettings.Tests
{
    /// <summary>The calls behind the page. What is refused, and with which code, is that of the real server (AutoSettingsTests there).</summary>
    public static class FakeAutos
    {
        /// <param name="saved">By the id of the unit. A test looks into it, or puts there what another phone did.</param>
        public static FakePlayer WithAutos(this FakePlayer player, Dictionary<long, BattleAuto> saved)
        {
            UnitAutoSettings Of(long id) => player.Units.All(u => u.Id != id) ? throw FakeServer.Refused(ErrorCodes.NotFound)
                : new UnitAutoSettings { UnitId = id, Auto = saved.TryGetValue(id, out var auto) ? auto : null, Seen = Seen(saved, id) };
            player.Server
                .Read<GetAutoSettingsRequest, GetAutoSettingsReply>("IAutoSettingsService/GetAutoSettings", r => new GetAutoSettingsReply { Units = (r.UnitIds.Length > 0 ? r.UnitIds : saved.Keys.ToArray()).Select(Of).ToArray() })
                .Change<SaveAutoSettingsRequest, UnitAutoSettings>("IAutoSettingsService/SaveAutoSettings", r =>
                {
                    if (r.Auto != null && AutoCheck.Find(RulesFromConfig.Make(PaperMenu.Config).Auto, ToSim(r.Auto)) != AutoProblem.None) throw FakeServer.Refused(BattleErrorCodes.BadAuto);
                    if (Of(r.UnitId).Seen != r.Seen) throw FakeServer.Refused(AutoSettingsErrorCodes.Changed);
                    if (r.Auto == null) saved.Remove(r.UnitId);
                    else saved[r.UnitId] = r.Auto;
                    return Of(r.UnitId);
                });
            return player;
        }

        private static string Seen(Dictionary<long, BattleAuto> saved, long id) =>
            !saved.TryGetValue(id, out var auto) ? "none" : string.Join(",", auto.Modes) + "|" + auto.Arts + "|" + string.Join(",", auto.Rules.Select(r => r.Condition + ":" + r.Value + ":" + r.Action));

        public static AutoSetup ToSim(BattleAuto auto) => new AutoSetup
        {
            Modes = auto.Modes.Select(m => (AutoMode)m).ToArray(),
            Arts = (AutoArts?)auto.Arts,
            Rules = auto.Rules.Select(r => new AutoRule { Condition = (AutoCondition)r.Condition, Value = r.Value, Action = (ActionSlot)r.Action }).ToArray(),
        };

        public static BattleAutoRule Rule(AutoCondition condition, long value, ActionSlot action) => new BattleAutoRule { Condition = (int)condition, Value = value, Action = (int)action };
    }
}
