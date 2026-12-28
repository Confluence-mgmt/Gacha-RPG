using System.Text;
using Game.Config;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Social;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Social;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PlayerNames;

/// <summary>As with a config from before the names, for a server that asks for it.</summary>
internal sealed class NoNamesFeature : IFeature
{
    public static readonly (string Name, string Value) Closed = ("Test:NoNames", "yes");

    public void AddServices(IServiceCollection services) =>
        services.AddScoped(s => new NameTermsNow(s.GetRequiredService<IConfiguration>()[Closed.Name] == null ? NameTerms.From(s.GetRequiredService<GameConfig>()) : null));
}

internal static class NameSteps
{
    /// <summary>A bad word that is made up, for the config of a test. The real list is asked in one place of the tests, without writing any of it down.</summary>
    public const string Bad = "Zibbel";

    /// <summary>A name of one's own, chosen as the app does it.</summary>
    public static async Task<MyNameReply> NameAsync(this TestServer server, TestPlayer player, string name)
    {
        using var phone = server.Connect(player.Token);
        return await phone.NameAsync(name);
    }

    public static async Task<MyNameReply> NameAsync(this TestClient phone, string name) =>
        await phone.Service<IPlayerNameService>().ChooseName(new() { RequestId = Guid.NewGuid(), Name = name });

    public static async Task<MyNameReply> MyNameAsync(this TestClient phone) => await phone.Service<IPlayerNameService>().GetMyName();

    /// <summary>The whole file, as the app puts it together.</summary>
    public static async Task<string> ExportAsync(this PrivacyPlayer player)
    {
        var info = await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var file = new MemoryStream();
        for (var part = 0; part < info.Parts; part++) file.Write((await player.Privacy.GetExportPart(new() { Id = info.Id, Part = part })).Content);
        return Encoding.UTF8.GetString(file.ToArray());
    }

    /// <summary>
    /// In how many places of the whole database this text stands, as text or as bytes. A stored answer is bytes, and it is
    /// there for days.
    /// </summary>
    public static async Task<string[]> PlacesOfAsync(string database, string text)
    {
        await using var source = NpgsqlDataSource.Create(database);
        var columns = new List<(string Table, string Column, string Type)>();
        await using (var read = source.CreateCommand("SELECT quote_ident(table_name), quote_ident(column_name), data_type FROM information_schema.columns JOIN information_schema.tables USING (table_schema, table_name) WHERE table_schema = 'public' AND table_type = 'BASE TABLE'"))
        await using (var row = await read.ExecuteReaderAsync())
            while (await row.ReadAsync()) columns.Add((row.GetString(0), row.GetString(1), row.GetString(2)));
        var found = new List<string>();
        foreach (var (table, column, type) in columns)
        {
            var bytes = type == "bytea";
            await using var count = source.CreateCommand(bytes ? $"SELECT count(*) FROM {table} WHERE position(@what IN {column}) > 0" : $"SELECT count(*) FROM {table} WHERE strpos({column}::text, @what) > 0");
            count.Parameters.AddWithValue("what", bytes ? Encoding.UTF8.GetBytes(text) : text);
            if ((long)(await count.ExecuteScalarAsync())! > 0) found.Add($"{table}.{column}");
        }
        return [.. found.Order(StringComparer.Ordinal)];
    }

    public static int TagOf(Guid player) => FriendReplies.Tag(player);

    /// <summary>The shipped config with a made-up bad word, and other rules for names.</summary>
    public static (string Name, string Value) Content(int changeDays = 30)
    {
        var social = TestConfig.Shipped.Text("social")!.Replace("\"badWords\": []", $"\"badWords\": [{{ \"word\": \"{Bad.ToLowerInvariant()}\", \"wholeOnly\": false }}]", StringComparison.Ordinal);
        Assert.Contains(Bad.ToLowerInvariant(), social, StringComparison.Ordinal);
        return TestConfig.With(("social", social), ("player_names", TestConfig.Shipped.Text("player_names")!.Replace("\"changeDays\": 30", $"\"changeDays\": {changeDays}", StringComparison.Ordinal)));
    }

    public static async Task<TestServer> StartAsync(string database, LogCatcher? log = null, params (string Name, string Value)[] settings)
    {
        var server = await TestServer.StartAsync(database, log, [.. PrivacyServer.Settings, .. settings]);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        server.Services.GetRequiredService<DailyKnobs>().Now = PrivacySamples.Now;
        return server;
    }
}
