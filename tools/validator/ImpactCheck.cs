namespace Game.Config.Validator;

/// <summary>impact.json. The rules stand beside the table.</summary>
internal sealed partial class LinkCheck
{
    private void Impact()
    {
        foreach (var problem in config.Impact!.Problems(config.Combat.CutIn)) Bad("impact", "rules", problem);
    }
}
