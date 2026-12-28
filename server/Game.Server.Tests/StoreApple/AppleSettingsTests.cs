using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Game.Contracts;
using Game.Server.Purchases;
using Game.Server.StoreApple;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Game.Server.Tests.StoreApple;

[Collection(ServerTests.Name)]
public sealed class AppleSettingsTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A whole server, as it is started for players.</summary>
    [Fact]
    public async Task NoStandInOutside()
    {
        await using var apple = await StandInApple.StartAsync(Now);
        var database = await postgres.NewDatabaseAsync();
        var own = apple.ServerSettings.Where(one => one.Item1 != AppleKnobsFeature.Allowed.Name).ToArray();
        string[] bent = ["StoreApple:Address", "StoreApple:SandboxAddress", "StoreApple:Root"];
        foreach (var one in bent)
        {
            var refusal = await Assert.ThrowsAsync<OptionsValidationException>(() => TestServer.StartAsync(database, [.. own.Where(setting => setting.Item1 == one || !bent.Contains(setting.Item1))]));
            Assert.StartsWith($"{one} must stay empty", Assert.Single(refusal.Failures), StringComparison.Ordinal);
            // Also while the store is off: somebody could switch it on later and forget it.
            await Assert.ThrowsAsync<OptionsValidationException>(() => TestServer.StartAsync(database, own.Single(setting => setting.Item1 == one)));
        }

        // Without them it starts, and then it asks Apple and trusts Apple's root.
        await using var server = await TestServer.StartAsync(database, [.. own.Where(setting => !bent.Contains(setting.Item1))]);
        Assert.False(server.Services.GetRequiredService<AppleStandIns>().Allowed);
        var settings = server.Services.GetRequiredService<IOptions<AppleSettings>>().Value;
        Assert.Equal(("https://api.storekit.apple.com/", "https://api.storekit-sandbox.apple.com/"), (settings.AddressOf(false).ToString(), settings.AddressOf(true).ToString()));
        Assert.True(server.Services.GetServices<IStore>().Single(store => store.Store == PurchaseStore.Apple).IsOn);

        // On a developer's machine too, only on that machine.
        foreach (var address in new[] { "http://127.0.0.2:5000", "http://localhost.example.com", "https://api.storekit.example.com", "/here", "http://127.0.0.1.example.com" })
            Assert.NotEmpty(Problems(new() { Address = address }, true));
        Assert.Empty(Problems(apple.Settings, true));
    }

    /// <summary>developer.apple.com links to apple.com/certificateauthority, where this file comes from.</summary>
    [Fact]
    public void TheRootIsApples()
    {
        using var root = X509CertificateLoader.LoadCertificate(AppleItself.Root);
        Assert.Equal("63343ABFB89A6A03EBB57E9B3F5FA7BE7C4F5C756F3017B3A8C488C3653E9179", root.GetCertHashString(HashAlgorithmName.SHA256));
        Assert.Contains("CN=Apple Root CA - G3", root.Subject, StringComparison.Ordinal);
        Assert.Equal(root.RawData, new AppleSettings().RootBytes);
    }

    [Fact]
    public async Task KeysStaySecret()
    {
        await using var apple = await StandInApple.StartAsync(Now);
        var log = new LogCatcher();
        var secret = apple.PrivateKey.Split('\n')[1]; // a line out of the middle

        // Put into every wrong place, broken in every way: the server says which line is wrong and never what stands there.
        var broken = new (string, Action<AppleSettings>)[]
        {
            ("PrivateKey", one => one.PrivateKey = apple.PrivateKey.Replace("-----END", "----END")), ("PrivateKey", one => one.PrivateKey = secret), ("PrivateKey", one => one.PrivateKey = ""),
            ("PrivateKey", one => one.PrivateKey = apple.Account.ExportSubjectPublicKeyInfoPem()), ("PrivateKey", one => one.PrivateKey = OtherKey(ECCurve.NamedCurves.nistP384)),
            ("KeyId", one => one.KeyId = apple.PrivateKey), ("KeyId", one => one.KeyId = ""), ("IssuerId", one => one.IssuerId = secret), ("IssuerId", one => one.IssuerId = ""),
            ("BundleId", one => one.BundleId = apple.PrivateKey), ("BundleId", one => one.BundleId = ""), ("Address", one => one.Address = secret), ("Root", one => one.Root = apple.PrivateKey),
        };
        foreach (var (where, bend) in broken)
        {
            var settings = apple.Settings;
            bend(settings);
            var problem = Assert.Single(Problems(settings, true));
            Assert.StartsWith($"StoreApple:{where}", problem, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, problem);
        }
        var database = await postgres.NewDatabaseAsync();
        var refusal = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            TestServer.StartAsync(database, log, [.. apple.ServerSettings, ("StoreApple:PrivateKey", apple.PrivateKey.Replace("-----END", "----END"))]));
        Assert.DoesNotContain(secret, refusal.ToString());

        // Nor in an error, whatever Apple answers, even if it sends our own token back.
        var (store, api) = apple.Checker(log, new Microsoft.Extensions.Time.Testing.FakeTimeProvider(Now));
        using (api)
        {
            var says = apple.Sell();
            var proof = apple.Proof(says);
            foreach (var status in new[] { 200, 400, 401, 500 })
            {
                apple.Trouble = async http =>
                {
                    await StandInApple.SayAsync(http, status, $$"""{"errorCode":"{{apple.Tokens.Last()}}","errorMessage":"{{apple.Tokens.Last()}}","signedTransactionInfo":"{{apple.Tokens.Last()}}"}""");
                    return true;
                };
                var error = (await Assert.ThrowsAsync<StrangeAnswerException>(() => store.CheckAsync(proof, default))).ToString();
                foreach (var one in apple.Tokens.Append(secret).Append(proof).Append(StandInApple.IdOf(says))) Assert.DoesNotContain(one, error);
            }
            await store.CheckAsync($"{proof}A", default);
            Assert.DoesNotContain(log.Lines, line => apple.Tokens.Append(secret).Append(proof).Append(StandInApple.IdOf(says)).Any(one => line.Contains(one, StringComparison.Ordinal)));
        }
        Assert.DoesNotContain(secret, apple.Settings.ToString());

        // No settings file that is in the repo names a key.
        Assert.DoesNotContain("StoreApple", await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "appsettings.json")));
    }

    /// <summary>As today: nothing can be started at Apple, so nobody pays for what we could not check.</summary>
    [Fact]
    public async Task OffWithoutSettings()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, (StandInStoresFeature.On.Name, null!));
        using var buyer = await shop.BuyerAsync();
        await buyer.RefusedAsync(PurchasesErrorCodes.StoreOff, () => buyer.StartAsync(store: PurchaseStore.Apple));
        await Refusal.IsAsync(Grpc.Core.StatusCode.FailedPrecondition, PurchasesErrorCodes.StoreOff, () => buyer.DeliverAsync("a.b.c", PurchaseStore.Apple));
    }

    private static string[] Problems(AppleSettings settings, bool standIns) =>
        [.. new AppleSettings.Check(new(standIns)).Validate(null, settings).Failures ?? []];

    private static string OtherKey(ECCurve curve)
    {
        using var key = ECDsa.Create(curve);
        return key.ExportPkcs8PrivateKeyPem();
    }
}
