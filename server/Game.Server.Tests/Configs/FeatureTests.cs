using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using MagicOnion.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests;

/// <summary>A feature the way server/README.md says. No other file knows of these three.</summary>
public interface IGreetingService : IService<IGreetingService>
{
    UnaryResult<string> GetGreeting();
}

public sealed class Greeter(Game.Config.GameConfig config)
{
    public string Greeting => "hello from " + config.Version;
}

internal sealed class GreetingFeature : IFeature
{
    public void AddServices(IServiceCollection services) => services.AddScoped<Greeter>();
}

public sealed class GreetingService(Greeter greeter) : ServiceBase<IGreetingService>, IGreetingService
{
    public UnaryResult<string> GetGreeting() => UnaryResult.FromResult(greeter.Greeting);
}

[Collection(ServerTests.Name)]
public sealed partial class FeatureTests(PostgresFixture postgres)
{
    [Fact]
    public async Task RegistersItself()
    {
        using var phone = postgres.Server.Connect((await postgres.Server.NewPlayerAsync()).Token);
        Assert.Equal("hello from " + TestConfig.Quiet.Version, await phone.Service<IGreetingService>().GetGreeting());
    }

    /// <summary>It would keep the config of the start for ever, whatever is live.</summary>
    [Fact]
    public void SingletonThatKeepsAConfigIsRefused()
    {
        var e = Assert.ThrowsAny<Exception>(() => ServerApp.Build([], b =>
        {
            b.Configuration.AddInMemoryCollection([new(ServerApp.DatabaseVariable, "Host=/nowhere")]);
            b.Services.AddSingleton<Greeter>();
        }));
        Assert.Contains("Cannot consume scoped service 'Game.Config.GameConfig' from singleton", e.ToString());
    }

    /// <summary>Migrations are found by themselves too. Two tickets with one number would run in an order nobody chose.</summary>
    [Fact]
    public void EveryMigrationHasItsOwnNumber()
    {
        var names = typeof(Migrator).Assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql", StringComparison.Ordinal)).ToArray();
        Assert.Equal(Directory.GetFiles(Path.Combine(ServerSource(), "Migrations")).Length, names.Length);
        Assert.All(names, name => Assert.Matches(MigrationName(), name));
        Assert.Equal(names.Length, names.Select(n => MigrationName().Match(n).Groups[1].Value).Distinct().Count());
    }

