using Game.Server.Daily;
using Game.Server.Pass;

namespace Game.Economy;

/// <summary>The pass (T-231): points for every mission that is claimed, and each reward of the free row as soon as it is reached. Nobody here has the paid row: nothing sells it.</summary>
public sealed partial class Player
{
    public const string FromThePass = "pass";

    private PassState _pass = new(new Dictionary<string, PassProgress>(StringComparer.Ordinal), new HashSet<PassPlace>());

    private void CountForThePass(MissionState before)
    {
        var book = _rules.Pass;
        if (book.SeasonAt(Now) is not { } season) return;
        var now = _pass.Of(season);
        _pass = _pass with { Seasons = new Dictionary<string, PassProgress>(_pass.Seasons, StringComparer.Ordinal) { [season] = now with { Points = now.Points + book.PointsFor(MissionClaims.Between(before, _missions)) } } };
        var ready = book.Ready(_pass, Now);
        foreach (var reward in ready.Select(book.RewardOf)) Purse.Get(reward.Id!, reward.Count, FromThePass);
        _pass = _pass with { Taken = _pass.Taken.Concat(ready).ToHashSet() };
    }
}
