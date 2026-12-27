using System.Security.Cryptography;
using System.Text;
using Game.Config;
using Game.Contracts;
using Game.Server.Privacy;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Privacy.PrivacyPlayer;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

/// <summary>The age question, countries and gates as a phone sees them, with a real database.</summary>
[Collection(ServerTests.Name)]
public sealed class AgeServiceTests : IClassFixture<PrivacyServer>
{
    // Not as a part of an id, a port or the fraction of a second.
    private const string Years = "(?<![0-9a-f.-])(1997|1937|2077)(?![0-9a-f])";

    private readonly PrivacyServer _privacy;
    private readonly PostgresFixture _postgres;

    public AgeServiceTests(PrivacyServer privacy, PostgresFixture postgres)
    {
        (_privacy, _postgres) = (privacy, postgres);
        privacy.Reset();
    }

    /// <summary>
    /// The month and year are nowhere afterwards: no table, no stored answer, no line of the log. And the check sum that is
    /// stored for repeats does not give them away either.
    /// </summary>
    [Fact]
    public async Task NoDateAnywhere()
    {
        var log = new LogCatcher();
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database, log);
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        var request = Answer(1997, 3);
        await player.Privacy.AnswerAge(request);
        await RefusedAsync(PrivacyErrorCodes.TooLongAgo, () => player.AnswerAsync(1937, 3));
        await RefusedAsync(PrivacyErrorCodes.NotBornYet, () => player.AnswerAsync(2077, 3));

        Assert.Equal($"({player.Id},3,0,,f,,,)", await player.RowAsync("privacy_players"));
        foreach (var table in await TablesAsync(database))
        {
            var rows = await ScalarAsync<string>(database, $"SELECT coalesce(string_agg((to_jsonb(t) - 'fingerprint' - 'answer' - 'request_id' - 'player_id' - 'id' - 'secret_hash' - 'session_hash' - 'content_hash')::text, ' '), '') FROM {table} t");
            Assert.DoesNotMatch(Years, rows);
        }
        var answer = await ScalarAsync<byte[]>(database, "SELECT answer FROM requests WHERE request_id = @id", ("id", request.RequestId));
        Assert.DoesNotMatch(Years, MessagePackSerializer.ConvertToJson(answer));
        Assert.NotEmpty(log.Lines);
        Assert.All(log.Lines, line => Assert.DoesNotMatch(Years, line));

        // Whoever has the database knows the id of the request and its check sum, and tries every month of a life.
        var stored = await ScalarAsync<byte[]>(database, "SELECT fingerprint FROM requests WHERE request_id = @id", ("id", request.RequestId));
        Assert.Equal([], Fitting(new byte[32]));
        Assert.Equal([(1997, 3)], Fitting(request.Salt)); // so the attack works, and it is the salt that stops it

