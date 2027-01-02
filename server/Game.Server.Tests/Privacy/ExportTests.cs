using System.Text;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Privacy;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Privacy.PrivacyPlayer;

namespace Game.Server.Tests.Privacy;

/// <summary>The file with everything we hold about a player.</summary>
[Collection(ServerTests.Name)]
public sealed class ExportTests : IClassFixture<PrivacyServer>
{
    private readonly PrivacyServer _privacy;
    private readonly PostgresFixture _postgres;

    public ExportTests(PrivacyServer privacy, PostgresFixture postgres)
    {
        (_privacy, _postgres) = (privacy, postgres);
        privacy.Reset();
    }

    /// <summary>
    /// Goes over every table that the database really has. A new one, or a new column, is red until its feature says what it is:
    /// AddPlayerTables, see README.md of Privacy/.
    /// </summary>
    [Fact]
    public async Task AllAndOnlyMine()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        await using var scope = server.Services.CreateAsyncScope();
        var tables = scope.ServiceProvider.GetServices<PlayerTable>().ToArray();
        var filler = new TableFiller(database, tables);
        await filler.PrepareAsync();
        Assert.Empty(scope.ServiceProvider.GetRequiredService<PlayerTables>().Problems(filler.Catalog));
        var (anna, bert) = ((await server.NewPlayerAsync()).Id, (await server.NewPlayerAsync()).Id);
        await filler.FillAsync(anna, "anna", bert);
        await filler.FillAsync(bert, "bert", anna);

        await using var source = NpgsqlDataSource.Create(database);
        var text = Encoding.UTF8.GetString(await scope.ServiceProvider.GetRequiredService<DataExport>().MakeAsync(
            sql => new(sql, null) { Connection = source.OpenConnection(), Parameters = { new("me", anna) } }, anna, PrivacySamples.Now, default));

