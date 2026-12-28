using Game.Contracts;
using Game.Server.Box;
using Game.Server.Privacy;
using Game.Server.Tests.Box;
using Game.Server.Tests.Linking;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.AccountChoice;

/// <summary>What a phone does with the page of the two accounts.</summary>
internal static class ChoicePhones
{
    public const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;

    public static IAccountChoiceService Choices(this LinkPhone phone) => phone.Client.Service<IAccountChoiceService>();

    public static async Task<ChoiceLookRequest> LookRequestAsync(this LinkPhone phone, string subject, LoginProvider provider = Apple, PlayerAgeBand? says = null) =>
        new() { RequestId = Guid.NewGuid(), Login = await phone.ProveAsync(provider, subject), PhoneSays = says };

    public static async Task<ChoiceReply> LookAtBothAsync(this LinkPhone phone, string subject, LoginProvider provider = Apple, PlayerAgeBand? says = null) =>
        await phone.Choices().Look(await phone.LookRequestAsync(subject, provider, says));

    public static ChoiceGoOnRequest GoOnRequest(Guid choice, PlayerAgeBand? says = null) =>
        new() { RequestId = Guid.NewGuid(), ChoiceId = choice, DeviceSecret = TestServer.NewSecret(), PhoneSays = says };

    public static async Task<LinkPhone> GoOnAsync(this LinkPhone phone, LinkServer world, Guid choice, PlayerAgeBand? says = null)
    {
        var request = GoOnRequest(choice, says);
        var reply = await phone.Choices().GoOn(request);
        return new(world, phone.Server, new(reply.PlayerId, request.DeviceSecret, reply.SessionToken));
    }

    public static async Task HasAsync(this LinkPhone phone, long paid, long free, params string[] units)
    {
        await phone.Client.Service<ITestWalletService>().Trade(new() { RequestId = Guid.NewGuid(), Buy = paid, Give = [new() { Item = "crystals", Count = free }] });
        if (units.Length > 0) await BoxSamples.ChangeAsync(phone.Server, phone.Id, (box, change, request) => box.GiveAsync(change, request, "Test.Give", [.. units.Select(unit => Gift.Unit(unit, 0))]));
    }

    /// <summary>As support does it on the admin page.</summary>
    public static async Task CorrectAsync(this LinkPhone phone, AgeBand to) =>
        await ExecuteAsync(phone.Server.Database, "UPDATE privacy_players SET band = @band, correction = correction + 1 WHERE player_id = @me", ("me", phone.Id), ("band", (short)to));

    public static async Task<AgeBand?> BandAsync(this LinkPhone phone) =>
        await ScalarAsync<short>(phone.Server.Database, "SELECT coalesce((SELECT band FROM privacy_players WHERE player_id = @me), -1::smallint)", ("me", phone.Id)) is var band and >= 0 ? (AgeBand)band : null;

    /// <summary>Every row of every table that names one of these, as text with its table in front.</summary>
    public static async Task<string[]> RowsAboutAsync(string database, params Guid[] players)
    {
        await using var source = NpgsqlDataSource.Create(database);
        var tables = new List<string>();
        await using (var read = source.CreateCommand("SELECT quote_ident(tablename) FROM pg_tables WHERE schemaname = 'public'"))
        await using (var row = await read.ExecuteReaderAsync())
            while (await row.ReadAsync()) tables.Add(row.GetString(0));
        var rows = new List<string>();
        foreach (var table in tables)
        {
            await using var read = source.CreateCommand($"SELECT to_jsonb(t)::text FROM {table} t");
            await using var row = await read.ExecuteReaderAsync();
            while (await row.ReadAsync())
                if (row.GetString(0) is var text && players.Any(player => text.Contains(player.ToString(), StringComparison.Ordinal)))
                    rows.Add($"{table}: {System.Text.RegularExpressions.Regex.Replace(text, "\"signed_in_at\": \"[^\"]+\"", "")}"); // each sign-in writes when it was, also one that only looks
        }
        return [.. rows];
    }

    /// <summary>Holds the locks of these players until it is disposed or ends.</summary>
    public static async Task<HeldLocks> HoldAsync(string database, params Guid[] players)
    {
        var source = NpgsqlDataSource.Create(database);
        var connection = await source.OpenConnectionAsync();
        var held = new HeldLocks(source, connection, await connection.BeginTransactionAsync());
        foreach (var player in players) await held.RunAsync("SELECT FROM players WHERE id = @me FOR NO KEY UPDATE", ("me", player));
        return held;
    }
}

internal sealed class HeldLocks(NpgsqlDataSource source, NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
{
    public async Task RunAsync(string sql, params (string Name, object Value)[] values)
    {
        await using var run = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in values) run.Parameters.AddWithValue(name, value);
        await run.ExecuteNonQueryAsync();
    }

    public async Task UntilWaitingAsync(int count)
    {
        await using var look = source.CreateCommand("SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
        var end = DateTime.UtcNow.AddSeconds(60);
        while ((long)(await look.ExecuteScalarAsync())! < count)
        {
            Assert.True(DateTime.UtcNow < end, "nobody waits for the lock");
            await Task.Delay(20);
        }
    }

    public async Task CommitAsync() => await transaction.CommitAsync();

    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        await connection.DisposeAsync();
        await source.DisposeAsync();
    }
}
