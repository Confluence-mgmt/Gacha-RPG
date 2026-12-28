using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.PurchaseDesks;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Wallet;

internal sealed class WalletFeature : IFeature
{
    private const string Because = "It is the book of the refunds and can only be added to. Nobody has to pay it any more.";

    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<PlayerWallet>();
        services.AddHostedService<LedgerProof>();
        services.AddPlayerPanel("Crystals owed", "What the player owes after a refund, the newest first: the first line says how many now. New crystals pay it before anything else.",
            ["When (UTC)", "Change", "Owed afterwards", "Why", "Request"],
            """
            SELECT id, to_char(created_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS'), to_char(change, 'SG999999999999999999FM'), balance_after::text, reason, request_id::text
            FROM crystals_owed_ledger WHERE player_id = @me AND id < @before ORDER BY id DESC LIMIT @most
            """);
        services.AddDailyNumber(new("crystals_owed", "Crystals owed", $"What all players together owe, because it was spent before their money went back. Without accounts that test and accounts that are gone. {PurchaseNumbers.AsCounted}",
            $"""
            SELECT '', (SELECT coalesce(sum(amount), 0)::bigint FROM crystals_owed o WHERE NOT {PurchaseNumbers.IsTester("o.player_id")}
                AND NOT EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = o.player_id AND d.gone_at IS NOT NULL)), NULL::bigint {PurchaseNumbers.OnlyOnce}
            """));
        // The wallet and its ledger were there before there was a place to say it: Privacy/TablesBefore.cs.
        services.AddPlayerTables(
            PlayerTable.Stays("crystals_owed", "Crystals that you owe, because they were spent before their price was paid back to you.", "It is the sum of its history. Nobody has to pay it any more.", ["player_id"],
                Show("amount", "How many you owe.")),
            PlayerTable.Stays("crystals_owed_ledger", "How what you owe came about, and what paid it.", Because, ["player_id"],
                Show("id", "The number of this entry."),
                Show("created_at", "When it was."),
                Show("change", "How many more you owed, or how many were paid."),
                Show("balance_after", "How many you owed afterwards."),
                Show("reason", "The part of the game that did it.").NoName(),
                Show("request_id", "The random number of the call that did it.")),
            PlayerTable.Stays("crystals_taken_back", "Crystals that were taken back after a refund.", Because, ["player_id"],
                Show("id", "The number of this entry."),
                Show("taken_at", "When it was."),
                Show("count", "How many altogether."),
                Show("paid", "How many bought ones of them."),
                Show("free", "How many free ones of them."),
                Show("owed", "How many you then owed, because they were already spent."),
                Show("after_entry", "After which entry in the history of your wallet it happened."),
                Show("reason", "The part of the game that did it.").NoName(),
                Show("request_id", "The random number of the call that did it."),
                Show("undone_at", "When it was undone, because the refund was.")));
    }
}
