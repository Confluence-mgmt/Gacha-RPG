using System.Runtime.CompilerServices;
using Game.Config;

namespace Game.Server.Shops;

/// <summary>Keeps the shops of each config, because proving them takes a while. A call gets those of its own config.</summary>
public sealed class ShopShelf(ShopContentOf content, TimeProvider clock, ILogger<ShopShelf> log)
{
    private readonly Lock gate = new();
    private readonly ConditionalWeakTable<GameConfig, ShopsOfConfig> known = [];
    private ShopsOfConfig? newest;

    /// <summary>
    /// A config that goes live while the server runs, and is broken or takes back what players were promised, changes no shop:
    /// the ones before it stay, and the log says so.
    /// </summary>
    /// <exception cref="ArgumentException">The first config is broken, so the server must not start.</exception>
    /// <exception cref="InvalidOperationException">The same: it has something that nobody reads.</exception>
    public ShopsOfConfig Of(GameConfig config)
    {
        lock (gate)
        {
            if (known.TryGetValue(config, out var found)) return found;
            var now = clock.GetUtcNow();
            var (shops, says) = ((ShopsOfConfig?)null, (ShopContent?)null);
            try
            {
                says = content.Config(config);
                shops = new(says, config, now);
                if (newest != null) shops.Shops.CheckFollows(newest.Events, newest.Shops.Ends, now);
                newest = shops;
            }
            catch (Exception e) when (newest != null && e is ArgumentException or InvalidOperationException)
            {
                log.LogCritical(e, "The shops and events of config {Version} do not go live, those before it stay: {Problem}", config.Version, e.Message);
                shops = newest!.ButWithStagesOf(config, says);
            }
            known.Add(config, shops);
            return shops;
        }
    }
}
