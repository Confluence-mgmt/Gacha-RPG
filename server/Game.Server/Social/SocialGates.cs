using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <param name="Age">In years, from the answer to the age question. Null: not known, and that counts as too young.</param>
public sealed record GatePlayer(int? Age, int Rank, IReadOnlySet<string> WonStages);

public enum GateRefusal
{
    TooYoung, StageNotWon, RankTooLow,
    /// <summary>The other player. Says no more, because a stranger must not learn that somebody is a child.</summary>
    OtherCannot,
}

/// <summary>Who may have friends or a guild at all. Null as the answer: go on.</summary>
public sealed class SocialGates
{
    private readonly GateRules rules;

    /// <exception cref="ArgumentException">The rules are nonsense.</exception>
    public SocialGates(GateRules rules)
    {
        Need(rules.MinAge >= 1 && rules.GuildRank >= 1 && !string.IsNullOrWhiteSpace(rules.FriendsStage), "an age, rank or stage is missing");
        this.rules = rules;
    }

    public GateRefusal? Friends(GatePlayer player) =>
        TooYoung(player) ? GateRefusal.TooYoung : player.WonStages.Contains(rules.FriendsStage) ? null : GateRefusal.StageNotWon;

    public GateRefusal? Friends(GatePlayer player, GatePlayer other) => Friends(player) ?? (Friends(other) == null ? null : GateRefusal.OtherCannot);

    public GateRefusal? Guild(GatePlayer player) =>
        TooYoung(player) ? GateRefusal.TooYoung : player.Rank >= rules.GuildRank ? null : GateRefusal.RankTooLow;

    public GateRefusal? Guild(GatePlayer player, GatePlayer other) => Guild(player) ?? (Guild(other) == null ? null : GateRefusal.OtherCannot);

    private bool TooYoung(GatePlayer player) => player.Age is not { } age || age < rules.MinAge;
}
