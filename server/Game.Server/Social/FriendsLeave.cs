using Game.Server.Data;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Social;

/// <summary>What becomes of friends when an account is deleted. See README.md of Privacy/ and of this folder.</summary>
internal sealed class FriendsLeave(PlayerFriends friends) : ILeavingAccount
{
    private const string Number = "A number that only the app needs.";
    private const string Other = "Another person.";

    public static PlayerTable[] Tables { get; } =
    [
        PlayerTable.Removed("friend_books", "Your friend code.", ["player_id"],
            Show("code", "The code with which others can ask you."),
            Show("seen_at", "The last sign of the app on your phone.")),
        PlayerTable.Removed("friendships", "Your friends, one entry for each.", ["low", "high"],
            Hide("id", Number),
            Show("since", "Since when you are friends.")),
        PlayerTable.Removed("friend_requests", "Whom you asked to be your friend.", ["from_id"],
            Hide("id", Number),
            Hide("code", "The friend code of another person."),
            Show("asked_at", "When you asked."),
            Hide("hidden", "A mark for our own work, about the other person."),
            Hide("dead", "A mark for our own work, about the other person."),
            Show("taken", "Whether you took it back.")) with { AlsoRemovedBy = ["to_id"] },
        PlayerTable.Removed("friend_blocks", "Whom you blocked.", ["player_id"],
            Hide("id", Number),
            Show("blocked_at", "When you blocked somebody.")) with { AlsoRemovedBy = ["other_id"] },
        PlayerTable.Removed("friend_met", "The people whom you fought together with.", ["player_id"],
            Hide("id", Number),
            Hide("other_id", Other).KeptByOthers(), // else the first battle with somebody could be paid a second time
            Show("met_at", "When you last fought together."),
            Show("paid", "Whether you got something for the first time.")),
        PlayerTable.Removed("friend_rewards", "What you got for first battles together.", ["player_id"],
            Show("total", "All of it together.")),
    ];

    public string Ends => ILeavingAccount.Friendships;

    public Task AskedAsync(Change change) => friends.AccountLeavesAsync(change);
}
