using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class ConfigArchiveTests(PostgresFixture postgres)
{
    // With letters that are more than one byte, and a line that looks like the start of another file.
    private static readonly (string Name, string Value) Other =
        TestConfig.With(("growth", "{ \"materials\": [{ \"id\": \"ma_01\", \"unearnable\": \"Tür \U0001F511\\nshop 12\" }], \"steps\": [] }"));

    [Fact]
    public async Task KeepsTheBytesThatWereHashedOnce()
    {
        var database = await postgres.NewDatabaseAsync();
        var servers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => TestServer.StartAsync(database, Other))));
        var hash = servers[0].Services.GetRequiredService<ServerConfig>().LiveHash;
        foreach (var server in servers) await server.DisposeAsync();

        Assert.Equal(1, await ScalarAsync<long>(database, "SELECT count(*) FROM config_contents"));
        var content = await ScalarAsync<byte[]>(database, "SELECT content FROM config_contents");
        Assert.Equal(hash.ToArray(), SHA256.HashData(content));
        Assert.Contains("Tür \U0001F511", Encoding.UTF8.GetString(content));
        Assert.Contains(hash.ToString(), await ScalarAsync<string>(database, "SELECT encode(content_hash, 'hex') FROM config_versions"));
    }

    /// <summary>A server from before the table of contents may have published the version already.</summary>
    [Fact]
    public async Task ContentIsAddedToAVersionThatHasNone()
    {
        var database = await postgres.NewDatabaseAsync();
        await using (await TestServer.StartAsync(database)) { }
        await ExecuteAsync(database, "ALTER TABLE config_contents DISABLE TRIGGER append_only; DELETE FROM config_contents; ALTER TABLE config_contents ENABLE ALWAYS TRIGGER append_only");

        await using (await TestServer.StartAsync(database)) { }

        Assert.Equal((1L, 1L), (await ScalarAsync<long>(database, "SELECT count(*) FROM config_contents"), await ScalarAsync<long>(database, "SELECT count(*) FROM config_versions")));
    }

    [Fact]
    public async Task FindsAnOldOneAfterARestart()
    {
        var database = await postgres.NewDatabaseAsync();
        ContentHash old;
        string version;
        await using (var before = await TestServer.StartAsync(database, Other))
        {
            old = before.Services.GetRequiredService<ServerConfig>().LiveHash;
            version = Game.Config.ConfigFiles.FromFolder(Other.Value).OfFights().Version; // the news are not kept with it: they change no fight
        }
        await using var server = await TestServer.StartAsync(database);
        var archive = server.Services.GetRequiredService<ConfigArchive>();

        var found = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => archive.GetAsync(old, default)));

        Assert.All(found, one => Assert.Same(found[0], one));
        Assert.Equal(version, found[0].Version);
        Assert.Equal("Tür \U0001F511\nshop 12", found[0].Tables.MaterialTable.FindById("ma_01").Unearnable);
        var live = server.Services.GetRequiredService<ServerConfig>();
        Assert.NotEqual(old, live.LiveHash);
        Assert.Same(live.Live, await archive.GetAsync(live.LiveHash, default)); // asking for an old one makes nothing live
    }

    public static TheoryData<string> Unreadable => new("", "nothing like it", "shop 5\n{}", "shop x\n{}", "shop 2\n{}shop 2\n{}", "growth 1\n{", "no_such_file 2\n{}");

    [Theory]
    [MemberData(nameof(Unreadable))]
    public async Task AnUnreadableOneSaysSo(string content)
    {
        var hash = await StoreAsync(postgres.Shared, content);
        var gone = await Assert.ThrowsAsync<ConfigGoneException>(() => postgres.Server.Services.GetRequiredService<ConfigArchive>().GetAsync(hash, default));
        Assert.Contains(hash.ToString(), gone.Message);
    }

    /// <summary>Found in the review of T-055: it could be read and played, and then nobody could say what the win gives, at each try anew.</summary>
    [Fact]
    public async Task OneThatCannotSayWhatAWinGivesIsGoneToo()
    {
        var database = await postgres.NewDatabaseAsync();
        await using (await TestServer.StartAsync(database, Other)) { }
        var content = await ScalarAsync<byte[]>(database, "SELECT content FROM config_contents");
        var files = ServerConfig.FilesOf(content);
        var drops = Game.Config.ConfigLoader.Parse(files, "drops");
        Assert.True(drops.Remove("rules"));
        files = files.With("drops", drops.ToString());
        var hash = await StoreAsync(database, Encoding.UTF8.GetString(ServerConfig.ContentOf(files)));
        await using var server = await TestServer.StartAsync(database);
        var gone = await Assert.ThrowsAsync<ConfigGoneException>(() => server.Services.GetRequiredService<ConfigArchive>().GetAsync(hash, default));
        Assert.Contains("before drops.json had rules", gone.InnerException!.Message);
    }

    [Fact]
    public async Task OneThatWasNeverThereSaysSo() => await Assert.ThrowsAsync<ConfigGoneException>(() =>
        postgres.Server.Services.GetRequiredService<ConfigArchive>().GetAsync(new(SHA256.HashData("never"u8)), default));

    /// <summary>Good files, but not those that belong to the hash. Only a damaged database could do that.</summary>
    [Fact]
    public async Task ContentIsCheckedAgainstItsHash()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database);
        var wrong = SHA256.HashData("another one"u8);
        await ExecuteAsync(database,
            """
            ALTER TABLE config_contents DROP CONSTRAINT config_contents_check;
            INSERT INTO config_contents (content_hash, content) SELECT @wrong, content FROM config_contents
            """, ("wrong", wrong));

        var gone = await Assert.ThrowsAsync<ConfigGoneException>(() => server.Services.GetRequiredService<ConfigArchive>().GetAsync(new(wrong), default));
        Assert.IsType<FormatException>(gone.InnerException);
    }

    /// <summary>A newer server wrote it in a way that this one does not know yet. Nothing is lost: the newer server can read it.</summary>
    [Fact]
    public async Task OneFromANewerServerIsNotGone()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database);
        var hash = await StoreAsync(database, "of tomorrow");
        await ExecuteAsync(database, "INSERT INTO config_versions (version, content_hash) VALUES (2, @hash)", ("hash", hash.ToArray()));

        var refused = await Assert.ThrowsAsync<RefusedException>(() => server.Services.GetRequiredService<ConfigArchive>().GetAsync(hash, default));
        Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain), (refused.Status, refused.Message));
    }

    [Theory]
    [InlineData("UPDATE config_contents SET stored_at = now()", PostgresErrorCodes.RestrictViolation)]
    [InlineData("DELETE FROM config_contents", PostgresErrorCodes.RestrictViolation)]
    [InlineData("TRUNCATE config_contents CASCADE", PostgresErrorCodes.RestrictViolation)]
    [InlineData("INSERT INTO config_contents (content_hash, content) VALUES (sha256('a'), 'b')", PostgresErrorCodes.CheckViolation)]
    public async Task NothingInItCanChange(string sql, string code) =>
        Assert.Equal(code, (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(postgres.Shared, sql))).SqlState);

    internal static async Task<ContentHash> StoreAsync(string database, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        await ExecuteAsync(database, "INSERT INTO config_contents (content_hash, content) VALUES (sha256(@content), @content) ON CONFLICT DO NOTHING", ("content", bytes));
        return new(SHA256.HashData(bytes));
    }
}
