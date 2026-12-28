using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Server.Hosting;
using Game.Server.Linking;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Wallet;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.AccountChoice;

/// <summary>What a player needs to recognise an account. It only reads.</summary>
public sealed class AccountCards(GameConfig config, Fighters fighters, PlayersWho players, IEnumerable<ILeavingAccount> features, IOptions<ServerSettings> server, NameBook names)
{
    /// <param name="command">With @me: the account of the card. In a transaction with one view.</param>
    public async Task<AccountCard> ReadAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel)
    {
        var (rank, played) = await PlayerAsync(command, cancel);
        Balances wallet;
        await using (var read = command(PlayerWallet.AllRows)) wallet = PlayerWallet.ToReply(await PlayerWallet.ReadAsync(read, cancel));
        // The same question that the warning before a deletion asks: whatever a feature sells answers it already.
        var open = (await PrivacyStore.SpendingAsync(command, cancel)).Purchases.Count(purchase => purchase.Step == PurchaseStep.Open);
        var bought = new Losses(wallet.CrystalsPaid, wallet.CrystalsFree, 0, open, false);
        foreach (var feature in features) bought = await feature.LosesAsync(command, bought, cancel);
        var deletion = (await players.ReadAsync(command, player, cancel)).Deletion;
        return new()
        {
            Tag = FriendReplies.Tag(player),
            Rank = rank,
            Units = await StrongestAsync(command, cancel),
            CrystalsPaid = bought.PaidCrystals,
            CrystalsFree = bought.FreeCrystals,
            CrystalsOwed = wallet.CrystalsOwed,
            CardDays = bought.CardDays,
            Ticket = bought.Ticket,
            OpenPayments = bought.OpenPayments,
            HasBought = bought is not { PaidCrystals: 0, CardDays: 0, OpenPayments: 0, Ticket: false },
            LastPlayedMs = played?.ToUnixTimeMilliseconds(),
            Linked = [.. (await LinkDesk.LinksAsync(command, cancel)).Select(link => LoginMaker.ProviderOf(link.Provider))],
            DeletedAtMs = deletion.EndsAt?.ToUnixTimeMilliseconds(),
            Name = await names.OwnAsync(command, player, cancel),
        };
    }

    /// <summary>The app logs in about once a day, and says more often that it is there.</summary>
    private async Task<(int Rank, DateTimeOffset? Played)> PlayerAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT rank, greatest(
                (SELECT max(session_expires_at) - make_interval(hours => @hours) FROM logins WHERE player_id = @me),
                (SELECT seen_at FROM friend_books WHERE player_id = @me))
            FROM players WHERE id = @me
            """);
        read.Parameters.AddWithValue("hours", server.Value.SessionHours);
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? (row.GetInt32(0), row.IsDBNull(1) ? null : row.GetFieldValue<DateTimeOffset>(1)) : throw RefusedException.NotFound();
    }

    /// <summary>By the power that the Arena counts with, as they are now, with what they wear. Each kind once, and as many as go into one battle.</summary>
    private async Task<AccountUnit[]> StrongestAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var (units, items) = (new List<BoxUnit>(), new List<OwnedItem>());
        await using (var read = command(Rows.Units))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel)) units.Add(Rows.Unit(row));
        await using (var read = command(Rows.Items + " AND worn_by IS NOT NULL"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel)) items.Add(Rows.Item(row));
        // A config without an Arena has no such rule. Then what a player can see decides.
        var power = ArenaTerms.From(config).Terms?.Power;
        return [.. units
            .Select(unit => (Unit: unit, Power: power == null ? 0 : power.Of([fighters.Make(config, unit, items, null, 0, 0)])))
            .OrderByDescending(one => one.Power).ThenByDescending(one => one.Unit.State.Tier).ThenByDescending(one => one.Unit.State.Level).ThenBy(one => one.Unit.Id)
            .DistinctBy(one => one.Unit.Unit, StringComparer.Ordinal).Take(config.Combat.Battle.UnitsPerParty)
            .Select(one => new AccountUnit { Unit = one.Unit.Unit, Tier = (int)one.Unit.State.Tier, Level = one.Unit.State.Level, Breaks = one.Unit.State.Breaks })];
    }
}