    /// <summary>Each feature has its own codes, named after it, so two can never choose the same one.</summary>
    [Fact]
    public void ErrorCodesCarryTheNameOfTheirFeature()
    {
        const string End = "ErrorCodes";
        var classes = typeof(ErrorCodes).Assembly.GetTypes().Where(t => t.Name.EndsWith(End, StringComparison.Ordinal)).ToArray();
        Assert.Contains(typeof(WalletErrorCodes), classes);
        Assert.Equal(classes.Length, classes.Select(t => t.Name).Distinct().Count());
        foreach (var type in classes)
        {
            var feature = UpperCase().Replace(type.Name[..^End.Length], "_$0").TrimStart('_').ToLowerInvariant();
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                Assert.StartsWith(feature == "" ? "" : feature + "_", (string)field.GetRawConstantValue()!);
        }
        var codes = classes.SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)).Select(f => f.GetRawConstantValue()).ToArray();
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void OnlyTheWalletWritesTheWallet()
    {
        Assert.Equal(["PlayerWallet.cs"], Sources().Where(f => WritesTheWallet(File.ReadAllText(f))).Select(Path.GetFileName));
        Assert.Equal(["DirectPulls.cs", "IOfferGoods.cs", "PlayerCards.cs", "PlayerWallet.cs", "StarterPacks.cs"], Sources() // paid crystals: only the purchases of Phase 7, which add their file here
            .Where(f => File.ReadAllText(f).Contains("GivePaidCrystalsAsync", StringComparison.Ordinal)).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        // Takes any request id, so a repeat might not be known. Signing in again with an old one brings nothing: its number lived ten minutes.
        Assert.Equal(["AccountStore.cs", "ChangeHandler.cs", "SignInService.cs"], Sources()
            .Where(f => File.ReadAllText(f).Contains("RunForLoginAsync", StringComparison.Ordinal))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal));

        // A migration may use the function that protects the ledger, and nothing else of the wallet.
        foreach (var file in Directory.GetFiles(Path.Combine(ServerSource(), "Migrations")).Where(f => Path.GetFileName(f) != "0002_wallet.sql"))
            Assert.False(TouchesTheWallet(File.ReadAllText(file)), $"{file} touches the wallet. Take and give go through PlayerWallet");
    }

    [Theory]
    [InlineData("UPDATE wallet SET amount = 5")]
    [InlineData("update public.wallet set amount = 5")]
    [InlineData("Update \"wallet\" SET amount = 5")]
    [InlineData("UPDATE \\\"public\\\".\\\"wallet\\\" SET amount = 5")]
    [InlineData("UPDATE\n    ONLY\n    wallet\nSET amount = 5")]
    [InlineData("INSERT\r\n  INTO wallet_ledger (item) VALUES ('x')")]
    [InlineData("DELETE /* all */ FROM -- of it\n wallet")]
    [InlineData("\"DELETE FROM \" +\n    \"wallet WHERE true\"")]
    [InlineData("left--; change.Command(\"UPDATE wallet SET amount = 5\")")]
    [InlineData("left--; change.Command(\"UPDATE /* it */ wallet SET amount = 5\")")]
    [InlineData("Find(\"a/*\"); change.Command(\"DELETE FROM wallet\"); Find(\"*/b\")")]
    [InlineData("\"UPDATE \" + // the balance\n \"wallet SET amount = 5\"")]
    [InlineData("TRUNCATE TABLE players, wallet")]
    [InlineData("MERGE INTO wallet w USING x")]
    [InlineData("COPY wallet FROM STDIN")]
    [InlineData("ALTER TABLE IF EXISTS wallet_ledger DISABLE TRIGGER ALL")]
    [InlineData("DROP TABLE wallet")]
    [InlineData("DROP TABLE IF EXISTS players, wallet CASCADE")]
    [InlineData("DROP TRIGGER append_only ON wallet_ledger")]
    public void TheGuardSees(string sql) => Assert.True(WritesTheWallet(sql));

    [Theory]
    [InlineData("SELECT amount FROM wallet WHERE player_id = @me")]
    [InlineData("var left = await wallet.TakeAsync(change, request, \"Units.Update\", cost);")]
    [InlineData("UPDATE units SET level = 5; await wallet.GiveAsync(change)")]
    [InlineData("await Give(drop, wallet); // each drop goes into the wallet")]
    [InlineData("UPDATE wallet_skins SET color = 5")]
    public void TheGuardLetsPass(string code) => Assert.False(WritesTheWallet(code));

    [Theory]
    [InlineData("ALTER TABLE \"wallet\" ADD COLUMN x integer", true)]
    [InlineData("CREATE OR REPLACE FUNCTION refuse_change() RETURNS trigger", true)]
    [InlineData("SET session_replication_role = replica", true)]
    [InlineData("SELECT '--'; UPDATE wallet SET amount = 5", true)]
    [InlineData("CREATE TRIGGER append_only BEFORE UPDATE ON pulls FOR EACH STATEMENT EXECUTE FUNCTION refuse_change()", false)]
    [InlineData("-- the price goes through the wallet\nCREATE TABLE pulls (id uuid)", false)]
    public void TheGuardOfMigrations(string sql, bool touches) => Assert.Equal(touches, TouchesTheWallet(sql));

    internal static string ServerSource([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Game.Server");

    [GeneratedRegex(@"\.Migrations\.(\d{4})_[a-z0-9_]+\.sql$")]
    private static partial Regex MigrationName();

    [GeneratedRegex("[A-Z]")]
    private static partial Regex UpperCase();

    private static IEnumerable<string> Sources() => Directory.EnumerateFiles(ServerSource(), "*.cs", SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    /// <summary>Stops forgetting, not intent: a name put together at run time gets through.</summary>
    private static bool WritesTheWallet(string code) => Readings(code).Any(text => WalletWrite().IsMatch(text));

    private static bool TouchesTheWallet(string migration) =>
        WritesTheWallet(migration) || WalletName().IsMatch(Plain(LineComment().Replace(BlockComment().Replace(migration, " "), " ")));

    /// <summary>
    /// With and without each kind of comment. What looks like one may be code, such as the "--" in "left--;", and a real one
    /// may stand in the middle of a statement.
    /// </summary>
    private static IEnumerable<string> Readings(string code) =>
        from block in new[] { code, BlockComment().Replace(code, " ") }
        from line in new[] { block, LineComment().Replace(block, " ") }
        from slashes in new[] { line, SlashComment().Replace(line, " ") }
        select Plain(slashes);

    /// <summary>Without quotes, the plus between two strings and line breaks.</summary>
    private static string Plain(string code) => Noise().Replace(code, " ");

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockComment();

    [GeneratedRegex(@"--[^\n]*")]
    private static partial Regex LineComment();

    [GeneratedRegex(@"//[^\n]*")]
    private static partial Regex SlashComment();

    [GeneratedRegex(@"[\s""\\+$@]+")]
    private static partial Regex Noise();

    [GeneratedRegex(
        @"\b(INSERT INTO|UPDATE|DELETE FROM|MERGE INTO|COPY|(TRUNCATE|ALTER TABLE|DROP (TABLE|TRIGGER|INDEX|VIEW|RULE|POLICY|FUNCTION|SCHEMA))\b[^;]*?)( ONLY)? (public ?\. ?)?wallet(_ledger)?\b(?! ?\.)",
        RegexOptions.IgnoreCase)]
    private static partial Regex WalletWrite();

    [GeneratedRegex(@"\bwallet(_ledger)?\b|(?<!EXECUTE FUNCTION )\brefuse_change\b|session_replication_role", RegexOptions.IgnoreCase)]
    private static partial Regex WalletName();
}
