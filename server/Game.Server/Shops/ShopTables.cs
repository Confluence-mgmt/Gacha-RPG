using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Shops;

/// <summary>What the export shows of the tables of 0013_shops.sql, and what becomes of them when an account is deleted.</summary>
internal static class ShopTables
{
    private const string History = "It can only be added to, so that nobody can change it later, and what you were given is counted from it. It stays without your logins, under the number of the account.";

    public static PlayerTable[] All { get; } =
    [
        PlayerTable.Stays("shop_purchases", "What you bought in the shops with things that you had earned.", History, ["player_id"],
            Show("id", "Your own count of purchases."),
            Show("request_id", "The random number of the tap."),
            Show("shop", "The shop, by its name in the game.").NoName(),
            Show("line", "The offer, by its name in the game.").NoName(),
            Show("seen", "A check sum of the offer that you were shown.").NoName(),
            Show("day", "The day of the game."),
            Show("count", "How often you bought it at once."),
            Show("bought_before", "How often before."),
            Show("costs", "What you paid.").NoName(),
            Show("gives", "What you got.").NoName(),
            Show("created_at", "When you did it.")),
        PlayerTable.Removed("event_fights", "What your fights earn from events.", ["player_id"],
            Show("fight_id", "The random number of the fight."),
            Show("stage", "The stage, by its name in the game."),
            Show("earns", "What a win gives you."),
            Show("began_at", "When the fight began."),
            Show("paid_at", "When you won it, if you did.")),
        PlayerTable.Stays("event_leftovers", "Currency of events that was turned into something else after the shop had closed.", History, ["player_id"],
            Show("event", "The event, by its name in the game.").NoName(),
            Show("day", "The day on which it was done."),
            Show("request_id", "A number made from the event, the day and your account, so that it is done once."),
            Show("took", "What was taken.").NoName(),
            Show("took_count", "How much of it."),
            Show("gave", "What you got.").NoName(),
            Show("gave_count", "How much of it."),
            Show("mail_id", "The number of the mail that brought it."),
            Show("created_at", "When it was done.")),
        PlayerTable.NotAboutPlayers("event_books", "Which events there were and when their shops close, the same for everybody."),
    ];
}
