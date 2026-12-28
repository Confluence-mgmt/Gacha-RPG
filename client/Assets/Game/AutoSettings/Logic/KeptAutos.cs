using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Quests;

namespace Game.AutoSettings
{
    /// <summary>
    /// What the player set, for the start of a stage. In the Arena and in a raid room the server puts it in by itself.
    /// </summary>
    public sealed class KeptAutos : IAutoSettings
    {
        private Dictionary<long, BattleAuto?> _kept = new Dictionary<long, BattleAuto?>();

        /// <summary>Of the whole box: the team can still change on that page. No answer is an RpcException, as from every question, and leaves what was there.</summary>
        public async Task LoadAsync(MenuDesk desk) =>
            _kept = (await desk.Server.Service<IAutoSettingsService>().GetAutoSettings(new GetAutoSettingsRequest())).Units.ToDictionary(u => u.UnitId, u => u.Auto);

        /// <param name="unit">Its id in the box.</param>
        /// <returns>For StartBattleRequest.Auto, as it is. Null: as a new hero has it.</returns>
        public BattleAuto? Of(long unit) => _kept.TryGetValue(unit, out var auto) ? auto : null;
    }
}
