using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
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
    [InlineData("shop", """{ "currencies": [{ "id": "crystals_owed" }], "shops": [] }""", "crystals_owed")]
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

    /// <summary>One for each feature that builds its rules at the start. Refused before the first look at the database, so none of them ever gets a number.</summary>
    [Theory]
    [InlineData("missions", "loginTracks[1].repeats", "false", "one day a login gives nothing")]
    [InlineData("rooms", "rules.idleShareBp", "0", "idleShareBp")]
    [InlineData("regions", "regions", """[{ "id": "europe", "paidRandomItems": true }]""", "regions")]
    [InlineData("arena", "ranks", "[]", "ranks")]
    public async Task WhatNoFeatureCanUseNeverGoesLive(string file, string path, string value, string named)
    {
        var database = await postgres.NewDatabaseAsync();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, TestConfig.With((file, Changed(file, path, value)))));
        Assert.Contains("is not good", e.Message);
        Assert.Contains(named, e.Message);
        Assert.Equal(0, await ScalarAsync<long>(database, "SELECT count(*) FROM pg_tables WHERE tablename = 'config_versions'"));
    }

    /// <summary>The second check without the first one, so that a hole in the validator is no hole in the server.</summary>
    [Theory]
    [InlineData("missions", "loginTracks[1].repeats", "false", "no track repeats")]
    [InlineData("missions", "missions[0].rewards[0].id", "\"golb\"", "golb")]
    [InlineData("regions", "regions", """[{ "id": "europe", "paidRandomItems": true }]""", "not a country code")]
    [InlineData("social", "friends.firstBattle.id", "\"golb\"", "golb")]
    [InlineData("social", "guilds.mostMembers", "201", "too large for one screen")]
    [InlineData("matching", "gatherMs", "60000", "less than a room holds a seat")]
    [InlineData("arena", "ranks", "[]", "no ranks")]
    [InlineData("arena", "house[1].id", "\"house_01\"", "a house team is there twice")]
    [InlineData("raids", "rules.rulesPerBoss", "2", "The Weekly Raid")]
    public void EachFeatureSaysWhatItCannotUse(string file, string path, string value, string named)
    {
        var config = Game.Config.ConfigLoader.Load(TestConfig.Shipped.With(file, Changed(file, path, value)));
        Assert.Contains(ServerConfig.Usable(config), problem => problem.File == file && problem.Reason.Contains(named, StringComparison.Ordinal));
    }

    [Fact]
    public void WhoDoesNothingGetsSomething()
    {
        var config = Game.Config.ConfigLoader.Load(TestConfig.Shipped.With("rooms", Changed("rooms", "rules.idleShareBp", "0")));
        Assert.Contains(ServerConfig.Usable(config), problem => problem.Reason.Contains("the share of somebody who does nothing", StringComparison.Ordinal));
        // Rooms are a feature of their own, also without the Weekly Raid.
        Assert.Contains(ServerConfig.Usable(Game.Config.ConfigLoader.Load(TestConfig.Shipped.With("rooms", null))), problem => problem.File == "rooms");
    }

    [Fact]
    public void WhatShipsIsUsable() => Assert.Empty(ServerConfig.Usable(Game.Config.ConfigLoader.Load(TestConfig.Shipped)));

    private static string Changed(string file, string path, string value)
    {
        var root = Game.Config.ConfigLoader.Parse(TestConfig.Shipped, file);
        root.SelectToken(path, errorWhenNoMatch: true)!.Replace(JToken.Parse(value));
        return root.ToString();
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
        Assert.StartsWith(TestConfig.Quiet.OfFights().Version, first.ContentHash);
        Assert.Equal(64, first.ContentHash.Length);

        Assert.Equal(first, await StartAndAsk(database)); // a restart is no new version
        var second = await StartAndAsk(database, other);
        Assert.Equal(2, second.Version);
        Assert.NotEqual(first.ContentHash, second.ContentHash);
        Assert.Equal((3, first.ContentHash), await StartAndAsk(database)); // going back is one, so the number only ever goes up
    }

    /// <summary>News change no fight. With a new hash for them every unit that is lent out would drop out until its owner plays again.</summary>
    [Fact]
    public async Task NewsMakeNoOtherVersion()
    {
        var database = await postgres.NewDatabaseAsync();
        var first = await StartAndAsk(database);
        var news = ("Game:ConfigFolder", TestConfig.Write(TestConfig.Quiet.With("news", """{ "news": [] }""")));
        Assert.Equal(first, await StartAndAsk(database, news));
        await using var server = await TestServer.StartAsync(database, news);
        var live = server.Services.GetRequiredService<ServerConfig>();
        Assert.Empty(live.Live.Tables.NewsItemTable.All);
        Assert.Same(live.Live, await server.Services.GetRequiredService<ConfigArchive>().GetAsync(live.LiveHash, default));
        Assert.DoesNotContain("news", ServerConfig.FilesOf(await ScalarAsync<byte[]>(database, "SELECT content FROM config_contents")).Present);
        Assert.NotEqual(first, await StartAndAsk(database, ("Game:ConfigFolder", TestConfig.Folder))); // all else still does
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
        // The same units. Only that the heroes of the limited banners have no source without them.
        var kept = Newtonsoft.Json.Linq.JObject.Parse(Made(("growth", OneMaterial)).Text("units")!);
        foreach (var unit in kept["units"]!.OfType<Newtonsoft.Json.Linq.JObject>().Where(unit => (string?)unit["unearnable"] == "not in this test")) unit.Remove("unearnable");
        Assert.True(Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JObject.Parse(TestConfig.Quiet.Text("units")!), kept));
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