        Assert.DoesNotContain("bert", text, StringComparison.Ordinal);
        Assert.DoesNotContain(bert.ToString(), text, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToHexString("anna"u8), text, StringComparison.OrdinalIgnoreCase); // no secret, no packed bytes
        var parts = JObject.Parse(text)["parts"]!.ToDictionary(part => (string)part["name"]!);
        var about = tables.Where(table => table.NoPlayersBecause == null).ToArray();
        Assert.Equal(filler.Catalog.Columns.Select(column => column.Table).Distinct().Except(tables.Where(table => table.NoPlayersBecause != null).Select(table => table.Name)).Order(), parts.Keys.Order());
        foreach (var table in about)
        {
            var part = parts[table.Name];
            var columns = filler.Catalog.Columns.Where(column => column.Table == table.Name).Select(column => column.Name).ToArray();
            // Every column that is no player is explained, or left out with a reason.
            var named = ((JObject)part["fields"]!).Properties().Concat(((JObject)part["leftOut"]!).Properties()).ToArray();
            Assert.Equal(columns.Except(table.Whose).Except(table.AlsoRemovedBy).Order(), named.Select(field => field.Name).Order());
            Assert.All(named, field => Assert.True(((string)field.Value!).Length > 3, $"{table.Name}.{field.Name} has no explanation"));
            if (table.Where != null) continue; // DeleteTests has a test for each of these
            Assert.Equal(filler.IsShared(table) ? 2 : 1, part["entries"]!.Count());
            var entry = (JObject)part["entries"]![0]!;
            Assert.Equal(((JObject)part["fields"]!).Properties().Select(field => field.Name), entry.Properties().Select(field => field.Name));
            foreach (var field in entry.Properties().Where(field => filler.Catalog.Columns.Any(c => c.Table == table.Name && c.Name == field.Name && c.Type is "text" or "jsonb" or "bigint" or "integer" or "smallint")))
                if (table.Name != "players") Assert.Contains(filler.Written(table.Name, anna, field.Name)!.Replace("\"", "").Replace(" ", ""),
                    string.Join('|', part["entries"]!.Select(one => one[field.Name]!.ToString(Newtonsoft.Json.Formatting.None).Replace("\"", "").Replace(" ", ""))));
        }
        Assert.Contains("anna", parts["mail"]["entries"]![0]!["contents"]!["of"]!.ToString());
    }

    /// <summary>What a player really gets, through the calls, with the values worked out by hand.</summary>
    [Fact]
    public async Task OneReadableFile()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.OldTeen, "DE");
        await player.CrystalsAsync(free: 31, paid: 0);
        await player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 1234 });

        var info = await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });

        var file = await LoadAsync(player, info);
        Assert.Equal((file.Length, 1, _privacy.Now.ToUnixTimeMilliseconds(), _privacy.Now.AddHours(11).ToUnixTimeMilliseconds()), ((int)info.Bytes, info.Parts, info.MadeAtMs, info.NextAtMs));
        Assert.Equivalent(info, (await player.LookAsync()).Export, strict: true);
        var text = Encoding.UTF8.GetString(file);
        Assert.Contains("\n  \"parts\": [\n    {\n", text); // lines and steps, for people
        var json = JObject.Parse(text);
        Assert.Equal((player.Id.ToString(), 2026), ((string)json["player"]!, ((DateTime)json["madeAt"]!).Year));
        Assert.Equal(["about", "madeAt", "player", "parts"], json.Properties().Select(p => p.Name));
        var privacy = json["parts"]!.Single(part => (string)part["name"]! == "privacy_players");
        Assert.Equal((2, 1234), ((int)privacy["entries"]![0]!["band"]!, (int)privacy["entries"]![0]!["limit_cents"]!));
        Assert.Equal("Your spending limit for a month, in US cents.", (string)privacy["fields"]!["limit_cents"]!);
        Assert.Equal("It is removed.", (string)privacy["whenYouDeleteTheAccount"]!);
        var ledger = json["parts"]!.Single(part => (string)part["name"]! == "wallet_ledger");
        Assert.Equal(("crystals_free", 31, "Test.Trade"), ((string)ledger["entries"]![0]!["item"]!, (int)ledger["entries"]![0]!["change"]!, (string)ledger["entries"]![0]!["reason"]!));
        Assert.StartsWith("It stays, but no longer says that it was you. ", (string)ledger["whenYouDeleteTheAccount"]!);
        Assert.Equal("DE", (string)json["parts"]!.Single(part => (string)part["name"]! == "privacy_countries")["entries"]![0]!["country"]!);
        Assert.DoesNotContain(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(player.Account.Secret)), text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ABigFileComesInParts()
    {
        using var player = await _privacy.PlayerAsync();
        await ExecuteAsync(_privacy.Server.Database,
            "INSERT INTO energy_payments SELECT @me, gen_random_uuid(), n, now(), now() FROM generate_series(1, 4000) n", ("me", player.Id));
        var info = await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        Assert.InRange(info.Parts, 3, 8);
        Assert.Equal((info.Bytes + 262_143) / 262_144, info.Parts);
        var file = await LoadAsync(player, info);
        Assert.Equal(info.Bytes, file.Length);
        Assert.Equal(4000, JObject.Parse(Encoding.UTF8.GetString(file))["parts"]!.Single(part => (string)part["name"]! == "energy_payments")["entries"]!.Count());

        using var other = await _privacy.PlayerAsync();
        foreach (var (who, id, part) in new[] { (player, info.Id, info.Parts), (player, info.Id, -1), (player, info.Id, int.MaxValue), (player, Guid.NewGuid(), 0), (other, info.Id, 0) })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () => await who.Privacy.GetExportPart(new() { Id = id, Part = part }));
    }

    /// <summary>
    /// The app waits 10 seconds for it (NetTimes.OneTry). Measured on an idle machine with 600,000 lines in the history of the wallet, 176 MB: 3.7 seconds. Here are a twelfth of
    /// them, so that a busy machine is not red: in those 10 seconds it may be ten times as slow.
    /// </summary>
    [Fact]
    public async Task ALargeAccountIsReadyBeforeTheAppGivesUp()
    {
        using var player = await _privacy.PlayerAsync();
        await PlayedLongAsync(player, 50_000);
        var time = System.Diagnostics.Stopwatch.StartNew();
        var info = await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        Assert.InRange(time.Elapsed.TotalSeconds, 0, 10);
        Assert.InRange(info.Bytes, 12_000_000, int.MaxValue);
        Assert.NotEmpty((await player.Privacy.GetExportPart(new() { Id = info.Id, Part = info.Parts - 1 })).Content);
    }

    /// <summary>The work, without a clock: as many questions to the database for a long life as for a new account. One for each line would be too slow for years of play.</summary>
    [Fact]
    public async Task ALongLifeAsksTheDatabaseNoMoreOften()
    {
        using var old = await _privacy.PlayerAsync();
        using var young = await _privacy.PlayerAsync();
        await PlayedLongAsync(old, 2_000);
        await using var source = NpgsqlDataSource.Create(_privacy.Server.Database);
        await using var scope = _privacy.Server.Services.CreateAsyncScope();
        var export = scope.ServiceProvider.GetRequiredService<DataExport>();
        var (many, few) = (await AskedAsync(old), await AskedAsync(young));
        Assert.Equal(few.Asked, many.Asked);
        Assert.InRange(many.Bytes - few.Bytes, 400_000, int.MaxValue);

        async Task<(int Asked, int Bytes)> AskedAsync(PrivacyPlayer player)
        {
            var asked = 0;
            await using var connection = await source.OpenConnectionAsync();
            var file = await export.MakeAsync(sql =>
            {
                asked++;
                return new(sql, connection) { Parameters = { new("me", player.Id) } };
            }, player.Id, _privacy.Now, default);
            return (asked, file.Length);
        }
    }

    private Task PlayedLongAsync(PrivacyPlayer player, int lines) => ExecuteAsync(_privacy.Server.Database,
        $"""
        INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id)
        SELECT @me, 'item_' || n % 40, 3, n, 'Battles.Finish', gen_random_uuid() FROM generate_series(1, {lines}) n
        """, ("me", player.Id));

    /// <summary>
    /// The list of all fights gets a row for each fight of everybody and loses none. Who reads all of it for one player is too late one day, for every player at once. So each
    /// table has an index that finds the rows of one, for the export and for the deletion.
    /// </summary>
    [Fact]
    public async Task NobodyReadsTheRowsOfEverybody()
    {
        await using var source = NpgsqlDataSource.Create(_privacy.Server.Database + ";Options=-c enable_seqscan=off"); // small tables are read whole all the same
        await using var scope = _privacy.Server.Services.CreateAsyncScope();
        var known = await scope.ServiceProvider.GetRequiredService<PlayerTables>().ReadAsync(sql => source.CreateCommand(sql), default);
        var whole = new List<string>();
        foreach (var table in known.Tables)
            foreach (var also in new[] { false, true })
            {
                await using var ask = source.CreateCommand($"EXPLAIN SELECT 1 FROM {table.Name} WHERE {known.RowsOf(table, also)}");
                ask.Parameters.AddWithValue("me", Guid.NewGuid());
                await using var row = await ask.ExecuteReaderAsync();
                while (await row.ReadAsync())
                    if (row.GetString(0).Contains("Seq Scan", StringComparison.Ordinal)) whole.Add($"{table.Name} WHERE {known.RowsOf(table, also)}: {row.GetString(0).Trim()}");
            }
        Assert.True(whole.Count == 0, "No index:\n" + string.Join("\n", whole.Distinct()));
        Assert.InRange(known.Tables.Count, 50, 1000);
    }

    [Fact]
    public async Task OnceInElevenHoursAndThenItIsGone()
    {
        using var player = await _privacy.PlayerAsync();
        var first = await ExportAsync();
        _privacy.Now = PrivacySamples.Now.AddHours(11).AddMilliseconds(-1);
        await RefusedAsync(PrivacyErrorCodes.ExportTooSoon, ExportAsync);
        Assert.Equal(PrivacyErrorCodes.ExportTooSoon, (await player.LookAsync()).ExportRefused); // before the tap
        Assert.NotEmpty((await player.Privacy.GetExportPart(new() { Id = first.Id })).Content);
        _privacy.Now = PrivacySamples.Now.AddHours(11);
        await GoneAsync(); // also when the job is late
        Assert.Equal((null, null), ((await player.LookAsync()).Export, (await player.LookAsync()).ExportRefused));
        await _privacy.Job.RunOnceAsync(default);
        Assert.Equal("", await player.RowAsync("privacy_exports"));
        var second = await ExportAsync();
        Assert.NotEqual(first.Id, second.Id);
        await GoneAsync();

        // Two phones at one moment make one.
        _privacy.Now = PrivacySamples.Now.AddHours(30);
        var both = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            try
            {
                await ExportAsync();
                return "ok";
            }
            catch (RpcException e)
            {
                return e.Status.Detail;
            }
        }));
        Assert.Equal((1, 5), (both.Count(how => how == "ok"), both.Count(how => how is PrivacyErrorCodes.ExportTooSoon or ErrorCodes.TooManyRequests)));

        async Task<ExportInfo> ExportAsync() => await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        Task GoneAsync() => Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () => await player.Privacy.GetExportPart(new() { Id = first.Id }));
    }

    /// <summary>Each reads every table, so a server writes only a few at once, whoever asks.</summary>
    [Fact]
    public async Task OnlySomeAtOnce()
    {
        using var player = await _privacy.PlayerAsync();
        var places = _privacy.Server.Services.GetRequiredService<ExportPlaces>();
        var request = new ExportDataRequest { RequestId = Guid.NewGuid() };
        using (places.Take())
        using (places.Take())
            await Refusal.IsAsync(StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests, async () => await player.Privacy.ExportData(request));
        for (var i = 0; i < 3; i++) await player.Privacy.ExportData(request); // each gives its place back
        var info = await player.Privacy.ExportData(request);
        Assert.Equal(info.Id, (await player.LookAsync()).Export!.Id);
    }

    private static async Task<byte[]> LoadAsync(PrivacyPlayer player, ExportInfo info)
    {
        var file = new MemoryStream();
        for (var part = 0; part < info.Parts; part++) file.Write((await player.Privacy.GetExportPart(new() { Id = info.Id, Part = part })).Content);
        return file.ToArray();
    }
}
