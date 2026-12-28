using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.Options;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.StoreNotices;

internal sealed class NoticesFeature : IFeature
{
    private const string Time = "'YYYY-MM-DD HH24:MI:SS'";

    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<NoticeSettings>().BindConfiguration("StoreNotices").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IValidateOptions<NoticeSettings>, NoticeSettings.Check>();
        services.AddSingleton<AppleNotices>();
        services.AddSingleton<GoogleNotices>();
        services.AddSingleton<NoticeJob>();
        services.AddHostedService(s => s.GetRequiredService<NoticeJob>());
        services.AddSingleton<CatchUpJob>();
        services.AddHostedService(s => s.GetRequiredService<CatchUpJob>());
        services.AddSingleton<GoogleNoticeJob>();
        services.AddHostedService(s => s.GetRequiredService<GoogleNoticeJob>());
        services.AddSingleton<AppleDoor>();
        services.AddHostedService(s => s.GetRequiredService<AppleDoor>());
        services.AddPlayerTables(
            PlayerTable.Removed("store_notices", "What the store told us about your purchases.", ["player_id"],
                Show("number", "The number of this entry."),
                Show("store", "Who told it: 1 Apple, 2 Google."),
                Show("id", "The number that the store gave it."),
                Show("kind", "What the store calls it."),
                Show("detail", "What else it said, such as the number of the order."),
                Show("sandbox", "Whether it was only a test without money."),
                Show("key", "The number of the purchase at the store."),
                Show("start_id", "Which beginning of a purchase it named."),
                Show("is_question", "Whether the store asked something about it. We tell the stores nothing about how you play."),
                Show("said_at", "When the store said it."),
                Show("kept_at", "When it reached us."),
                Show("tries", "How often we tried to handle it."),
                Show("next_at", "When we would have tried again."),
                Show("done_at", "When we had handled it.")),
            PlayerTable.NotAboutPlayers("store_marks", "Up to when we have asked the stores for what we missed. While it asks for one player after the other, it holds the number of the last one.", "after_id"));
        services.AddPlayerPanel("Questions of the stores", "Before a refund Apple asks how much the player has used, and Google asks for a review of a chargeback. We answer neither. This is only to know of them.",
            ["Asked (UTC)", "Store", "What", "More", "What was bought"],
            $"""
            SELECT n.number, to_char(n.said_at AT TIME ZONE 'UTC', {Time}), concat(CASE n.store WHEN 1 THEN 'Apple' ELSE 'Google' END, CASE WHEN n.sandbox THEN ', test' END),
                n.kind, n.detail, coalesce((SELECT p.offer FROM purchase_payments p WHERE p.store = n.store AND p.key = n.key AND p.sandbox IS NOT DISTINCT FROM n.sandbox),
                    (SELECT s.offer FROM purchase_starts s WHERE s.id = n.start_id))
            FROM store_notices n WHERE n.player_id = @me AND n.is_question AND n.number < @before ORDER BY n.number DESC LIMIT @most
            """);
    }
}
