using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.ShopScreens;
using Grpc.Core;

namespace Game.Town
{
    /// <summary>
    /// Whether something can be made at the forge or taken at the alchemist that the player has not seen there yet: the red sign of the two houses. It goes with the
    /// visit and comes again for another thing only, so it never stays on for what somebody does not want. It lasts as long as the app runs, for each player apart.
    /// </summary>
    public sealed class TownWaits
    {
        private readonly Dictionary<string, HashSet<string>> _now = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal), _seen = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        /// <summary>He was there since the last answer: whatever the next one has, he has seen it.</summary>
        private readonly HashSet<string> _visited = new HashSet<string>(StringComparer.Ordinal);
        private Guid _player;
        private int _asked;

        public void Visited(string place) => _visited.Add(place);

        public bool In(Guid player, string place) => player == _player && !_visited.Contains(place) && _now.TryGetValue(place, out var now) && !now.IsSubsetOf(Of(_seen, place));

        /// <summary>Two questions that change nothing. Without an answer there is no sign, and no word about it: whoever goes in hears it there.</summary>
        public async Task LoadAsync(MenuDesk desk)
        {
            var (mine, player) = (++_asked, desk.Server.Player);
            var forge = Ask(desk, TownPlaces.Forge, async () =>
                (await desk.Server.Service<IEquipmentService>().GetRecipes()).Recipes.Where(r => r.Open && r.Most > 0).Select(r => r.Recipe));
            var alchemist = Ask(desk, TownPlaces.Alchemist, async () =>
            {
                var shops = new OpenShops();
                await shops.LoadAsync(desk);
                return shops.Exchanges(desk.Now, ends: false).SelectMany(s => s.Lines.Where(l => l.Refused == null).Select(l => s.Shop.Id + "/" + l.Id));
            });
            var made = await forge;
            var taken = await alchemist;
            if (mine != _asked || player != desk.Server.Player) return;
            if (player != _player)
            {
                _now.Clear();
                _seen.Clear();
                _player = player;
            }
            Take(TownPlaces.Forge, made);
            Take(TownPlaces.Alchemist, taken);
        }

        private void Take(string place, HashSet<string>? now)
        {
            if (now == null)
            {
                _now.Remove(place);
                return;
            }
            _now[place] = now;
            // What is gone meanwhile is news when it is there again.
            _seen[place] = _visited.Remove(place) ? now : new HashSet<string>(Of(_seen, place).Intersect(now), StringComparer.Ordinal);
        }

        private static HashSet<string> Of(Dictionary<string, HashSet<string>> things, string place) => things.TryGetValue(place, out var there) ? there : new HashSet<string>();

        private static async Task<HashSet<string>?> Ask(MenuDesk desk, string place, Func<Task<IEnumerable<string>>> ask)
        {
            if (!desk.Player.Loaded || !(MenuPlaces.Find(place) is { } house) || desk.WhyNot(house) != null) return null;
            try { return new HashSet<string>(await ask(), StringComparer.Ordinal); }
            catch (RpcException) { return null; }
        }
    }
}
