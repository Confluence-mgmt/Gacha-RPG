using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Units;

namespace Game.AutoSettings
{
    /// <summary>What this feature brings: the page behind the button on the page of a hero, and what a fight needs when it begins.</summary>
    public static class UnitAutos
    {
        public static MenuPlace Place() => new MenuPlace(UnitPlaces.Auto, () => new AutoSettingsPage()) { Feature = "AutoSettings" };

        /// <summary>
        /// For whoever begins a fight or saves a team for one: one for each unit, in the same order, as StartBattleRequest.Auto, SetDefenseRequest.Auto
        /// and their like take it. Null: as a new hero has it. It asks the server each time, so another phone's changes count too. No answer is an
        /// RpcException, as from every question.
        /// </summary>
        public static async Task<BattleAuto?[]> ForAsync(GameConnection server, long[] units)
        {
            if (units.Length == 0) return Array.Empty<BattleAuto?>();
            var reply = await server.Service<IAutoSettingsService>().GetAutoSettings(new GetAutoSettingsRequest { UnitIds = units });
            return reply.Units.Select(u => u.Auto).ToArray();
        }
    }
}
