using Game.Config;
using Game.Server.Daily;
using Game.Server.Privacy;
using Game.Server.Wallet;
using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <summary>What /config says about friends.</summary>
public sealed record FriendTerms
{
    public required GateRules Gates { get; init; }

    public required FriendRules Friends { get; init; }

    public required FirstBattleRules FirstBattle { get; init; }

    /// <summary>With a row for Friends and one for Guild, or that is closed for everybody.</summary>
    public required AccessTable Access { get; init; }

    public required AgeLimits Ages { get; init; }

    /// <summary>For so long after the last sign of the app a player is online.</summary>
    public required int OnlineMinutes { get; init; }

    /// <summary>For so long after a battle somebody can be asked without a code.</summary>
    public required int MetHours { get; init; }

    /// <summary>So many people from battles are shown, the last ones.</summary>
    public required int MostMet { get; init; }

    /// <summary>What friend_rewards.total can hold.</summary>
    internal const long MostEver = 1_000;

    /// <summary>
    /// The limits stand in social.json. What opens friends and guilds are the unlocks in stages.json, and from which age and up to which band is what
    /// Privacy/ says: else this folder would draw the line somewhere else, or the screen would name another stage than the one that counts.
    /// </summary>
    /// <exception cref="InvalidOperationException">The version is from before these numbers.</exception>
    public static FriendTerms From(GameConfig config)
    {
        var friends = SocialOf(config).Friends;
        var privacy = PrivacyTerms.From(config, DailyRules.From(config));
        // A version from before the ages has no players with an age either, and there everybody is too young.
        var ages = privacy.Ages ?? new() { YoungTeenFrom = 120, OldTeenFrom = 121, AdultFrom = 122, Oldest = 123 };
        return new()
        {
            Gates = new(ages.YoungTeenFrom, StageOf(config), config.Story?.Unlocks.FirstOrDefault(row => row.Feature == UnlockFeature.Guilds)?.Rank ?? int.MaxValue),
            Friends = new()
            {
                MostFriends = friends.MostFriends,
                MostSent = friends.MostSent,
                MostWaiting = friends.MostWaiting,
                RequestDays = friends.RequestDays,
                MostBlocked = friends.MostBlocked,
            },
            FirstBattle = new(new(friends.FirstBattle.Id, friends.FirstBattle.Count), friends.FirstBattlesMost),
            Access = new PrivacyRules(privacy).Access,
            Ages = ages,
            OnlineMinutes = friends.OnlineMinutes,
            MetHours = friends.MetHours,
            MostMet = friends.MostMet,
        };
    }

    internal static SocialNumbers SocialOf(GameConfig config) =>
        config.Social ?? throw new InvalidOperationException($"version {config.Version} is from before social.json");

    /// <summary>The one of the unlocks, or the screen would name another stage than the one that counts. A version without them has none that anybody could win.</summary>
    private static string StageOf(GameConfig config) =>
        config.Story?.Unlocks.FirstOrDefault(row => row.Feature == UnlockFeature.Friends)?.Stage ?? "1-10";

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check(GameConfig config)
    {
        _ = new SocialGates(Gates);
        // The screen shows the whole row, and Social/ reads one part of it.
        foreach (var row in config.Story?.Unlocks ?? [])
        {
            if (row.Feature == UnlockFeature.Friends)
                Need(row is { Stage: { } stage, Chapter: null, Rank: null, Unit: null, Closed: null } && stage == Gates.FriendsStage, "friends open with another stage than the unlocks say, or the unlocks ask for more than a stage");
            if (row.Feature == UnlockFeature.Guilds)
                Need(row is { Rank: { } rank, Stage: null, Chapter: null, Unit: null, Closed: null } && rank == Gates.GuildRank, "guilds open at another rank than the unlocks say, or the unlocks ask for more than a rank");
        }
        _ = new FriendBook(Friends);
        _ = new FirstBattles(FirstBattle);
        _ = new AgeBook(Ages);
        Need(OnlineMinutes is >= 1 and <= 1_440 && MetHours is >= 1 and <= 720 && MostMet >= 1, "a time or limit for friends is too low or endless");
        Need(FirstBattle.MostTotal <= MostEver, "first battles give more in all than the database takes (0010_friends.sql)");
        Need(WalletItems.IsKnown(config, FirstBattle.Each.Item), $"the first battle gives {WalletItems.ForText(FirstBattle.Each.Item)}, which the config does not know");
    }

    /// <summary>Why friends are closed for everybody, one line each. Empty: they are open.</summary>
    internal IEnumerable<string> ClosedBecause(GameConfig config, IPlayersWho who, IStageWinners winners)
    {
        if (who is NobodyKnown) yield return "nothing saves the age of a player yet";
        if (winners is NobodyWon) yield return "nothing saves which stages were won yet";
        if (!config.Tables.StageTable.TryFindById(Gates.FriendsStage, out _)) yield return $"the config has no stage {Gates.FriendsStage}, which opens them";
        if (Access.Ask(Feature.Friends, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), DateTimeOffset.UnixEpoch).Refused == AccessRefusal.Closed)
            yield return "the table of features has no row for them";
    }
}
