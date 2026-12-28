using System.ComponentModel.DataAnnotations;
using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Refunds;

/// <summary>The "Refunds" section of the settings.</summary>
public sealed class RefundsSettings
{
    /// <summary>In the mail that tells a player what a refund took. The mailbox carries none without a thing in it.</summary>
    [Range(1, 1_000)] public int MailGold { get; set; } = 1;
}

internal sealed class RefundsFeature : IFeature
{
    private const string Books = "It belongs to the book of what was paid, and stays with it. It has the number that the store gave the purchase, and the store knows who paid it.";

    private const string Time = "'YYYY-MM-DD HH24:MI:SS'";

    /// <summary>How a refund r that is not settled stands, with p for its payment, which may be missing. For the admin page.</summary>
    internal const string OpenText =
        $"""
        CASE WHEN p.step IS NULL THEN 'Waits: nobody has brought this purchase yet' WHEN p.step <> 1 THEN 'Nothing to take: the purchase gave nothing yet'
            WHEN r.tries = 0 THEN 'Waits to be settled'
            ELSE concat('Not settled after ', r.tries, CASE WHEN r.tries = 1 THEN ' try' ELSE ' tries' END, '. The next one: ', to_char(r.next_at AT TIME ZONE 'UTC', {Time}), ' UTC') END
        """;

    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<RefundsSettings>().BindConfiguration("Refunds").ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<RefundDesk>();
        services.AddSingleton<StoreMoments>();
        services.AddSingleton<RefundJob>();
        services.AddHostedService(s => s.GetRequiredService<RefundJob>());
        services.AddPlayerTables(
            PlayerTable.Stays("refunds", "What the store said about money that went back to you.", Books, ["player_id"],
                Show("store", "Who took the money: 1 Apple, 2 Google."),
                Show("sandbox", "Whether it was only a test without money."),
                Show("key", "The number of the purchase at the store.").NoName(),
                Show("id", "Our random number for it."),
                Show("share", "How much of it was paid back, in thousandths of a percent."),
                Show("pieces_left", "Or how many pieces of it are still paid for."),
                Show("said_at", "When the store said so."),
                Show("turn", "How often it said something else."),
                Show("done_turn", "How much of that we have settled with you."),
                Show("tries", "How often we tried to settle the last of it."),
                Show("next_at", "When we try again, if it did not work."),
                Show("back_since", "Since when money of it is back with you."),
                Show("asked", "No: we gave the money back ourselves, so it does not count for the pause after several refunds."),
                Show("spared_at", "When our support said that it does not count for the pause after several refunds.")),
            PlayerTable.Stays("refund_parts", "The crystals that went back because your money did.", Books, ["player_id"],
                Show("number", "The number of this entry."),
                Show("id", "The number under which your wallet has it."),
                Show("store", "Who took the money: 1 Apple, 2 Google."),
                Show("sandbox", "Whether it was only a test without money."),
                Show("key", "The number of the purchase at the store.").NoName(),
                Show("crystals", "How many went back."),
                Show("taken_at", "When it was."),
                Show("undone_at", "When they came back to you, because the refund was taken back.")));
        services.AddPlayerPanel("Refunds", "Crystals that went back because the store gave the money back. What was already spent is owed: see \"Crystals owed\". What is not settled yet stands first.",
            ["Taken (UTC)", "Store", "What was bought", "Crystals", "Came back (UTC)"],
            $"""
            SELECT number, to_char(taken_at AT TIME ZONE 'UTC', {Time}), concat(CASE store WHEN 1 THEN 'Apple' ELSE 'Google' END, CASE WHEN sandbox THEN ', test' END),
                offer, crystals, to_char(undone_at AT TIME ZONE 'UTC', {Time})
            FROM (
                SELECT r.number, r.taken_at, r.store, r.sandbox, p.offer, r.crystals::text, r.undone_at
                FROM refund_parts r JOIN purchase_payments p USING (store, sandbox, key) WHERE r.player_id = @me
                UNION ALL -- above every number of a part
                SELECT {long.MaxValue / 2} + row_number() OVER (ORDER BY r.said_at, r.id), NULL, r.store, r.sandbox, coalesce(p.offer, p.product), {OpenText}, NULL
                FROM refunds r JOIN purchase_payments p USING (store, sandbox, key) WHERE p.player_id = @me AND r.turn > r.done_turn) every
            WHERE number < @before ORDER BY number DESC LIMIT @most
            """);
    }
}
