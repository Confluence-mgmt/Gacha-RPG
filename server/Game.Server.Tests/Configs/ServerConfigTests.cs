using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class ServerConfigTests(PostgresFixture postgres)
{
    private const string OneMaterial = """{ "materials": [{ "id": "ma_01", "unearnable": "test" }], "steps": [] }""";

    [Theory]
    [InlineData("growth", "{", "growth.json")]
    [InlineData("shop", """{ "currencies": [{ "id": "Not An Id" }], "shops": [] }""", "shop.json")]
    [InlineData("shop", """{ "currencies": [{ "id": "crystals_paid" }], "shops": [] }""", "crystals_paid")]
    [InlineData("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "ma_01" }], "shops": [] }""", "ma_01", "growth", OneMaterial)]
    [InlineData("growth", """{ "materials": [{ "id": "gold", "unearnable": "test" }], "steps": [] }""", "gold")]
    public async Task BadConfigRefused(string file, string text, string named, string? alsoFile = null, string? alsoText = null)
    {
        var database = await postgres.NewDatabaseAsync();
        var bad = alsoFile is null ? TestConfig.With((file, text)) : TestConfig.With((file, text), (alsoFile, alsoText!));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, bad));

        Assert.Contains(named, e.Message);
        Assert.Contains("is not good", e.Message);
        Assert.Equal(0, await ScalarAsync<long>(database, "SELECT count(*) FROM pg_tables WHERE schemaname = 'public'"));
    }

    [Fact]
    public void NoConfigNoStart()
    {
        var e = Assert.Throws<InvalidOperationException>(() => ServerApp.Build([], b => b.Configuration.AddInMemoryCollection(
            [new(ServerApp.DatabaseVariable, "Host=/nowhere"), new("Game:ConfigFolder", "no-such-folder")])));
        Assert.Contains("no-such-folder", e.Message);
    }

    [Fact]
    public async Task AnswersItsVersion()
    {
        var database = await postgres.NewDatabaseAsync();
        var other = TestConfig.With(("growth", OneMaterial));

        var first = await StartAndAsk(database);
        Assert.Equal(1, first.Version);
        // So a published version can be found from the version a battle carries.
        Assert.StartsWith(TestConfig.Quiet.Version, first.ContentHash);
        Assert.Equal(64, first.ContentHash.Length);

        Assert.Equal(first, await StartAndAsk(database)); // a restart is no new version
        var second = await StartAndAsk(database, other);
        Assert.Equal(2, second.Version);
        Assert.NotEqual(first.ContentHash, second.ContentHash);
        Assert.Equal((3, first.ContentHash), await StartAndAsk(database)); // going back is one, so the number only ever goes up
    }

    /// <summary>/config as it is, nothing replaced: the server starts with the real fight.</summary>
    [Fact]
    public async Task StartsWithTheShippedFight()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), ("Game:ConfigFolder", TestConfig.Folder));
        var live = server.Services.GetRequiredService<ServerConfig>().Live;
        Assert.Equal(TestConfig.Shipped.Version, live.Version);
        Assert.Equal(3, live.Tables.StageTable.FindById("fire_giant_advanced").Waves.Count);
        Assert.Equal("fire_giant_advanced", live.Tables.StageTable.FindById("fire_giant_advanced").Waves[2].Enemies.Single().Boss);
    }

    /// <summary>TestConfig empties the enemies for a test with its own skills, but never what the test brings itself.</summary>
    [Fact]
    public void ATestKeepsTheEnemiesItBrings()
    {
        const string none = """{ "skills": [] }""", stages = """{ "stages": [{ "id": "of_the_test" }] }""", enemies = """{ "enemies": [{ "id": "of_the_test" }] }""";
        Game.Config.ConfigFiles Made(params (string, string)[] changes) => Game.Config.ConfigFiles.FromFolder(TestConfig.With(changes).Value);

        var own = Made(("stages", stages), ("skills", none), ("enemies", enemies));
        Assert.Equal((stages, enemies), (own.Text("stages"), own.Text("enemies")));
        Assert.DoesNotContain("fire_giant_advanced", own.Text("bosses"));
        var units = """{ "units": [{ "id": "of_the_test" }] }""";
        Assert.Equal(units, Made(("units", units), ("shop", """{ "currencies": [], "shops": [] }""")).Text("units"));
        Assert.Equal(TestConfig.Shipped.Text("stages"), Made(("growth", OneMaterial)).Text("stages"));
        Assert.Equal(TestConfig.Shipped.Text("units"), Made(("growth", OneMaterial)).Text("units"));
    }

    [Fact]
    public async Task ServersThatStartTogetherPublishOnce()
    {
        var database = await postgres.NewDatabaseAsync();
        var servers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => TestServer.StartAsync(database))));
        foreach (var server in servers) await server.DisposeAsync();
        Assert.Equal(1, await ScalarAsync<long>(database, "SELECT count(*) FROM config_versions"));
    }

    /// <summary>The other server has published but not yet committed. Without the lock this one would not know and take the same number.</summary>
    [Fact]
    public async Task WaitsForAServerThatIsPublishing()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var source = Database.OpenForMigrations(database);
        Migrator.Run(source);
        await using var other = new NpgsqlConnection(database);
        await other.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using (var publish = new NpgsqlCommand("INSERT INTO config_versions (version, content_hash) VALUES (1, @hash)", other, transaction))
        {
            publish.Parameters.AddWithValue("hash", ServerConfig.Hash(TestConfig.Shipped));
            await publish.ExecuteNonQueryAsync();
        }

        var publishing = Task.Run(() => ServerConfig.Load("config").Publish(source));
        while (!publishing.IsCompleted && await ScalarAsync<long>(database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0)
            await Task.Delay(20);
        Assert.False(publishing.IsCompleted, "it did not wait: " + publishing.Exception);
        await transaction.CommitAsync();
        await publishing;

        Assert.Equal(1, await ScalarAsync<long>(database, "SELECT count(*) FROM config_versions"));
    }

    [Fact]
    public void FeaturesGetTheLiveConfig()
    {
        using var call = postgres.Server.Services.CreateScope();
        Assert.Same(
            postgres.Server.Services.GetRequiredService<ServerConfig>().Live,
            call.ServiceProvider.GetRequiredService<Game.Config.GameConfig>());
    }

    private static async Task<(int Version, string ContentHash)> StartAndAsk(string database, params (string, string)[] settings)
    {
        await using var server = await TestServer.StartAsync(database, settings);
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        var reply = await phone.Player.GetConfigVersion();
        return (reply.Version, reply.ContentHash);
    }
}
