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
        Assert.Equal("hello from " + TestConfig.Shipped.Version, await phone.Service<IGreetingService>().GetGreeting());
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
        var found = Directory.EnumerateFiles(ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => WritesTheWallet().IsMatch(File.ReadAllText(file))).Select(Path.GetFileName);
        Assert.Equal(["PlayerWallet.cs"], found);
    }

    private static string ServerSource([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Game.Server");

    [GeneratedRegex(@"\.Migrations\.(\d{4})_[a-z0-9_]+\.sql$")]
    private static partial Regex MigrationName();

    [GeneratedRegex("[A-Z]")]
    private static partial Regex UpperCase();

    [GeneratedRegex(@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|TRUNCATE|COPY)\s+(ONLY\s+)?wallet(_ledger)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex WritesTheWallet();
}
