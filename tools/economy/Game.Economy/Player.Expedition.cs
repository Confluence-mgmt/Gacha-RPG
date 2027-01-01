namespace Game.Economy;

/// <summary>Heroes who are away (T-232): what ExpeditionService of the server does.</summary>
public sealed partial class Player
{
    /// <summary>The name of the source in the purse.</summary>
    public const string Expedition = "expedition";

    private readonly Dictionary<string, DateTimeOffset> _away = new(StringComparer.Ordinal);

    /// <summary>Opens each chest that is there and sends heroes again at once. Everybody has the six heroes that it takes after the first session.</summary>
    public void VisitExpedition()
    {
        foreach (var place in _rules.Config.Expedition!.Places)
        {
            if (_away.TryGetValue(place.Id, out var back))
            {
                if (Now < back) continue;
                foreach (var reward in place.Rewards) Purse.Get(reward.Id!, reward.Count, Expedition);
                _away.Remove(place.Id);
                Note($"expedition {place.Id}");
            }
            if (Story.Won.Contains(place.After)) _away[place.Id] = Now.AddMilliseconds(place.AwayMs);
        }
    }
}
