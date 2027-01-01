using System.Diagnostics;
using Game.Config;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Wallet;
using Newtonsoft.Json.Linq;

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
        // One with a number may not get worse, and may not lose its number.
        var numbered = new OpenFindings("", [new("fight", "some change", 15)]);
        Assert.Empty(numbered.Surprises([new("fight", "", 15)]));
        Assert.Equal("worse: fight. 14%.", Assert.Single(numbered.Surprises([new("fight", "14%.", 14)])));
        Assert.Single(numbered.Surprises([new("fight", "")]));
        Assert.All(OpenFindings.Shipped.Findings.Where(finding => finding.Id.StartsWith("real_fight:", StringComparison.Ordinal)), finding => Assert.NotNull(finding.Least));
    }

    // ---- What turns it red ----

    /// <summary>The Ascended tier is closed at the launch (R79). With these changes it is open, as it was, so that what it costs can still be measured.</summary>
    private static readonly (string File, string From, string To)[] Ascension =
    [
        ("units", "\"tier\": \"awakened\"", "\"tier\": \"ascended\""),
        ("stages", ", \"closed\": \"the game starts without the Ascended tier, it comes with the first big update (ruling R79)\"", ""),
        ("stages", "\"ratesBp\": { \"ascended\": 0, \"star5\": 10000,", "\"ratesBp\": { \"ascended\": 10000, \"star5\": 0,"),
        ("stages", "\"multiFloor\": \"star5\", \"redraws\"", "\"multiFloor\": \"ascended\", \"redraws\""),
    ];

    /// <summary>The shop takes none, so that only the step is left to use cores.</summary>
    private static readonly (string File, string From, string To)[] NoCoresInTheShop = [("shop", "\"id\": \"raid_core\", \"count\": ", "\"id\": \"raid_core\", \"count\": 90")];

    /// <summary>In the first month a daily player still uses his raid cores, once the tier is open. If ascending can never be paid, they only pile up.</summary>
    [Fact]
    public void OnlyGrows()
    {
        var good = Run(6, 30, Ascension);
        // Without a banner for heroes, as here, nobody gets tokens for souls. Whoever plays now and then saves for his first hero longer than this month, and that is no pile.
        var daily = good with { Assumptions = good.Assumptions with { Types = [.. good.Assumptions.Types.Where(type => type.Id == Checks.FreeDaily)] } };
        Assert.DoesNotContain(Checks.OnlyGrows(daily), finding => finding.Id is "only_grows:raid_core" or "only_grows:soul" or "only_grows:gold");

        var tooDear = Run(6, 30, [.. Ascension, .. NoCoresInTheShop, ("growth", "\"raid_core\", \"count\": 10", "\"raid_core\", \"count\": 9000")]);
        Assert.Contains(Checks.OnlyGrows(tooDear), finding => finding.Id == "only_grows:raid_core");

        // The way out of the config itself: with a reason, and the report shows it.
        var marked = Run(6, 30, [.. Ascension, .. NoCoresInTheShop, ("growth", "\"raid_core\", \"count\": 10", "\"raid_core\", \"count\": 9000"), ("growth", "\"kind\": \"raid_core\", \"limit\": 999999", "\"kind\": \"raid_core\", \"limit\": 999999, \"unspendable\": \"for a test\"")]);
        Assert.DoesNotContain(Checks.OnlyGrows(marked), finding => finding.Id == "only_grows:raid_core");
    }

    [Fact]
    public void FreePlayer()
    {
        // Shipped: he awakens in time, wins the raid, and gets the crystals of the spec.
        Assert.Empty(Checks.FreePlayer(Run(6, 90)));
        // Without the crystals of the events every month has too few, with four more a day each has too many.
        var months = new[] { "free_crystals_month_1", "free_crystals_month_2", "free_crystals_month_3" };
        Assert.Equal(months, Checks.FreePlayer(Run(6, 90, ("shop", "\"id\": \"crystals\", \"count\": 10 }]", "\"id\": \"crystals\", \"count\": 1 }]"))).Select(finding => finding.Id));
        Assert.Equal(months, Checks.FreePlayer(Run(6, 90, DayStages(5))).Select(finding => finding.Id));
        // What only a new account gets changes only the first month. A login week that gives a little more is felt in the later ones.
        Assert.Equal(months[..1], Checks.FreePlayer(Run(6, 90, ("missions", "\"goal\": 28, \"rewards\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 30", "\"goal\": 28, \"rewards\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 130"))).Select(finding => finding.Id));
        Assert.Equal(months[1..], Checks.FreePlayer(Run(6, 90, ("missions", "\"id\": \"crystals\", \"count\": 7", "\"id\": \"crystals\", \"count\": 14"))).Select(finding => finding.Id));

        Assert.Equal(["awaken_by_day_7"], Checks.FreePlayer(Run(6, 7, Souls(3000))).Select(finding => finding.Id));
        Assert.Equal(["raid_by_day_21"], Checks.FreePlayer(Run(6, 21, ("stages", "\"weekly_raid\", \"rank\": 20", "\"weekly_raid\", \"rank\": 40"))).Select(finding => finding.Id));
    }

    /// <summary>The edges themselves are still right. One more or less is not, and it is the average over the start dates that counts.</summary>
    [Theory]
    [InlineData(0, 539, 539, true)]
    [InlineData(0, 540, 540, false)]
    [InlineData(0, 660, 660, false)]
    [InlineData(0, 661, 661, true)]
    [InlineData(1, 199, 199, true)]
    [InlineData(1, 200, 200, false)]
    [InlineData(1, 240, 240, false)]
    [InlineData(1, 241, 241, true)]
    [InlineData(2, 200, 280, false)]
    [InlineData(2, 200, 282, true)]
    public void TheEdgesOfTheCrystals(int month, int one, int other, bool isFinding)
    {
        Life With(int crystals)
        {
            var purse = new Purse(3) { Month = month };
            purse.Get(WalletItems.Crystals, crystals, "test");
            purse.Get(WalletItems.Crystals, 1_000, Purse.Bought);
            return Base.Value.Of(Checks.FreeDaily).First() with { Purse = purse };
        }

        var outcome = Base.Value with { Assumptions = Base.Value.Assumptions with { Days = 90 }, Starts = [[With(one)], [With(other)]] };
        Assert.Equal(isFinding, Checks.FreePlayer(outcome).Any(finding => finding.Id == $"free_crystals_month_{month + 1}"));
    }

    /// <summary>"A free daily player can" means nine of ten.</summary>
    [Fact]
    public void EightOfTenAreNotEnough()
    {
        var ten = Run(10, 21);
        Assert.Empty(Checks.FreePlayer(ten));
        foreach (var (what, id) in new[] { ("awakened", "awaken_by_day_7"), ("won a Weekly Raid", "raid_by_day_21") })
        {
            Assert.Empty(Checks.FreePlayer(Without(1)));
            Assert.Equal([id], Checks.FreePlayer(Without(2)).Select(finding => finding.Id));

            Outcome Without(int players) => ten with
            {
                Lives = [.. ten.Of(Checks.FreeDaily).Select((life, i) => i >= players ? life : life with { FirstDay = life.FirstDay.Where(line => line.Key != what).ToDictionary() })],
            };
        }
    }

    /// <summary>One stone more or less in a month is chance. Ten of a thing are a pile, and one of them used is a use.</summary>
    [Theory]
    [InlineData(9, 0, false)]
    [InlineData(10, 0, true)]
    [InlineData(10, 1, false)]
    [InlineData(100, 9, true)]
    public void AFewAreNoPile(int came, int went, bool isFinding)
    {
        var purse = new Purse(1);
        purse.Get("stone_physical", came, "test");
        purse.Pay("stone_physical", went, "test");
        var outcome = Base.Value with { Lives = [Base.Value.Of(Checks.FreeDaily).First() with { Purse = purse }] };
        Assert.Equal(isFinding ? ["only_grows:stone_physical"] : [], Checks.OnlyGrows(outcome).Select(finding => finding.Id));
    }

    /// <summary>No fault, but the report names it: a few came, and nobody used one.</summary>
    [Theory]
    [InlineData(9, 0, true)]
    [InlineData(9, 1, false)]
    [InlineData(10, 0, false)]
    [InlineData(0, 0, false)]
    public void AFewThatNobodyUsesAreNamed(int came, int went, bool isNamed)
    {
        var purse = new Purse(3) { Month = 2 };
        purse.Get("stone_physical", came, "test");
        purse.Pay("stone_physical", went, "test");
        var nothing = new Purse(3);
        var outcome = Shipped.Value.Outcome with { Lives = [.. Shipped.Value.Outcome.Lives.Select(life => life with { Purse = life.Type.Id == Checks.FreeDaily ? purse : nothing })] };
        Assert.Equal(isNamed ? ["stone_physical"] : [], Checks.FewAndUnused(outcome));
        Assert.Equal(isNamed, ReportText.Of(outcome, [], [], OpenFindings.Shipped).Contains("nobody used one: stone physical.", StringComparison.Ordinal));
    }

    /// <summary>While the shop of an event is open its currency may still be spent. Once it has closed, what lies there is a pile.</summary>
    [Theory]
    [InlineData(30, false)] // 30 January 2027: the choir sings until 1 February
    [InlineData(38, false)] // its shop is open for a week more
    [InlineData(39, true)]
    public void AnEventThatStillRunsIsNoPile(int days, bool isFinding)
    {
        var purse = new Purse(1);
        purse.Get("choir_sheet", 70, "test");
        var outcome = Base.Value with { Lives = [Base.Value.Of(Checks.FreeDaily).First() with { Purse = purse }], Assumptions = Base.Value.Assumptions with { Days = days } };
        Assert.Equal(isFinding ? ["only_grows:choir_sheet"] : [], Checks.OnlyGrows(outcome).Select(finding => finding.Id));
    }

    /// <summary>The day on which an account is made moves a season or an event into another month, so one date alone says little.</summary>
    [Fact]
    public void CrystalsAreAnAverageOverStartDates()
    {
        var outcome = Shipped.Value.Outcome;
        Assert.Equal(7, outcome.Starts.Count);
        var middles = outcome.Starts.Select(lives => Checks.Middle(lives.Select(life => life.FreeCrystals(1)))).ToList();
        Assert.True(middles.Max() - middles.Min() > 20, $"all start dates give about the same: {string.Join(", ", middles)}");
        Assert.Equal(middles.Average(), outcome.FreeCrystals(1), 0.5);
    }

    // ---- Growth that lasts until the first big update (T-145) ----

    /// <summary>Awakening costs what it always did. The step to Ascended keeps its price in the file, and nobody can take it.</summary>
    [Fact]
    public void AscendIsClosed()
    {
        var steps = Shipped.Value.Outcome.Rules.Config.Tables.GrowthStepTable;
        string Price(string step) => string.Join(", ", steps.FindById(step).Costs.Select(cost => $"{cost.Count} {(cost.OfUnit ? "fragment" : cost.Id)}"));
        Assert.Equal(("30 soul, 5 fragment, 200000 gold", "60 soul, 10 raid_core, 500000 gold"), (Price("awaken"), Price("ascend")));
        Assert.Equal("30 soul, 150 soul, 200000 gold", string.Join(", ", Assert.Single(steps.FindById("awaken").OrCosts).Select(cost => $"{cost.Count} {cost.Id}")));
        Assert.All(Shipped.Value.Outcome.Lives, life => Assert.Equal((0, false), (life.Days[90].Ascended, life.FirstDay.ContainsKey("open Ascension"))));
        Assert.Contains(Shipped.Value.Outcome.Lives, life => life.Days[90].Awakened > 0);
    }

    /// <summary>Raid cores buy Bond Stones and the best items, each line so many times a month, and a free daily player does buy them.</summary>
    [Fact]
    public void CoresHaveAUse()
    {
        var rules = Shipped.Value.Outcome.Rules;
        Assert.Null(rules.Goods.Single(good => good.Id == "raid_core").Unspendable);
        var lines = rules.Config.Tables.ShopRowTable.All.SelectMany(shop => shop.Lines).Where(line => line.Price.Any(cost => cost.Id == "raid_core")).ToList();
        Assert.All(lines, line => Assert.Equal(StockPeriod.Month, line.Stock!.Per));
        Assert.Contains(lines, line => line.Gives.Any(gain => gain.Id == "break_stone"));
        // Every best item but the one of the Giant Boss, which is not for sale (spec 9.4).
        Assert.Equal(rules.Config.Tables.EquipmentTable.All.Where(item => item.Stars == 5 && item.Id != "eq_yoke_hammer").Select(item => item.Id).Order(StringComparer.Ordinal),
            lines.SelectMany(line => line.Gives).Where(gain => gain.Kind == RewardKind.Equipment).Select(gain => gain.Id!).Order(StringComparer.Ordinal));
        Assert.InRange(UsedPercent(Shipped.Value.Outcome, "raid_core"), LeastUsedInMonthThree, 200);
    }

    /// <summary>A quarter, from the ticket: what is left may be kept for the next hero, but the pile must not be all there is.</summary>
    private const int LeastUsedInMonthThree = 25;

    private static long UsedPercent(Outcome outcome, string item)
    {
        var lives = outcome.Of(Checks.FreeDaily).ToList();
        return lives.Sum(life => life.Purse.Went(item, 2)) * 100 / lives.Sum(life => life.Purse.Came(item, 2));
    }

    /// <summary>As shipped, and in a copy in which awakened heroes may go to level 90, as they may after the last chapter of the plan. Ten heroes, and the banners of one hero are open in both.</summary>
    [Fact]
    public void TheMiddleOfMonthThree()
    {
        foreach (var outcome in new[] { Shipped.Value.Outcome, Run(12, 90, ("growth", "\"tier\": \"awakened\", \"levelCap\": 75", "\"tier\": \"awakened\", \"levelCap\": 90")) })
        {
            Assert.Contains(outcome.Rules.OpenBanners(new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero)), banner => banner.Row.Kind == BannerKind.Limited);
            foreach (var item in new[] { "gold", "soul", "raid_core" })
                Assert.True(UsedPercent(outcome, item) >= LeastUsedInMonthThree, $"cap {outcome.Rules.Config.Growth!.Tiers.Single(tier => tier.Tier == Tier.Awakened).LevelCap}: only {UsedPercent(outcome, item)}% of {item} is used in month 3");
        }
    }

    /// <summary>
    /// The plan guessed day 45 to 90 for four heroes at the cap, and said that the run decides. The run says day 20. It cannot be day 45 with the prices of spec 7.3: a Giant Boss surely gives a
    /// soul (spec 9.4), so now one and not 2.6, and a free daily player wins about 17 a day. Even with the giants at 25 energy, the most that spec 11.2 allows, it was day 27. So the lower edge is
    /// what holds the rate of souls and XP where it is. The upper edge is that of the plan. What lasts after it is TheGate.
    /// </summary>
    [Fact]
    public void FourAtTheCap()
    {
        Assert.Equal(75, Shipped.Value.Outcome.Rules.Config.Growth!.Tiers.Single(tier => tier.Tier == Tier.Awakened).LevelCap);
        Assert.InRange(MiddleDay(Shipped.Value.Outcome, Checks.FourAtTheCap), 18, 90);
    }

    /// <summary>Four heroes at the cap, with 5 breaks and three 5-star items: half of the daily players have them when Ascended may open (docs/POWER_PLAN.md, part 8), and not long before.</summary>
    [Fact]
    public void TheGate()
    {
        var daily = Assumptions.Shipped.Smaller(12, 330);
        var outcome = Simulation.Run(Config, daily with { Starts = 1, OtherVisits = [], Types = [.. daily.Types.Where(type => type.Id == Checks.FreeDaily)] });
        Assert.InRange(MiddleDay(outcome, Checks.FourComplete), 150, 330);
        // And each month until the earliest day of the gate has something to grow: gold is still used.
        for (var month = 0; month < 5; month++)
            Assert.True(outcome.Lives.Sum(life => life.Purse.Went("gold", month)) * 10 >= outcome.Lives.Sum(life => life.Purse.Came("gold", month)), $"nothing to grow in month {month + 1}");
    }

    private static long MiddleDay(Outcome outcome, string what) => Checks.Middle(outcome.Of(Checks.FreeDaily).Select(life => (long)life.FirstDay.GetValueOrDefault(what, int.MaxValue)));

    /// <summary>No hero begins under 5 stars, so no step takes what the shrine stages give. The exchange does, and without it the validator says so.</summary>
    [Fact]
    public void TheShrineGivesSomethingOfUse()
    {
        var files = ConfigFiles.FromFolder(Config);
        var shop = ConfigLoader.Parse(files, "shop");
        shop["shops"]!.Single(one => (string?)one["id"] == "sh_shrine").Remove();
        var useless = new Game.Config.Validator.ConfigValidator().Check(files.With("shop", shop.ToString())).Where(problem => problem.Reason.StartsWith("nobody can use it", StringComparison.Ordinal)).Select(problem => problem.Id);
        Assert.Equal(from size in new[] { "large", "medium", "small" } from element in new[] { "dark", "earth", "fire", "light", "water" } select $"{size}_{element}", useless.Order(StringComparer.Ordinal));
        // And it is used: the daily player plays there when nothing is more urgent.
        Assert.Contains(Shipped.Value.Outcome.Of(Checks.FreeDaily), life => Enumerable.Range(0, 3).Any(month => life.Purse.Spent("large_fire", "shops", month) > 0));
    }

    /// <summary>Nobody buys a Bond Stone for heroes that have all their breaks, or pays with the souls for which a hero waits.</summary>
    [Fact]
    public void OnlyWhatHelpsIsBought()
    {
        var player = NewPlayer(new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero), out var rules);
        foreach (var stage in rules.Places.Keys.Where(id => id.StartsWith("s1_", StringComparison.Ordinal)).OrderBy(id => int.Parse(id[3..])))
        {
            Assert.True(player.Fight(rules.Places[stage], How.Alone, won: true, []));
            player.PassHome();
            player.Grow();
        }
        player.Purse.Get("raid_core", 20, "test");
        player.Shop();
        // All kinds together lack far more than two, so the stock of the month goes.
        Assert.Equal((0, 2), (player.Purse.Held("raid_core"), player.Purse.Held("break_stone")));
        player.Purse.Get("break_stone", 5L * player.Units.Count, "test");
        player.Grow();
        Assert.All(player.Units.GroupBy(unit => unit.Unit), same => Assert.Equal(5, same.Max(unit => unit.State.Breaks)));
        player.Now = player.Now.AddDays(40);
        player.Purse.Get("raid_core", 20, "test");
        player.Shop();
        Assert.Equal(20, player.Purse.Held("raid_core"));
    }

    private sealed class TestIncome(Rules rules) : IIncome
    {
        private int _wins;
        public string Name => "test income";
        public IEnumerable<(string Item, long Count)> Visit(Player player)
        {
            Assert.NotEmpty(rules.Places);
            yield return ("dupe_token", _wins);
            _wins = 0;
        }
        public void Counted(string kind, int count)
        {
            if (kind == MissionKinds.StageWon) _wins += count;
        }
    }

    /// <summary>A pass or an expedition is a class in a file of its own. It hears what the missions hear, and what it gives stands in the book under its name.</summary>
    [Fact]
    public void AnotherIncomeCanBeAdded()
    {
        var small = Assumptions.Shipped.Smaller(2, 3);
        var outcome = Simulation.Run(Config, small, rules => new TestIncome(rules));
        Assert.All(outcome.Of(Checks.FreeDaily), life => Assert.Contains(life.Purse.Sources("dupe_token", 0), line => line.From == "test income" && line.Count > 20));
        Assert.DoesNotContain(Simulation.Run(Config, small).Lives, life => life.Purse.Sources("dupe_token", 0).Any(line => line.From == "test income"));
    }

    // ---- What a sensible player does, and what the server does for him ----

    /// <summary>The shop of an event sells 10 crystals for 300 of its currency, three times. Whoever earned that many has them, however rarely he plays.</summary>
    [Fact]
    public void NobodyWastesTheBellsOfAnEvent()
    {
        var casual = Assumptions.Shipped.Smaller(80, 90);
        var lives = Simulation.Run(Config, casual with { Types = [.. casual.Types.Where(type => type.Id == "free_casual")] }).Lives;
        var months = Enumerable.Range(0, 3).ToList();
        var currencies = ServerConfig.Load(Config).Live.Tables.GameEventTable.All.Select(it => it.Currency!).ToList();
        Assert.Contains(lives, life => life.Purse.Came("market_bell", 2) is >= 300 and < 900);
        Assert.Equal(lives.Select(life => currencies.Sum(item => Math.Min(3, months.Sum(month => life.Purse.Came(item, month)) / 300) * 10)),
            lives.Select(life => months.Sum(month => life.Purse.Sources(WalletItems.Crystals, month).Where(line => line.From == "shops").Sum(line => line.Count))));
    }

    /// <summary>As long as the event runs there may be something better to save for. Bells for gold are for its end.</summary>
    [Fact]
    public void GoldForBellsWaitsForTheEnd()
    {
        var player = NewPlayer(new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero), out var rules);
        foreach (var stage in rules.Places.Keys.Where(id => id.StartsWith("s1_", StringComparison.Ordinal)).OrderBy(id => int.Parse(id[3..])))
        {
            Assert.True(player.Fight(rules.Places[stage], How.Alone, won: true, []));
            // The first session sends him home, to his units and back.
            player.PassHome();
            player.Grow();
        }
        Assert.True(player.CanUse(Game.Server.Progress.Feature.Shop));
        // Three times 300 for crystals, and 10 more.
        player.Purse.Get("market_bell", 910, "test");
        player.Shop();
        Assert.Equal((10, 0), (player.Purse.Held("market_bell"), player.Purse.Sources(WalletItems.Gold, 0).Where(line => line.From == "shops").Sum(line => line.Count)));
        player.Now = new(2027, 3, 16, 12, 0, 0, TimeSpan.Zero);
        player.Shop();
        Assert.Equal((0, 1_000), (player.Purse.Held("market_bell"), player.Purse.Sources(WalletItems.Gold, 0).Where(line => line.From == "shops").Sum(line => line.Count)));
    }

    /// <summary>In the free first week a stage costs nothing. Its bells come with the first win, and not again (ruling R57).</summary>
    [Fact]
    public void AFreeStageGivesBellsOnce()
    {
        var player = NewPlayer(new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero), out var rules);
        player.EventRuns = true;
        var place = rules.Places["s1_1"];
        Assert.Equal(0, player.CostOf(place, How.Alone));
        Assert.True(player.Fight(place, How.Alone, won: true, []));
        Assert.Equal(place.Stage.Energy, player.Purse.Held("market_bell"));
        Assert.True(player.Fight(place, How.Alone, won: true, []));
        Assert.Equal(place.Stage.Energy, player.Purse.Held("market_bell"));
    }

    /// <summary>No banner with units is open, so no life shows this: a copy that no unit can use any more is worth tokens.</summary>
    [Fact]
    public void ACopyTooManyBecomesTokens()
    {
        // More breaks than in the shipped config, and all of them can be had at once.
        var player = NewPlayer(new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero), out var rules, With(("growth", "\"levelCap\": 70, \"maxBreaks\": 5", "\"levelCap\": 70, \"maxBreaks\": 7"), ("growth", "\"levelCap\": 75, \"maxBreaks\": 5", "\"levelCap\": 75, \"maxBreaks\": 7")));
        var kind = player.Units[0].Unit;
        var line = rules.Box.Duplicates.Single(line => line.Type == rules.Config.Tables.UnitTable.FindById(kind).Tier);
        for (var copy = 0; copy < 20 && Breaks() < line.LastBreak; copy++)
        {
            Assert.Equal(0, player.Purse.Held(rules.Box.DupeToken));
            player.AddUnit(kind, 1);
            player.Grow();
        }
        Assert.Equal(line.LastBreak, Breaks());
        var units = player.Units.Count;
        player.AddUnit(kind, 1);
        Assert.Equal((units, line.Tokens), (player.Units.Count, player.Purse.Held(rules.Box.DupeToken)));

        int Breaks() => player.Units.Where(unit => unit.Unit == kind).Max(unit => unit.State.Breaks);
    }

    /// <summary>While a limited hero is there the crystals go to his banner, and afterwards to the one for equipment. What comes out of that one is not called a unit.</summary>
    [Fact]
    public void HeroesArePulledWhileTheirBannerIsOpen()
    {
        Assert.All(Shipped.Value.Outcome.Of(Checks.FreeDaily), life => Assert.InRange(life.Days[90].UnitsPulled, 11, 1_000));
        Assert.All(Shipped.Value.Outcome.Lives, life => Assert.Equal(0, life.Days[30].EquipmentPulled));
        Assert.Contains(Shipped.Value.Outcome.Lives, life => life.Days[90].EquipmentPulled > 0);
        Assert.DoesNotContain("No banner with units is open", Shipped.Value.Report, StringComparison.Ordinal);
    }

    /// <summary>The bosses are really fought, and a team that loses there is a finding.</summary>
    [Fact]
    public void RealFightsAreAFinding()
    {
        Assert.Contains(Shipped.Value.Fights, fight => fight.Stage == "fire_giant_advanced");
        Assert.Contains(Shipped.Value.Fights, fight => fight.Stage.StartsWith("raid_", StringComparison.Ordinal));
        Assert.Equal([("real_fight:b", 49)], RealFights.Findings([new("a", 50, 0, 50), new("b", 49, 99, 50)]).Select(finding => (finding.Id, finding.Number ?? -1)));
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
    [InlineData("drops", "\"id\": \"soul\", \"count\": 1 }, \"chanceBp\": 10000", "\"id\": \"soul\", \"count\": 5 }, \"chanceBp\": 10000", "souls", +1)]
    [InlineData("raids", "\"id\": \"raid_core\", \"count\": 3", "\"id\": \"raid_core\", \"count\": 1", "raid cores", -1)]
    [InlineData("social", "\"firstBattlesMost\": 100", "\"firstBattlesMost\": 10", "crystals of meeting", -1)]
    [InlineData("social", "\"id\": \"guild_mark\", \"count\": 50", "\"id\": \"guild_mark\", \"count\": 90", "guild marks", +1)]
    [InlineData("arena", "\"beginnerWins\": 10", "\"beginnerWins\": 60", "arena medals", -1)]
    // Not "medals used": everybody spends all that he has, whatever one line costs, so only the rest that is too little for anything moves there.
    [InlineData("shop", "\"id\": \"arena_medal\", \"count\": 200", "\"id\": \"arena_medal\", \"count\": 900", "souls bought", -1)]
    [InlineData("banners", "\"crystalsMulti\": 50", "\"crystalsMulti\": 55", "pulls", -1)]
    [InlineData("equipment", "\"id\": \"enhance_small\", \"count\": 27", "\"id\": \"enhance_small\", \"count\": 90", "enhance used", +1)]
    public void SameRules(string file, string from, string to, string what, int moves)
    {
        // Nobody ascends at the launch.
        (string, string, string)[] open = what == "ascended" ? Ascension : [];
        var (before, after) = (Measure(open.Length > 0 ? Run(4, 30, open) : Base.Value, what), Measure(Run(4, 30, [.. open, (file, from, to)]), what));
        Assert.True(Math.Sign(after - before) == moves, $"{file}.json: {from} is now {to}, and \"{what}\" went from {before} to {after}");
    }

    private static readonly Lazy<Outcome> Base = new(() => Run(4, 30));

    private static double Measure(Outcome outcome, string what) => outcome.Lives.Sum(life => what switch
    {
        "rank" => life.Days[30].Rank,
        "level" => life.Days[30].TeamLevel,
        "ascended" => life.Days[30].Ascended,
        "pulls" => life.Days[30].UnitsPulled + life.Days[30].EquipmentPulled,
        "crystals for energy" => life.Purse.Spent(WalletItems.Crystals, "energy", 0),
        "crystals of login" => From(life, WalletItems.Crystals, "login"),
        "crystals of missions" => From(life, WalletItems.Crystals, "missions"),
        "crystals of meeting" => From(life, WalletItems.Crystals, "first battle together"),
        "day of awakening" => life.FirstDay.GetValueOrDefault("open Awakening", 99),
        "souls" => From(life, "soul", "stages"),
        "raid cores" => life.Purse.Came("raid_core", 0),
        "guild marks" => life.Purse.Came("guild_mark", 0),
        "arena medals" => life.Purse.Came("arena_medal", 0),
        "souls bought" => From(life, "soul", "shops"),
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

    /// <summary>Through the first session.</summary>
    private static Player NewPlayer(DateTimeOffset madeAt, out Rules rules, string? config = null)
    {
        rules = new(ServerConfig.Load(config ?? Config), madeAt);
        var player = new Player(rules, new(1, 1), madeAt, 1);
        player.Begin(allUnits: false);
        return player;
    }

    private static (string File, string From, string To) DayStages(int crystals) =>
        ("missions", "\"goal\": 3, \"rewards\": [{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": 1", $"\"goal\": 3, \"rewards\": [{{ \"kind\": \"currency\", \"id\": \"crystals\", \"count\": {crystals}");

    private static (string File, string From, string To) Souls(int count) => ("growth", "\"id\": \"soul\", \"count\": 30 }", $"\"id\": \"soul\", \"count\": {count} }}");

    private static string Everything(Outcome outcome) => string.Join('\n', outcome.Lives.Select(life => string.Join('\n',
        [life.Type.Id, .. life.Days.Values.Select(day => day.ToString()), .. life.Purse.Items.Order(StringComparer.Ordinal).Select(item => $"{item} {life.Purse.Held(item)}")])));

    /// <summary>A small run on the shipped config, or on one with other numbers. The server's own validator has to accept those too.</summary>
    private static Outcome Run(int playersOfEach, int days, params (string File, string From, string To)[] changes) => Simulation.Run(With(changes), Assumptions.Shipped.Smaller(playersOfEach, days));

    /// <returns>The folder of a config with these changes.</returns>
    private static string With(params (string File, string From, string To)[] changes)
    {
        var files = ConfigFiles.FromFolder(Config);
        foreach (var (file, from, to) in changes)
        {
            var text = files.Text(file)!;
            Assert.Contains(from, text, StringComparison.Ordinal);
            files = files.With(file, text.Replace(from, to, StringComparison.Ordinal));
        }
        // None sells a stronger class (ruling R83), so with the Ascended tier for all there is no banner for heroes, and those of the limited banners come with the free draw.
        if (changes.Any(change => change.To.Contains("\"tier\": \"ascended\"", StringComparison.Ordinal)))
        {
            var (units, banners, stages) = (ConfigLoader.Parse(files, "units"), ConfigLoader.Parse(files, "banners"), ConfigLoader.Parse(files, "stages"));
            banners["banners"] = new JArray(banners["banners"]!.Where(banner => (string?)banner["kind"] == "equipment"));
            foreach (var unit in units["units"]!.OfType<JObject>().Where(unit => unit.Remove("standardFrom"))) ((JArray)stages["rules"]!["firstSession"]!["freeSummon"]!["pool"]!).Add((string)unit["id"]!);
            files = files.With("units", units.ToString()).With("banners", banners.ToString()).With("stages", stages.ToString());
        }
        // What is sold for money has to fit the banners and the tiers of the units. The simulator does not read it, so then nothing is sold.
        if (changes.Any(change => change.File is "banners" or "units"))
        {
            var money = ConfigLoader.Parse(files, "money");
            money["offers"] = new JArray();
            files = files.With("money", money.ToString());
        }
        var folder = Path.Combine(AppContext.BaseDirectory, "test-configs", files.Version);
        Directory.CreateDirectory(folder);
        foreach (var name in files.Present) File.WriteAllText(Path.Combine(folder, $"{name}.json"), files.Text(name));
        return folder;
    }
}
