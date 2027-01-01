namespace Game.Config.Validator;

/// <summary>expedition.json: what heroes bring while the player is away.</summary>
internal sealed partial class LinkCheck
{
    [Check]
    private void Expedition()
    {
        var places = config.Expedition!.Places;
        // A version from before the story has none to win: there everything that waits for it is closed.
        var hasStory = tables.StageTable.All.Any(stage => stage.Story != null);
        foreach (var place in places)
        {
            Need("expedition", place.Id, tables.StageTable.TryFindById(place.After, out var stage) && (stage.Story != null || !hasStory), $"the stage of the story \"{place.After}\"");
            foreach (var reward in place.Rewards)
            {
                CheckReward("expedition", place.Id, reward);
                // The crystals of a month are counted to the piece (spec 11.3), and an expedition is no part of that budget.
                if (reward.Id is { } id && id.StartsWith("crystals", StringComparison.Ordinal)) Bad("expedition", place.Id, "gives crystals, and only gold and material may come from an expedition");
            }
            Once("expedition", place.Id, place.Rewards.Select(reward => reward.Id ?? ""));
        }
    }
}
