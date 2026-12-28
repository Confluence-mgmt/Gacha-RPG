using System.Buffers.Text;
using System.Security.Cryptography;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Linking;

/// <summary>For whom a one-time number is: a player, or a phone that has no account yet.</summary>
public sealed record NumberFor
{
    private NumberFor(Guid? player, byte[]? device) => (Player, Device) = (player, device);

    internal Guid? Player { get; }

    internal byte[]? Device { get; }

    public static NumberFor ThisPlayer(Guid player) => new(player, null);

    /// <param name="secretHash">As in logins. What is saved is not the same, so the two cannot be laid side by side.</param>
    public static NumberFor NewPhone(byte[] secretHash) => new(null, SHA256.HashData([.. "linking-device"u8, .. secretHash]));
}

/// <summary>
/// The one-time numbers: makes them, lets each be used by one request, and clears away the old ones, and with them the kept logins that ran out (<see cref="LinkDesk"/>). A number is used in a transaction of
/// its own, before the change it is for: so it is used up also when that is refused or finds no account. The clock of the database
/// decides, for all servers alike.
/// </summary>
[WritingJob("A number gives a player nothing, and a kept login that ran out opens nothing. Making one twice makes two that both run out, and using one twice works only for the same request.")]
public sealed class LinkNumbersJob(NpgsqlDataSource database, IOptions<LinkingSettings> settings, ILogger<LinkNumbersJob> log) : BackgroundService
{
    private const int NumberBytes = 32;
    private const int Bite = 5000;

    private static readonly TimeSpan TidyEvery = TimeSpan.FromMinutes(10);

    /// <returns>The number, and until when it is good.</returns>
    internal async Task<(string Number, DateTimeOffset EndsAt)> MakeAsync(LoginMaker maker, NumberFor who, CancellationToken cancel)
    {
        var number = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(NumberBytes));
        return (number, await WriteAsync(async command =>
        {
            if (who.Player is { } player) await NeedAccountAsync(command, player, cancel);
            await using var make = command(
                """
                INSERT INTO link_numbers (number_hash, provider, player_id, device, ends_at)
                VALUES (@number, @provider, @player, @device, now() + make_interval(mins => @minutes)) RETURNING ends_at
                """);
            Name(make, maker, number, who);
            make.Parameters.AddWithValue("minutes", settings.Value.NumberMinutes);
            return new DateTimeOffset((DateTime)(await make.ExecuteScalarAsync(cancel))!);
        }, cancel));
    }

    /// <param name="request">The hash of the one request. The same one again is let through: it is a repeat after a lost answer.</param>
    /// <returns>False: it is unknown, too old, for somebody or something else, or another request has used it.</returns>
    internal Task<bool> UseAsync(LoginMaker maker, string number, NumberFor who, byte[] request, CancellationToken cancel) => WriteAsync(async command =>
    {
        // One statement: two requests at one moment meet at the row, and the second one sees who was first.
        await using var use = command(
            """
            UPDATE link_numbers SET used_by = @request
            WHERE number_hash = @number AND provider = @provider AND player_id IS NOT DISTINCT FROM @player AND device IS NOT DISTINCT FROM @device
                AND ends_at > now() AND (used_by IS NULL OR used_by = @request)
            """);
        Name(use, maker, number, who);
        use.Parameters.AddWithValue("request", request);
        return await use.ExecuteNonQueryAsync(cancel) == 1;
    }, cancel);

    /// <summary>
    /// After each sign-in: when it was, and that the link lives at the provider again if it had ended there before. In a transaction of its own, because it
    /// touches a row of links and holds no player's lock: with the number in hand as well it could wait in a circle with an account that goes.
    /// </summary>
    internal Task<string?> LivesThereAsync(ProvenLogin login, bool isNow, CancellationToken cancel) => WriteAsync(command => LinkDesk.LivesThereAsync(command, login, isNow, cancel), cancel);

    /// <summary>After a code of which nobody knows what became of it.</summary>
    internal Task MayLiveThereAsync(ProvenLogin login, DateTimeOffset now, CancellationToken cancel) => WriteAsync(async command =>
    {
        await LinkDesk.MayLiveThereAsync(command, login, now, cancel);
        return true;
    }, cancel);

    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        int total = 0, count;
        do
        {
            total += count = await WriteAsync(async command =>
            {
                await using var delete = command(
                    "DELETE FROM link_numbers WHERE number_hash IN (SELECT number_hash FROM link_numbers WHERE ends_at <= now() ORDER BY ends_at LIMIT @bite FOR UPDATE SKIP LOCKED)");
                delete.Parameters.AddWithValue("bite", Bite);
                return await delete.ExecuteNonQueryAsync(cancel);
            }, cancel);
        }
        while (count == Bite);
        do total += count = await WriteAsync(command => LinkDesk.ForgetKeptAsync(command, Bite, cancel), cancel);
        while (count >= Bite); // it counts by players, and one can have several
        return total;
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var again = new PeriodicTimer(TidyEvery);
        try
        {
            while (await again.WaitForNextTickAsync(stop))
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Old one-time numbers and kept logins could not be cleared away. Next try in {Minutes} minutes", TidyEvery.TotalMinutes);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>
    /// Nothing is written for an account that is gone (0015_privacy.sql). A deletion holds the player's lock, so wait for it, and only then
    /// look: a trigger alone would not see one that is not committed yet. Two statements, because one sees only what was there when it began.
    /// </summary>
    private static async Task NeedAccountAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel)
    {
        await using (var wait = command("SELECT FROM players WHERE id = @player FOR SHARE"))
        {
            wait.Parameters.AddWithValue("player", player);
            await wait.ExecuteNonQueryAsync(cancel);
        }
        await using var look = command("SELECT EXISTS (SELECT FROM logins WHERE player_id = @player)");
        look.Parameters.AddWithValue("player", player);
        if (!(bool)(await look.ExecuteScalarAsync(cancel))!) throw RefusedException.NotLoggedIn();
    }

    private static void Name(NpgsqlCommand command, LoginMaker maker, string number, NumberFor who)
    {
        command.Parameters.AddWithValue("number", SHA256.HashData([.. "linking-number"u8, .. System.Text.Encoding.UTF8.GetBytes(number)])); // not the nonce, which the provider sees
        command.Parameters.AddWithValue("provider", maker.Name);
        command.Parameters.AddWithValue("player", NpgsqlDbType.Uuid, (object?)who.Player ?? DBNull.Value);
        command.Parameters.AddWithValue("device", NpgsqlDbType.Bytea, (object?)who.Device ?? DBNull.Value);
    }

    private async Task<T> WriteAsync<T>(Func<Func<string, NpgsqlCommand>, Task<T>> work, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        var done = await work(sql => new(sql, connection, transaction));
        await transaction.CommitAsync(cancel);
        return done;
    }
}
