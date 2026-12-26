namespace Game.Config.Validator;

/// <summary>player_ranks.json. The rules stand beside the table, because the server makes its steps from the same code.</summary>
internal sealed partial class LinkCheck
{
    [Check]
    private void PlayerRanks()
    {
        foreach (var problem in config.Ranks!.Problems()) Bad("player_ranks", "rules", problem);
    }
}
