using Game.Config;
using Game.Server.Privacy;
using Game.Server.Wallet;
using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <summary>What /config will say about friends.</summary>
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
    /// The one place to change when the config has these (T-055). 13, 100 friends, 1-10, rank 15 and 1 crystal up to 100: spec 5.2,
    /// 13.5 and 18.4. The bands: the sample values of Privacy/README.md. 14 days: the ticket. The others are start values of ours.
    /// </summary>
    public static FriendTerms From(GameConfig config) => new()
    {
        Gates = new(MinAge: 13, FriendsStage: "1-10", GuildRank: 15),
        Friends = new() { MostFriends = 100, MostSent = 30, MostWaiting = 50, RequestDays = 14, MostBlocked = 200 },
        FirstBattle = new(new(WalletItems.Crystals, 1), 100),
        Access = new([new(Feature.Friends, AgeBand.YoungTeen), new(Feature.Guild, AgeBand.YoungTeen)], new RegionBook([], TimeSpan.FromDays(3))),
        Ages = new() { YoungTeenFrom = 13, OldTeenFrom = 16, AdultFrom = 18, Oldest = 120 },
        OnlineMinutes = 5,
        MetHours = 24,
        MostMet = 20,
    };

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check(GameConfig config)
    {
        _ = new SocialGates(Gates);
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
