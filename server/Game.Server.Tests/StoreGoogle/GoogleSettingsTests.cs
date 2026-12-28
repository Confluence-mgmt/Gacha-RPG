using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.StoreGoogle;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Game.Server.Tests.StoreGoogle;

[Collection(ServerTests.Name)]
public sealed class GoogleSettingsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task NoStandInOutsideAndKeysStaySecret()
    {
        await using var google = await StandInGoogle.StartAsync();
        var real = google.Settings.Where(one => one != GoogleKnobsFeature.StandIn).ToArray();
        await RefusedAsync("StoreGoogle:Address must stay empty", real);
        await RefusedAsync("StoreGoogle:Address must stay empty", With(real, "Address", "https://androidpublisher.googleapis.com.example.com"));
        foreach (var elsewhere in new[] { "http://example.com", "http://127.0.0.1.example.com:80", "http://user@example.com", "file:///127.0.0.1", "127.0.0.1", "http://127.0.0.1:80/more" })
            await RefusedAsync("127.0.0.1 only", With(google.Settings, "Address", elsewhere));

        var file = google.KeyFile;
        file["token_uri"] = $"{google.Address}/token"; // whoever answers there gets a word signed with our key
        await RefusedAsync("token_uri", With(google.Settings, "Key", file.ToJsonString()));

        // With no stand-in it starts, and nobody is called for that.
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), With(real, "Address", ""));
        Assert.Empty(google.Calls);
        // No setting that reaches a log or an error by accident shows the key.
        Assert.DoesNotContain("PRIVATE", new GoogleSettings { Key = file.ToJsonString() }.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Package", "", "Package")]
    [InlineData("Package", "com.example.game/../other", "Package")]
    [InlineData("Package", "game", "Package")]
    [InlineData("Key", "", "Key")]
    [InlineData("Key", "not json", "Key")]
    [InlineData("Key", "[]", "Key")]
    [InlineData("Key", "{}", "type")]
    public async Task HalfASettingStopsTheStart(string name, string value, string word)
    {
        await using var google = await StandInGoogle.StartAsync();
        await RefusedAsync(word, With(google.Settings, name, value));
    }

    [Theory]
    [InlineData("type", "authorized_user")]
    [InlineData("client_email", "")]
    [InlineData("private_key", "a broken one")]
    [InlineData("private_key", "a small one")]
    public async Task ABadKeyStopsTheStartAndIsNotShown(string field, string value)
    {
        await using var google = await StandInGoogle.StartAsync();
        var file = google.KeyFile;
        if (value == "a small one")
        {
            using var small = RSA.Create(1024);
            value = small.ExportPkcs8PrivateKeyPem();
        }
        if (value == "a broken one") value = PemEncoding.WriteString("PRIVATE KEY", "secret-part"u8);
        file[field] = value;
        await RefusedAsync(field, With(google.Settings, "Key", file.ToJsonString()));
    }

    /// <summary>Without settings nobody can start a purchase there, so nobody pays for what we could not check.</summary>
    [Fact]
    public async Task WithoutSettingsThereIsNoGoogle()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, GoogleKnobsFeature.RealStores);
        using var buyer = await shop.BuyerAsync();
        await buyer.RefusedAsync(PurchasesErrorCodes.StoreOff, () => buyer.StartAsync());
    }

    /// <summary>The other tests put a word of their own there. This one is about the line of the real server.</summary>
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    [InlineData("", false)]
    public void OnlyADevelopersMachineMayHaveAStandIn(string environment, bool allowed)
    {
        var place = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = environment };
        var services = new ServiceCollection();
        services.AddSingleton(new HostBuilderContext(new Dictionary<object, object>()) { Configuration = new ConfigurationBuilder().Build(), HostingEnvironment = place });
        services.AddSingleton<IHostEnvironment>(place);
        new GoogleFeature().AddServices(services);
        using var made = services.BuildServiceProvider();
        Assert.Equal(allowed, made.GetRequiredService<GoogleStandIn>().Allowed);
    }

    private async Task RefusedAsync(string word, (string, string)[] settings)
    {
        var database = await postgres.NewDatabaseAsync();
        var refusal = await Assert.ThrowsAsync<OptionsValidationException>(() => TestServer.StartAsync(database, settings));
        Assert.Contains(refusal.Failures, line => line.Contains(word, StringComparison.Ordinal));
        var key = settings.FirstOrDefault(one => one.Item1 == "StoreGoogle:Key").Item2;
        foreach (var part in new[] { "BEGIN", "c2VjcmV0", "iam.gserviceaccount" }.Where(part => key.Contains(part, StringComparison.Ordinal))) Assert.DoesNotContain(part, refusal.ToString(), StringComparison.Ordinal);
    }

    private static (string, string)[] With((string Name, string Value)[] settings, string name, string value) =>
        [.. settings.Where(one => one.Name != $"StoreGoogle:{name}"), ($"StoreGoogle:{name}", value)];
}
