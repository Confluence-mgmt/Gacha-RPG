using Game.Config;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Wallet;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Game.Playtest;

/// <summary>
/// What a tester needs to try everything, for the newest player. It is an order for a gift like one from the admin page, by the same AdminJob: written down in admin_log, given once, and it
/// comes as mail. Energy is nothing that a mail can carry, so it goes straight to the player, in a change of its own through ChangeHandler.
/// This class is in the program of the playtest and nowhere in the real server: GiftTests.TheRealServerHasNoneOfIt.
/// </summary>
internal sealed class Gifts(NpgsqlDataSource database, ChangeHandler changes, AdminJob job, IServiceScopeFactory scopes, TimeProvider clock)
{
    // For whoever tries the game. No player ever gets these, so they are no numbers of the game and not in /config.
    private const int Crystals = 5_000, Gold = 1_000_000, OfEachMaterial = 500, Energy = 500;

    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(20);

    public async Task<(bool Ok, string Words)> GiveAsync(CancellationToken cancel)
    {
        if (await NewestAsync(cancel) is not { } player) return (false, "There is no player yet. Start the game in BlueStacks first, and come back when you see the first page.");

        await using var scope = scopes.CreateAsyncScope();
        var tables = scope.ServiceProvider.GetRequiredService<GameConfig>().Tables;
        var heroes = tables.UnitTable.All.Select(unit => unit.Id).ToArray();
        GiftLine[] lines =
        [
            new(GiftKind.Goods, WalletItems.Crystals, Crystals),
            new(GiftKind.Goods, WalletItems.Gold, Gold),
            .. tables.MaterialTable.All.Select(material => new GiftLine(GiftKind.Goods, material.Id, OfEachMaterial)),
            .. heroes.Select(hero => new GiftLine(GiftKind.Unit, hero, 1)),
        ];
        var order = new GiftOrder(Guid.NewGuid(), player, lines, "Playtest: Gifts");
        // The second yes, which a large gift needs on the page too.
        if ((await job.OrderAsync(AdminWho.Server, order) ?? await job.ConfirmAsync(AdminWho.Server, order.Id)) is { } refused) return (false, $"The gifts could not be sent ({refused}).");

        await changes.RunForJobAsync($"Playtest.Energy.{order.Id}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player, async (change, _) =>
        {
            var (book, store) = (scope.ServiceProvider.GetRequiredService<DailyBook>().Energy, scope.ServiceProvider.GetRequiredService<DailyStore>());
            var state = await store.LoadAsync(change, missions: false);
            if (book.Give(state.Energy ?? book.Start(state.Rank, state.Now), state.Rank, Energy, state.Now).Change is not { } given) return false; // more than anybody can have
            await store.SaveAsync(change, given.After);
            return true;
        }, cancel);

        for (var end = DateTime.UtcNow + MostWait; DateTime.UtcNow < end; await Task.Delay(200, cancel))
            if ((await job.FindAsync(order.Id, cancel))?.State == GiftState.Ended)
                return (true, $"Sent to the newest player: {Crystals:N0} crystals, {Gold:N0} gold, {OfEachMaterial} of each material, {Energy} energy and all {heroes.Length} heroes of this version.\n"
                    + "In the game open the mail (Gifts) and take them. If you do not see them, close the game and open it again.");
        return (false, "The gifts are on their way, but it takes long. Look into the mail of the game in a minute.");
    }

    /// <summary>Who began last and is still there.</summary>
    private async Task<Guid?> NewestAsync(CancellationToken cancel)
    {
        await using var look = database.CreateCommand("SELECT id FROM players p WHERE EXISTS (SELECT FROM logins l WHERE l.player_id = p.id) ORDER BY created_at DESC, id DESC LIMIT 1");
        return await look.ExecuteScalarAsync(cancel) as Guid?;
    }
}