        (int, int)[] Fitting(byte[] salt) => [.. from year in Enumerable.Range(1990, 40) from month in Enumerable.Range(1, 12)
            let content = SHA256.HashData(MessagePackSerializer.Serialize(new AnswerAgeRequest { RequestId = request.RequestId, Year = year, Month = month, Salt = salt }))
            where SHA256.HashData([.. Encoding.UTF8.GetBytes("Privacy.AnswerAge"), 0, .. content]).AsSpan().SequenceEqual(stored)
            select (year, month)];
    }

    [Fact]
    public async Task ASaltThatIsNoneIsRefused()
    {
        using var player = await _privacy.PlayerAsync();
        foreach (var salt in new[] { null, [], new byte[32], TestServer.NewSecret()[..31], [.. TestServer.NewSecret(), 1], [.. Enumerable.Repeat<byte[]>([1, 2, 3, 4, 5, 6, 7, 7], 4).SelectMany(b => b)] })
        {
            var request = Answer(2001, 6);
            request.Salt = salt!;
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await player.Privacy.AnswerAge(request));
        }
        Assert.Equal("", await player.RowAsync("privacy_players"));
    }

    /// <summary>In December 2026. With 14, 19 and 23 years, counted from the end of the month of birth.</summary>
    [Theory]
    [InlineData(2012, 12, PlayerAgeBand.Child, "")]
    [InlineData(2012, 11, PlayerAgeBand.YoungTeen, "Friends, CoopWithStrangers, NameChoice")]
    [InlineData(2007, 12, PlayerAgeBand.YoungTeen, "Friends, CoopWithStrangers, NameChoice")]
    [InlineData(2007, 11, PlayerAgeBand.OldTeen, "Linking, Friends, Guild, CoopWithStrangers, Purchase, NameChoice")]
    [InlineData(2003, 11, PlayerAgeBand.Adult, "Linking, Friends, Guild, CoopWithStrangers, Purchase, PaidPull, NameChoice")]
    public async Task TheAnswerOpensDoors(int year, int month, PlayerAgeBand band, string open)
    {
        using var player = await _privacy.PlayerAsync(country: "DE");
        var before = await player.LookAsync();
        Assert.Equal((false, null, ""), (before.AgeAnswered, before.Band, await player.OpenAsync()));

        var after = await player.AnswerAsync(year, month);

        Assert.Equal((true, band, open), (after.AgeAnswered, after.Band, await player.OpenAsync()));
        Assert.Equivalent(await player.LookAsync(), after, strict: true);
        Assert.Equal(DoorReason.Closed, after.Doors.Single(door => door.Door == PrivacyDoor.ChatSigns).Why); // no row in the terms
        Assert.All(after.Doors, door => Assert.Equal(door.IsOpen, door.Why == DoorReason.None));
        if (band == PlayerAgeBand.Child) Assert.Equal(7, after.Doors.Count(door => door.Why == DoorReason.Age));
    }

    [Fact]
    public async Task EveryMistakeHasItsOwnWord()
    {
        using var player = await _privacy.PlayerAsync();
        await RefusedAsync(PrivacyErrorCodes.NoSuchMonth, () => player.AnswerAsync(2001, 13));
        await RefusedAsync(PrivacyErrorCodes.NotBornYet, () => player.AnswerAsync(2027, 2));
        await RefusedAsync(PrivacyErrorCodes.TooLongAgo, () => player.AnswerAsync(1994, 6));
        await RefusedAsync(PrivacyErrorCodes.TooLongAgo, () => player.AnswerAsync(int.MinValue, 6));
        await RefusedAsync(PrivacyErrorCodes.NotBornYet, () => player.AnswerAsync(int.MaxValue, 6));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => player.AnswerAsync(2001, 6, (PlayerAgeBand)7));
        Assert.False((await player.LookAsync()).AgeAnswered);
        await player.AnswerAsync(2010, 6);
        await RefusedAsync(PrivacyErrorCodes.AnsweredBefore, () => player.AnswerAsync(2001, 6));
        Assert.Equal(PlayerAgeBand.YoungTeen, (await player.LookAsync()).Band);
    }

    /// <summary>Again, with a new install, from two phones on two servers at one moment, or after deleting the account.</summary>
    [Fact]
    public async Task NoWayUp()
    {
        using var asked = await _privacy.PlayerAsync(AgeBand.YoungTeen);
        using var installed = await asked.AgainAsync();
        Assert.Equal(asked.Id, installed.Id);
        await RefusedAsync(PrivacyErrorCodes.AnsweredBefore, () => installed.AnswerAsync(2001, 6));
        Assert.Equal(PlayerAgeBand.Child, (await installed.AnswerAsync(2020, 6)).Band); // younger is always possible
        await RefusedAsync(PrivacyErrorCodes.AnsweredBefore, () => installed.AnswerAsync(2010, 6));

        // A new account, but the phone remembers. No word about why it is younger than typed.
        using var fresh = await _privacy.PlayerAsync();
        Assert.Equal(PlayerAgeBand.YoungTeen, (await fresh.AnswerAsync(2001, 6, PlayerAgeBand.YoungTeen)).Band);
        using var older = await _privacy.PlayerAsync();
        Assert.Equal(PlayerAgeBand.OldTeen, (await older.AnswerAsync(2006, 6, PlayerAgeBand.Adult)).Band); // nor makes it older

        await using var second = await PrivacyServer.StartAsync(_privacy.Server.Database);
        for (var i = 0; i < 12; i++)
        {
            using var one = await _privacy.PlayerAsync();
            using var other = new PrivacyPlayer(second, one.Account);
            var answers = await Task.WhenAll(Try(one, 2001), Try(other, 2020), Try(one, 2006), Try(other, 2001));
            Assert.Equal("ok", answers[1]);
            Assert.All(answers, answer => Assert.True(answer is "ok" or PrivacyErrorCodes.AnsweredBefore));
            Assert.Equal(PlayerAgeBand.Child, (await one.LookAsync()).Band);
        }

        static async Task<string> Try(PrivacyPlayer player, int year)
        {
            try
            {
                await player.AnswerAsync(year, 6);
                return "ok";
            }
            catch (RpcException e)
            {
                return e.Status.Detail;
            }
        }
    }

    /// <summary>
    /// With exactly what the contract says: the app keeps the secret, and after "new game" logs in with it. The device answers
    /// for the account that is gone. That is quiet and counts as an answer, or the app would ask for ever.
    /// </summary>
    [Fact]
    public async Task DeletingAndStartingAgainIsNoWayUp()
    {
        Assert.Contains("Keep the secret of this device", await File.ReadAllTextAsync(Path.Combine(FeatureTests.ServerSource(), "../../shared/Game.Contracts/Privacy/IPrivacyService.cs")));
        using var player = await _privacy.PlayerAsync(AgeBand.YoungTeen);
        Assert.True((await player.DeleteAsync(DeletionChoice.Now)).IsDone);
        using var second = await player.AgainAsync();
        Assert.NotEqual(player.Id, second.Id);
        Assert.Equal((false, null), ((await second.LookAsync()).AgeAnswered, (await second.LookAsync()).Band));

        // Deleting an account in which nothing was answered does not make the device forget.
        await second.DeleteAsync(DeletionChoice.Now);
        using var third = await second.AgainAsync();
        await IsAsync(third, 2001, PlayerAgeBand.YoungTeen);
        await RefusedAsync(PrivacyErrorCodes.AnsweredBefore, () => third.AnswerAsync(2001, 6)); // now it is this account's own

        // Younger stays younger too.
        await IsAsync(third, 2020, PlayerAgeBand.Child);
        await third.DeleteAsync(DeletionChoice.Now);
        using var fourth = await third.AgainAsync();
        await IsAsync(fourth, 2010, PlayerAgeBand.Child);

        // What support has put right holds in that account, whatever this device remembers, and goes with it. Else a corrected account
        // would be the way to make a phone forget a child: sign in there, delete it or be signed out.
        await ExecuteAsync(_privacy.Server.Database, "UPDATE privacy_players SET band = 3, correction = 1 WHERE player_id = @me", ("me", fourth.Id));
        await IsAsync(fourth, 2001, PlayerAgeBand.Adult);
        await fourth.DeleteAsync(DeletionChoice.Now);
        using var fifth = await fourth.AgainAsync();
        await IsAsync(fifth, 2001, PlayerAgeBand.Child);

        // An older band that came into the table past the calls does not replace what the device remembers.
        using var strange = await _privacy.PlayerAsync(AgeBand.Child);
        await strange.DeleteAsync(DeletionChoice.Now);
        using var stranger = await strange.AgainAsync();
        await ExecuteAsync(_privacy.Server.Database, "INSERT INTO privacy_players (player_id, band) VALUES (@me, 2)", ("me", stranger.Id));
        await stranger.DeleteAsync(DeletionChoice.Now);
        using var last = await stranger.AgainAsync();
        await IsAsync(last, 2010, PlayerAgeBand.Child);

        static async Task IsAsync(PrivacyPlayer player, int year, PlayerAgeBand band)
        {
            var info = await player.AnswerAsync(year, 6);
            Assert.Equal((true, band), (info.AgeAnswered, info.Band));
            Assert.Equal((true, band), ((await player.LookAsync()).AgeAnswered, (await player.LookAsync()).Band));
        }
    }

    /// <summary>
    /// The deletion was on 25 December. The device keeps only the next month, and forgets 47 days after its first day: never
    /// too early. Neither a time nor the number of a transaction leads from the new account to the old one.
    /// </summary>
    [Fact]
    public async Task TheDeviceDoesNotLeadToTheOldAccount()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        var clock = server.Services.GetRequiredService<Daily.DailyKnobs>();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(2020, 6);
        await player.DeleteAsync(DeletionChoice.Now);
        var row = await ScalarAsync<string>(database, "SELECT (to_jsonb(d) - 'device')::text FROM privacy_devices d");
        Assert.Equal("""{"band": 0, "is_new": true, "correction": 0, "kept_month": "2027-01-01"}""", row);

        const string SameTransaction = "SELECT count(*)::int FROM privacy_devices v, privacy_deletions d, players p WHERE v.xmin IN (d.xmin, p.xmin) OR v.xmin::text = d.gone_in::text";
        Assert.Equal(1, await ScalarAsync<int>(database, SameTransaction)); // so the question finds it
        await PrivacyServer.JobOf(server).RunOnceAsync(default);
        Assert.Equal(0, await ScalarAsync<int>(database, SameTransaction));

        clock.Now = T("2027-02-17 00:00").AddSeconds(-1);
        await PrivacyServer.JobOf(server).RunOnceAsync(default);
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM privacy_devices"));
        clock.Now = T("2027-02-17 00:00");
        await PrivacyServer.JobOf(server).RunOnceAsync(default);
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM privacy_devices"));
        using var again = await player.AgainAsync();
        Assert.Equal(PlayerAgeBand.Adult, (await again.AnswerAsync(2001, 6)).Band);
    }

    /// <summary>On every server, at the next call, without a new login.</summary>
    [Fact]
    public async Task AYoungerBandClosesAtOnce()
    {
        await using var second = await PrivacyServer.StartAsync(_privacy.Server.Database);
        using var player = await _privacy.PlayerAsync(AgeBand.Adult, "DE");
        using var there = new PrivacyPlayer(second, player.Account) { Lands = ["DE"] };
        using var friend = await _privacy.PlayerAsync(AgeBand.OldTeen);
        await player.CrystalsAsync(free: 3, paid: 90);
        Assert.Equal("ok", await there.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 4 }));
        Assert.Equal("ok", await there.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.Friends, Others = [friend.Id] }));
        Assert.Equal("ok", await friend.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.Friends, Others = [player.Id] }));

        await player.AnswerAsync(2020, 6);

        await RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => there.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 4 }));
        Assert.Equal("ok", await there.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 3 })); // all of it free
        await RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => there.UseAsync(PrivacyUse.Start, "p", 5));
        await RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => there.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.Friends, Others = [friend.Id] }));
        // The friend hears the same as for a player who does not exist.
        foreach (var other in new[] { player.Id, Guid.NewGuid() })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => friend.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.Friends, Others = [other] }));
        using var adult = await _privacy.PlayerAsync(AgeBand.Adult);
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => friend.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.Friends, Others = [adult.Id, player.Id] }));
        // Whoever cannot pay at all hears it from the wallet, not here.
        Assert.Equal("ok", await there.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 94 }));
    }

    [Fact]
    public async Task ForgettingTheOtherIsAFault()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.UseAsync(new() { Use = PrivacyUse.Need, Feature = Feature.Friends }));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.Friends }));
        await RefusedAsync(PrivacyErrorCodes.Closed, () => player.UseAsync(new() { Use = PrivacyUse.NeedWith, Feature = Feature.ChatSigns, Others = [player.Id] }));
    }

    /// <summary>The store and the connection must both allow it. Codes of two and of three letters.</summary>
    [Theory]
    [InlineData("DEU", "DE", true)]
    [InlineData("usa", "DE", true)]
    [InlineData("DE", "BR", false)]
    [InlineData("BRA", "DE", false)]
    [InlineData("DE", null, false)]
    [InlineData(null, "DE", false)]
    [InlineData("DE", "XX", false)]
    [InlineData("DE", "T1", false)]
    [InlineData("ZZZ", "DE", false)]
    [InlineData("FRA", "FR", false)] // a country that is not in the config
    public async Task BothSignsOfACountry(string? store, string? connection, bool open)
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult);
        var info = await player.LandAsync(store, connection);
        Assert.Equal((open, open ? DoorReason.None : DoorReason.Country), info.Doors.Where(door => door.Door == PrivacyDoor.PaidPull).Select(door => (door.IsOpen, door.Why)).Single());
        Assert.True(info.Doors.Single(door => door.Door == PrivacyDoor.Purchase).IsOpen);
        await player.CrystalsAsync(0, 10);
        if (open) Assert.Equal("ok", await player.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 10 }));
        else await RefusedAsync(PrivacyErrorCodes.CountryClosed, () => player.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 10 }));
    }

    /// <summary>
    /// Whoever said Germany once does not pull from elsewhere afterwards: each pull asks where it comes from itself. Two
    /// headers are none, because the balancer writes one, so the other is from the phone.
    /// </summary>
    [Fact]
    public async Task EveryPaidPullLooksAtItsOwnConnection()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult, "DE");
        await player.CrystalsAsync(0, 10);
        UsePrivacyRequest[] ways = [new() { Use = PrivacyUse.NeedPull, Count = 10 }, new() { Use = PrivacyUse.Need, Feature = Feature.PaidPull }, new() { Use = PrivacyUse.StartRandom, Id = "x", Count = 1 }];
        foreach (var lands in new string[][] { ["BE"], ["BR"], [], ["DE", "DE"], ["DE", "BR"], ["DE,BR"], ["XX"], ["FR"] })
        {
            player.Lands = lands;
            foreach (var way in ways) await RefusedAsync(PrivacyErrorCodes.CountryClosed, () => player.UseAsync(new() { Use = way.Use, Count = way.Count, Feature = way.Feature, Id = way.Id }));
            Assert.Equal("ok", await player.UseAsync(PrivacyUse.Start, "fixed " + string.Concat(lands), 1)); // nothing random in it
        }
        player.Lands = ["US"];
        foreach (var way in ways) Assert.Equal("ok", await player.UseAsync(way));
        Assert.Contains("US", await player.RowAsync("privacy_countries")); // and that is written down
        Assert.Contains("DE", await player.RowAsync("privacy_countries"));

        // It opens nothing by itself: the store never said a country here.
        using var other = await _privacy.PlayerAsync(AgeBand.Adult);
        await other.CrystalsAsync(0, 10);
        other.Lands = ["DE"];
        await RefusedAsync(PrivacyErrorCodes.CountryClosed, () => other.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 10 }));
        await other.LandAsync(null, "DE");
        await RefusedAsync(PrivacyErrorCodes.CountryClosed, () => other.UseAsync(new() { Use = PrivacyUse.NeedPull, Count = 10 }));
    }

    /// <summary>Two lines with the same name reach us as two values, one of them from the phone. HttpClient would join them.</summary>
    [Fact]
    public void TwoLinesSayNothing()
    {
        Assert.Equal("DE", Of("DE"));
        Assert.Null(Of("DE", "BR"));
        Assert.Null(Of("DE", "DE"));
        Assert.Null(Of());

        static string? Of(params string[] lines)
        {
            var call = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            call.Request.Headers["Land"] = new(lines);
            return new ConnectionCountry(new Microsoft.AspNetCore.Http.HttpContextAccessor { HttpContext = call }, Microsoft.Extensions.Options.Options.Create(new PrivacySettings { CountryHeader = "Land" })).Now;
        }
    }

    [Fact]
    public async Task ACountryCountsForFiveDaysAndIsThenForgotten()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult, "BR");
        _privacy.Now = PrivacySamples.Now.AddDays(5).AddMinutes(-1);
        await player.LandAsync("DE", "DE");
        Assert.DoesNotContain("PaidPull", await player.OpenAsync());
        _privacy.Now = PrivacySamples.Now.AddDays(5);
        Assert.Contains("PaidPull", await player.OpenAsync());
        Assert.Contains("BR", await player.RowAsync("privacy_countries"));
        await _privacy.Job.RunOnceAsync(default);
        Assert.Equal($"({player.Id},DE,\"2026-12-30 11:59:00+00\")", await player.RowAsync("privacy_countries"));
        Assert.Contains("PaidPull", await player.OpenAsync());
        _privacy.Now = PrivacySamples.Now.AddDays(11);
        await _privacy.Job.RunOnceAsync(default);
        Assert.Equal("", await player.RowAsync("privacy_countries"));
        Assert.DoesNotContain("PaidPull", await player.OpenAsync());
    }

    [Fact]
    public void CountriesOfTheStores()
    {
        Assert.Equal(["DE", "BR", "BE", "NL", "US", "JP", "GB", "KR", "CH"], new[] { "DEU", "BRA", "BEL", "NLD", "USA", "JPN", "GBR", "KOR", "CHE" }.Select(CountryCodes.Read));
        Assert.All(new[] { null, "", "D", "DE ", "XX", "ZZ", "EU", "UK", "XXX", "DEUT", "12", "дe" }, code => Assert.Null(CountryCodes.Read(code)));
        Assert.True(CountryCodes.Count > 480, $"{CountryCodes.Count} codes: this machine has no list of countries (ICU)");
    }

    /// <summary>A version from before has none of the values. Then everything is closed, everybody is a child, and the log names each of them.</summary>
    [Fact]
    public async Task WithoutTheConfigEverythingStaysClosed()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), log, PrivacyKnobsFeature.FromBefore);
        // The ten from before, and how long a login that was taken off is kept: without it none can be taken off (WayBackTests.WithoutTheDaysNothingIsTakenOff).
        Assert.Equal(11, log.Lines.Count(line => line.StartsWith("Error The config does not have ", StringComparison.Ordinal) || line.StartsWith("Error Privacy:CountryHeader", StringComparison.Ordinal)));
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await RefusedAsync(PrivacyErrorCodes.Closed, () => player.AnswerAsync(1980, 6));
        await player.LandAsync("DE", "DE");
        await RefusedAsync(PrivacyErrorCodes.Closed, async () => await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() }));
        await RefusedAsync(PrivacyErrorCodes.Closed, () => player.DeleteAsync(DeletionChoice.AfterWait));
        // The app sees all of it before the tap.
        var warning = await player.WarningAsync(DeletionChoice.AfterWait);
        Assert.Equal((PrivacyErrorCodes.Closed, 0L, null), (warning.Refused, warning.WaitMs, (await player.WarningAsync(DeletionChoice.Now)).Refused));
        var before = await player.LookAsync();
        Assert.Equal((PrivacyErrorCodes.Closed, PrivacyErrorCodes.Closed, PrivacyErrorCodes.Closed), (before.AgeRefused, before.ExportRefused, before.Spending.RaiseRefused));
        await player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 7 });
        await RefusedAsync(PrivacyErrorCodes.Closed, async () => await player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 8 }));
        var info = await player.LookAsync();
        Assert.Equal((false, null, 7L), (info.AgeAnswered, info.Band, info.Spending.LimitCents));
        Assert.All(info.Doors, door => Assert.Equal((false, DoorReason.Closed), (door.IsOpen, door.Why)));
        Assert.Equal("", await player.RowAsync("privacy_countries"));

        // Leaving is possible even so.
        Assert.True((await player.DeleteAsync(DeletionChoice.Now)).IsDone);
    }

    private static (string Name, string Value) Regions(Action<JObject> change)
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, "regions");
        change(root);
        return TestConfig.With(("regions", root.ToString()));
    }

    [Fact]
    public async Task NonsenseInTheTermsStopsTheServer()
    {
        var terms = PrivacyServer.Odd;
        Assert.ThrowsAny<ArgumentException>(() => new PrivacyRules(terms with { ExportEvery = TimeSpan.Zero }));
        Assert.ThrowsAny<ArgumentException>(() => new PrivacyRules(terms with { DeviceRemembers = TimeSpan.Zero }));
        Assert.ThrowsAny<ArgumentException>(() => new PrivacyRules(terms with { DeletionWait = TimeSpan.FromDays(27) }));
        Assert.Contains("a region is not a country code", Assert.ThrowsAny<ArgumentException>(() => new PrivacyRules(terms with { Countries = [new("europe", true)] })).Message);
        // The check runs when a real server starts. A region is a country, and that is read from the config today.
        var region = Regions(root => root["regions"] = JArray.Parse("""[{ "id": "europe", "paidRandomItems": true }]"""));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(async () => await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), region));
        Assert.Contains("is not good", e.Message);
        Assert.Contains("regions[0].id", e.Message);
    }

    [Fact]
    public async Task TheConfigSwitchesACountryOff()
    {
        var on = Regions(root =>
        {
            root["ages"] = JObject.Parse("""{ "youngTeenFrom": 14, "oldTeenFrom": 17, "adultFrom": 21, "oldest": 99 }""");
            root["regions"] = JArray.Parse("""[{ "id": "de", "paidRandomItems": true }, { "id": "br", "paidRandomItems": false }]""");
        });
        await using var server = await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), on);
        await using var scope = server.Services.CreateAsyncScope();
        Assert.Equal([new("br", false), new("de", true)], scope.ServiceProvider.GetRequiredService<PrivacyTerms>().Countries.OrderBy(rule => rule.Country));
        // And it says where the bands begin.
        var ages = scope.ServiceProvider.GetRequiredService<PrivacyTerms>().Ages!;
        Assert.Equal((14, 17, 21, 99), (ages.YoungTeenFrom, ages.OldTeenFrom, ages.AdultFrom, ages.Oldest));
    }

    /// <summary>One wrong hour would delete accounts and raise limits.</summary>
    [Fact]
    public async Task AWrongClockSavesNothing()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), log);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        var clock = server.Services.GetRequiredService<Daily.DailyKnobs>();
        foreach (var off in new[] { 62, -62 })
        {
            clock.Off = TimeSpan.FromSeconds(off);
            await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => player.AnswerAsync(2001, 6));
            await Assert.ThrowsAnyAsync<Exception>(() => PrivacyServer.JobOf(server).RunOnceAsync(default));
        }
        // The job says it each time it runs. The calls say it together, once a minute: Data/ClockTests.
        string[] said = [.. log.Lines.Where(line => line.StartsWith("Critical The clock of this server", StringComparison.Ordinal))];
        Assert.Equal((2, 1), (said.Count(line => line.Contains("No account is deleted", StringComparison.Ordinal)), said.Count(line => line.Contains("Calls refused", StringComparison.Ordinal))));
        clock.Off = TimeSpan.Zero;
        await player.AnswerAsync(2001, 6);
    }

    internal static async Task<string[]> TablesAsync(string database) =>
        await ScalarAsync<string[]>(database, "SELECT array_agg(relname::text ORDER BY relname) FROM pg_class WHERE relkind = 'r' AND relnamespace = 'public'::regnamespace");
}
