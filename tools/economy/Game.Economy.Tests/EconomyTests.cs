using System.Diagnostics;
using Game.Config;
using Game.Server.Wallet;

namespace Game.Economy.Tests;

/// <summary>What spec 11.5 asks of the economy simulator. All in one class, so that the big run and its clock have the machine for themselves.</summary>
public class EconomyTests
{
    private static readonly string Config = Path.Combine(AppContext.BaseDirectory, "config");

    // ---- The shipped config, with all players ----

    private sealed record Big(Outcome Outcome, IReadOnlyList<RealFights.Line> Fights, IReadOnlyList<Finding> Findings, string Report, TimeSpan Work);

    private static readonly Lazy<Big> Shipped = new(() =>
    {
        var before = Process.GetCurrentProcess().TotalProcessorTime;
        var outcome = Simulation.Run(Config, Assumptions.Shipped);
        var fights = RealFights.Play(outcome);
        var findings = Checks.All(outcome, fights);
        return new(outcome, fights, findings, ReportText.Of(outcome, fights, findings, OpenFindings.Shipped), Process.GetCurrentProcess().TotalProcessorTime - before);
    });

    /// <summary>REPORT.md was written by another run, on another day: if it is the same to the letter, the same seed gives the same result.</summary>
    [Fact]
    public void Repeatable()
    {
        Assert.Equal(1_000, Shipped.Value.Outcome.Lives.Count);
        Assert.Equal(4, Shipped.Value.Outcome.Lives.Select(life => life.Type.Id).Distinct().Count());
        Assert.Equal(90, Shipped.Value.Outcome.Assumptions.Days);
        var written = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "REPORT.md"));
        Assert.True(written == Shipped.Value.Report, "tools/economy/REPORT.md is not what this config gives. Write it again: dotnet run -c Release --project tools/economy/Game.Economy");
    }

    /// <summary>Only the seed decides, not which player a core happens to take first.</summary>
    [Fact]
    public void AnotherSeedIsAnotherLife()
    {
        var small = Assumptions.Shipped.Smaller(3, 30);
        Assert.Equal(Everything(Simulation.Run(Config, small)), Everything(Simulation.Run(Config, small)));
        Assert.NotEqual(Everything(Simulation.Run(Config, small)), Everything(Simulation.Run(Config, small with { Seed = small.Seed + 1 })));
    }

    /// <summary>Of the processor and for four cores, as GitHub has: what else runs on a machine must not turn it red.</summary>
    [Fact]
    public void UnderAMinute() => Assert.InRange(Shipped.Value.Work.TotalSeconds / 4, 0, 60);

    /// <summary>A new fault turns it red, and so does a repaired one that is still listed in open-findings.json.</summary>
    [Fact]
    public void NothingNewIsWrong() => Assert.Empty(OpenFindings.Shipped.Surprises(Shipped.Value.Findings));

    [Fact]
    public void TheListOfFindingsKnowsNewAndRepaired()
    {
        var known = new OpenFindings("", [new("old", "some change"), new("still", "some change")]);
        Assert.Equal(["new: fresh. It broke.", "repaired: old. Take it out of open-findings.json."], known.Surprises([new("fresh", "It broke."), new("still", "As before.")]));
        Assert.Empty(known.Surprises([new("old", ""), new("still", "")]));
        Assert.All(OpenFindings.Shipped.Findings, finding => Assert.NotEmpty(finding.Repair));
    }

    // ---- What turns it red ----

    /// <summary>In the first month a daily player still uses his raid cores. If ascending can never be paid, they only pile up.</summary>
    [Fact]
    public void OnlyGrows()
    {
        var good = Run(6, 30);
        Assert.DoesNotContain(Checks.OnlyGrows(good), finding => finding.Id is "only_grows:raid_core" or "only_grows:soul" or "only_grows:gold");

        var tooDear = Run(6, 30, ("growth", "\"raid_core\", \"count\": 10", "\"raid_core\", \"count\": 9000"));
        Assert.Contains(Checks.OnlyGrows(tooDear), finding => finding.Id == "only_grows:raid_core");

        // The way out of the config itself: with a reason, and the report shows it.
        var marked = Run(6, 30, ("growth", "\"raid_core\", \"count\": 10", "\"raid_core\", \"count\": 9000"), ("growth", "\"kind\": \"raid_core\", \"limit\": 999999", "\"kind\": \"raid_core\", \"limit\": 999999, \"unspendable\": \"for a test\""));
        Assert.DoesNotContain(Checks.OnlyGrows(marked), finding => finding.Id == "only_grows:raid_core");
    }

    [Fact]
    public void FreePlayer()
    {
        // Shipped: he awakens in time and wins the raid, but gets too few crystals.
        var shipped = Checks.FreePlayer(Run(6, 90)).ToList();
        Assert.Equal(["free_crystals_month_2", "free_crystals_month_3"], shipped.Select(finding => finding.Id));

        // 226 in the second month is right. In the third there is an event on top: too many.
        var generous = Checks.FreePlayer(Run(6, 90, DayStages(4))).ToList();
        Assert.Equal(["free_crystals_month_3"], generous.Select(finding => finding.Id));

        Assert.Equal(["awaken_by_day_7"], Checks.FreePlayer(Run(6, 7, Souls(3000))).Select(finding => finding.Id));
        Assert.Equal(["raid_by_day_21"], Checks.FreePlayer(Run(6, 21, ("stages", "\"weekly_raid\", \"rank\": 20", "\"weekly_raid\", \"rank\": 40"))).Select(finding => finding.Id));
    }

    /// <summary>The bosses are really fought, and a team that loses there is a finding.</summary>
    [Fact]
    public void RealFightsAreAFinding()
    {
        Assert.Contains(Shipped.Value.Fights, fight => fight.Stage == "fire_giant_advanced");
        Assert.Contains(Shipped.Value.Fights, fight => fight.Stage.StartsWith("raid_", StringComparison.Ordinal));
        Assert.Equal(["real_fight:b"], RealFights.Findings([new("a", 50, 0, 50), new("b", 49, 99, 50)]).Select(finding => finding.Id));
    }

    // ---- The rules of the server ----

    /// <summary>
    /// One number of the config is another one, and the lives change the way it says. A rule or a number that was copied into the simulator would
    /// not notice.
    /// </summary>
    [Theory]
    [InlineData("energy", "\"regenMs\": 180000", "\"regenMs\": 360000", "rank", -1)]
    [InlineData("energy", "\"refillPrice\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 3", "\"refillPrice\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 6", "crystals for energy", +1)]
    [InlineData("missions", "\"id\": \"crystals\", \"count\": 30", "\"id\": \"crystals\", \"count\": 40", "crystals of login", +1)]
    [InlineData("missions", "\"goal\": 3, \"rewards\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 1", "\"goal\": 3, \"rewards\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 2", "crystals of missions", +1)]
    [InlineData("player_ranks", "\"xpPerEnergy\": 10", "\"xpPerEnergy\": 20", "rank", +1)]
    [InlineData("growth", "\"factor\": 40", "\"factor\": 80", "level", -1)]
    [InlineData("growth", "\"id\": \"raid_core\", \"count\": 10", "\"id\": \"raid_core\", \"count\": 900", "ascended", -1)]
    [InlineData("stages", "\"awakening\", \"chapter\": 2", "\"awakening\", \"chapter\": 3", "day of awakening", +1)]
    [InlineData("drops", "\"id\": \"soul\", \"count\": 2 }, \"chanceBp\": 7000", "\"id\": \"soul\", \"count\": 5 }, \"chanceBp\": 7000", "souls", +1)]
    [InlineData("raids", "\"id\": \"raid_core\", \"count\": 3", "\"id\": \"raid_core\", \"count\": 1", "raid cores", -1)]
    [InlineData("social", "\"firstBattlesMost\": 100", "\"firstBattlesMost\": 10", "crystals of meeting", -1)]
    [InlineData("social", "\"id\": \"guild_mark\", \"count\": 50", "\"id\": \"guild_mark\", \"count\": 90", "guild marks", +1)]
    [InlineData("arena", "\"beginnerWins\": 10", "\"beginnerWins\": 60", "arena medals", -1)]
    [InlineData("shop", "\"id\": \"arena_medal\", \"count\": 200", "\"id\": \"arena_medal\", \"count\": 230", "medals used", +1)]
    [InlineData("banners", "\"crystalsMulti\": 50", "\"crystalsMulti\": 55", "pulls", -1)]
    [InlineData("equipment", "\"id\": \"enhance_small\", \"count\": 27", "\"id\": \"enhance_small\", \"count\": 90", "enhance used", +1)]
    public void SameRules(string file, string from, string to, string what, int moves)
    {
        var (before, after) = (Measure(Base.Value, what), Measure(Run(4, 30, (file, from, to)), what));
        Assert.True(Math.Sign(after - before) == moves, $"{file}.json: {from} is now {to}, and \"{what}\" went from {before} to {after}");
    }

    private static readonly Lazy<Outcome> Base = new(() => Run(4, 30));

    private static double Measure(Outcome outcome, string what) => outcome.Lives.Sum(life => what switch
    {
        "rank" => life.Days[30].Rank,
        "level" => life.Days[30].TeamLevel,
        "ascended" => life.Days[30].Ascended,
        "pulls" => life.Days[30].Pulls,
        "crystals for energy" => life.Purse.Spent(WalletItems.Crystals, "energy", 0),
        "crystals of login" => From(life, WalletItems.Crystals, "login"),
        "crystals of missions" => From(life, WalletItems.Crystals, "missions"),
        "crystals of meeting" => From(life, WalletItems.Crystals, "first battle together"),
        "day of awakening" => life.FirstDay.GetValueOrDefault("open Awakening", 99),
        "souls" => From(life, "soul", "stages"),
        "raid cores" => life.Purse.Came("raid_core", 0),
        "guild marks" => life.Purse.Came("guild_mark", 0),
        "arena medals" => life.Purse.Came("arena_medal", 0),
        "medals used" => life.Purse.Went("arena_medal", 0),
        "enhance used" => life.Purse.Went("enhance_small", 0),
        _ => throw new ArgumentOutOfRangeException(nameof(what), what, null),
    });

    private static long From(Life life, string item, string from) => life.Purse.Sources(item, 0).Where(line => line.From == from).Sum(line => line.Count);

    // ---- The guesses ----

    [Fact]
    public void EveryGuessHasAReason()
    {
        Assert.Empty(Assumptions.Shipped.Problems());
        var first = Assumptions.Shipped.Types[0];
        var silent = Assumptions.Shipped with { Types = [first with { Why = first.Why.Where(line => line.Key != "sessionMinutes").ToDictionary() }] };
        Assert.Equal($"players.json, {first.Id}: sessionMinutes has no reason", Assert.Single(silent.Problems()));
        Assert.Throws<InvalidOperationException>(() => Simulation.Run(Config, silent));
    }

    [Fact]
    public void APurseNeverGoesBelowZero()
    {
        var purse = new Purse(1);
        purse.Get("gold", 5, "test");
        Assert.Throws<InvalidOperationException>(() => purse.Pay("gold", 6, "test"));
        Assert.Equal((5, 5, 0), (purse.Held("gold"), purse.Came("gold", 0), purse.Went("gold", 0)));
    }

    // ---- Helpers ----

    private static (string File, string From, string To) DayStages(int crystals) =>
        ("missions", "\"goal\": 3, \"rewards\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 1", $"\"goal\": 3, \"rewards\": [{{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": {crystals}");

    private static (string File, string From, string To) Souls(int count) => ("growth", "\"id\": \"soul\", \"count\": 30 }", $"\"id\": \"soul\", \"count\": {count} }}");

    private static string Everything(Outcome outcome) => string.Join('\n', outcome.Lives.Select(life => string.Join('\n',
        [life.Type.Id, .. life.Days.Values.Select(day => day.ToString()), .. life.Purse.Items.Order(StringComparer.Ordinal).Select(item => $"{item} {life.Purse.Held(item)}")])));

    /// <summary>A small run on the shipped config, or on one with other numbers. The server's own validator has to accept those too.</summary>
    private static Outcome Run(int playersOfEach, int days, params (string File, string From, string To)[] changes)
    {
        var files = ConfigFiles.FromFolder(Config);
        foreach (var (file, from, to) in changes)
        {
            var text = files.Text(file)!;
            Assert.Contains(from, text, StringComparison.Ordinal);
            files = files.With(file, text.Replace(from, to, StringComparison.Ordinal));
        }
        var folder = Path.Combine(AppContext.BaseDirectory, "test-configs", files.Version);
        Directory.CreateDirectory(folder);
        foreach (var name in files.Present) File.WriteAllText(Path.Combine(folder, $"{name}.json"), files.Text(name));
        return Simulation.Run(folder, Assumptions.Shipped.Smaller(playersOfEach, days));
    }
}
