using System.Diagnostics;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Tests.Linking;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Tests.LinkEnding;

/// <summary>A new server brings its tables while the one before it still lets players in.</summary>
[Collection(ServerTests.Name)]
public sealed class MigrationTests(LinkServer world, Xunit.Abstractions.ITestOutputHelper output) : IClassFixture<LinkServer>
{
    private const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;

    /// <summary>
    /// Sign-ins read the links before they take the lock of the player, and other calls the other way round. So no order of the locks is right
    /// for all, and the file must not wait long for one while it holds another. Without its first statement this is red.
    /// </summary>
    [Fact]
    public async Task WhilePlayersSignInAndLink()
    {
        var file = await FileAsync();
        var again = 0;
        var phones = new List<(LinkPhone Phone, string Subject)>();
        for (var i = 0; i < 8; i++) phones.Add(await world.LinkedAsync());
        using var stop = new CancellationTokenSource();
        var calls = Enumerable.Range(0, 8).Select(async one =>
        {
            var done = 0;
            var (phone, subject) = phones[one];
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    if (one % 2 == 0) (await world.SignInAsync(Apple, subject)).Dispose();
                    else
                    {
                        await PostgresFixture.ExecuteAsync(world.Server.Database, "DELETE FROM account_links WHERE player_id = @me AND provider = 'google'", ("me", phone.Id));
                        var other = LinkServer.NewSubject();
                        await phone.LinkAsync(Google, other, await phone.ProveAsync(Apple, subject));
                        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, other));
                    }
                    done++;
                }
                catch (Exception e) when (e is RpcException { Status.Detail: ErrorCodes.TryAgain } or PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected })
                {
                    Interlocked.Increment(ref again); // the app sends it once more, by itself
                }
            }
            return done;
        }).ToArray();

        var stopped = 0;
        var time = Stopwatch.StartNew();
        await using (var source = NpgsqlDataSource.Create(world.Server.Database))
            for (var round = 0; round < 25; round++)
            {
                await Task.Delay(40);
                await using var connection = await source.OpenConnectionAsync();
                await using var transaction = await connection.BeginTransactionAsync();
                await using var run = new NpgsqlCommand(file, connection, transaction) { CommandTimeout = 60 };
                try
                {
                    await run.ExecuteNonQueryAsync();
                }
                catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.DeadlockDetected)
                {
                    stopped++;
                }
            }
        await stop.CancelAsync(); // after the last round, so each one had players beside it
        var ends = await Task.WhenAll(calls.Select(call => Record.ExceptionAsync(() => call)));
        Assert.True(stopped == 0 && ends.All(end => end == null), $"{stopped} of 25 stopped in {time.Elapsed.TotalSeconds:F0} s, {again} calls came again, and {string.Join("; ", ends.OfType<Exception>().Select(end => end.Message))}");
        foreach (var (phone, _) in phones) phone.Dispose();
        output.WriteLine($"{calls.Sum(call => call.Result)} calls, {again} came again, {time.Elapsed.TotalSeconds:F0} s");
        Assert.All(calls, call => Assert.True(call.Result > 0));
    }

    /// <summary>The real file, with other names for what it adds: this database has all of that already, and every round is undone.</summary>
    private static async Task<string> FileAsync()
    {
        var assembly = typeof(ServerApp).Assembly;
        await using var stream = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames().Single(name => name.EndsWith("0033_link_ending.sql", StringComparison.Ordinal)))!;
        using var reader = new StreamReader(stream);
        var file = await reader.ReadToEndAsync();
        foreach (var name in new[] { "asked_at", "signed_in_at", "provider_ended_at", "provider_gone", "link_left" }) file = file.Replace(name, name + "_again", StringComparison.Ordinal);
        return file;
    }
}
