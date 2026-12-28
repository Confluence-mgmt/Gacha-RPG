using Game.Config;
using Game.Config.Validator;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Drops;
using Game.Server.Growth;
using Game.Server.Tests.Box;
using Game.Server.Tests.Drops;
using Grpc.Core;
using MagicOnion;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Growth.Grower;
using static Game.Server.Tests.PostgresFixture;
using Sim = Game.Sim;

namespace Game.Server.Tests.Growth;

[Collection(ServerTests.Name)]
public sealed partial class GrowthTests(GrowthServers servers, PostgresFixture postgres) : IClassFixture<GrowthServers>
{
    private static readonly UnitStats None = new(0, 0, 0);

    private readonly TestServer _odd = servers.Odd;

    // More than any step takes, and each count another one.
    private static readonly (string, long)[] Rich =
    [
        ("crumb", 101), ("loaf", 102), ("hot_loaf", 103), ("bun", 104), ("rye", 105), ("odd_stone", 106), ("leaf", 107), ("ghost", 108), ("root", 109), ("gold", 10_010),
        ("pebble_fire", 111), ("pebble_water", 112), ("rock_fire", 113), ("rock_water", 114), ("scale_ua", 115), ("scale_ub", 116), ("scale_uw", 117),
    ];

    /// <summary>
    /// With the numbers of the spec and exactly what they add up to. The app side of it uses only the answer before, never a
    /// second look.
    /// </summary>
    [Fact]
    public async Task WholeLadder()
    {
        // 217,847, 414,257, 314,602 and 880,578 XP, each rounded up to whole items of 1,000.
        using var me = await NewAsync(servers.Spec, ("xp_big", 218 + 415 + 315 + 881), ("small_fire", 10), ("medium_fire", 20), ("large_fire", 5), ("soul", 90),
            ("giant_fire_fragment", 5), ("raid_core", 10), ("gold", 780_000), ("break_stone", 7), ("small_water", 40), ("giant_water_fragment", 6));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star3, 1, 0, 0, 3, None));
        var now = await me.LookAsync(unit);
        foreach (var (cap, call, small, lost) in new[] { (40, TierCall.Evolve, 1, 53), (60, TierCall.Evolve, 7, 43), (70, TierCall.Awaken, 3, 98), (90, TierCall.Ascend, 4, 22) })
        {
            Assert.Equal((cap, cap, call), (now.LevelCap, now.NextTier!.Level, now.NextTier.Call));
            Assert.DoesNotContain(now.NextTier.Ways[0].Needs, need => need.Missing > 0);
            var full = await me.DoneAsync(me.Growth.LevelUp(LevelUp(unit, now.Seen, ("xp_big", 1_829))));
            Assert.Equal((cap, 0, lost), (full.Now.Unit.Level, full.Now.Unit.Xp, full.LostXp));
            Assert.Equal($"Goods xp_small {small}", BoxSamples.Show(full.Received));

            var next = await me.StepAsync(unit, full.Now.Seen, call);
            Assert.Equal(full.Now.Unit.Tier + 1, next.Now.Unit.Tier);
            Assert.Equal(cap, next.Now.Unit.Level); // the level is kept
            Assert.Equal(Text(full.Now.NextTier!.Ways[0].StatsAfter), Text(next.Now.Stats));
            now = next.Now;
        }
        Assert.Null(now.NextTier);
        for (var i = 1; i <= 7; i++)
        {
            Assert.Equal(7, now.MaxBreaks);
            now = (await me.DoneAsync(me.Growth.LimitBreak(Break(unit, now.Seen, BreakWith.Stone)))).Now;
            Assert.Equal(i, now.Unit.Breaks);
        }
        Assert.Null(now.Stone);

        // From 90 on only battles help. There is no call for them yet (T-052), so by the way that it will go.
        Assert.Equal(0, now.XpFromItems);
        await BoxSamples.ChangeAsync(servers.Spec, me.Me, async (box, change, request) =>
        {
            var book = GrowthBook.Of(ConfigLoader.Load(GrowthContent.Files));
            var owned = (await box.UnitsAsync(change, [unit]))[0];
            await box.SaveAsync(change, request, "Test", unit, book.Rules.AddBattleXp(book.Owned(owned), 3_874_638 - 1_827_284).After);
        });
        var end = await me.LookAsync(unit);
        Assert.Equal((4, 120, 0, 7, 3), (end.Unit.Tier, end.Unit.Level, end.Unit.Xp, end.Unit.Breaks, end.Unit.Luck));
        Assert.Equal("[10474,5450,3781]", Text(end.Stats)); // 5,900 x (0.15 + 0.85 x 119 / 89) x 1.38, worked out apart
        Assert.Equal("giant_water_fragment 6, small_water 40, xp_small 15", Show((await me.Phone.Service<IWalletService>().GetWallet()).Items.Where(item => item.Count > 0)));
        await me.AllIsWellAsync();
    }

    /// <summary>Everything that the screen shows, in numbers worked out by hand from the odd rules.</summary>
    [Fact]
    public async Task TheScreenHasAllItNeeds()
    {
        using var me = await NewAsync(_odd, ("loaf", 21), ("hot_loaf", 22), ("rye", 23), ("ghost", 24), ("scale_ua", 3), ("gold", 120), ("scale_ub", 77));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 5, 2, 1, 8, new(12, 13, 14)));
        var look = await me.LookAsync(unit);
        Assert.Equal((unit, "ua", 2, 5, 2, 1, 8), (look.Unit.Id, look.Unit.Unit, look.Unit.Tier, look.Unit.Level, look.Unit.Xp, look.Unit.Breaks, look.Unit.Luck));
        Assert.Equal((6, 13, 13, 2, 31, 0), (look.LevelCap, look.XpToNextLevel, look.XpFromItems, look.MaxBreaks, look.MaxLuck, look.TokensForDuplicate));
        Assert.Equal("[120,24,36]", Text(look.BoostRoom));
        // 5,900 x 0.58 x 1.045 = 3,575.99
        Assert.Equal("[3587,1873,1304]", Text(look.Stats));
        Assert.Equal("[1,6,[[[[\"ghost\",8,24,0],[\"scale_ua\",4,3,1],[\"gold\",110,120,0]],[4057,2118,1474]],[[[\"ghost\",25,24,1],[\"gold\",130,120,10]],[4057,2118,1474]]]]", Text(look.NextTier));
        Assert.Equal("[[[\"odd_stone\",1,0,1]],[3673,1918,1335]]", Text(look.Stone));
        Assert.Equal("""[["crumb",5,0],["loaf",10,21],["hot_loaf",27,22]]""", Text(look.XpItems));
        Assert.Equal("""[["bun",[11,2,0],0],["rye",[0,0,4],23]]""", Text(look.BoostItems));

        // Another element gets no more from the same item, and another cap of Luck if it is farmed.
        var water = await me.LookAsync(await me.UnitAsync("ub", new(UnitTier.Star5, 8, 0, 4, 1, None)));
        Assert.Equal((10, 27, 23), (water.XpItems[2].Xp, water.MaxLuck, water.TokensForDuplicate));
        Assert.Equal((0, 0, null), (water.XpToNextLevel, water.XpFromItems, water.Stone));
        Assert.Equal("scale_ub", water.NextTier!.Ways[0].Needs[1].Item);
        // Between the last level of the items and the cap only battles help.
        var high = await me.LookAsync(await me.UnitAsync("ua", new(UnitTier.Ascended, 9, 1, 0, 1, None)));
        Assert.Equal((20, 0, null), (high.XpToNextLevel, high.XpFromItems, high.NextTier));

        await me.NonsenseAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () => await me.LookAsync(me.TheirUnit));
        await me.NonsenseAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () => await me.LookAsync(long.MaxValue));
        await me.AllIsWellAsync();
    }

    [Fact]
    public async Task CrystalsOfBothKindsCount()
    {
        var rules = GrowthContent.OddTerms.Rules;
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), GrowthContent.Config);
        server.Services.GetRequiredService<GrowthKnobs>().Terms = GrowthContent.OddTerms with
        {
            Rules = rules with { Tiers = [.. rules.Tiers.Select(tier => tier.Tier == UnitTier.Star4 ? tier with { Ways = [[new(5, "crystals")]] } : tier)] },
        };
        using var me = await NewAsync(server, ("crystals", 3));
        await ExecuteAsync(server.Database, "INSERT INTO wallet (player_id, item, amount) VALUES (@me, 'crystals_paid', 1); INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id) VALUES (@me, 'crystals_paid', 1, 1, 'Test', gen_random_uuid())", ("me", me.Me));
        var unit = await me.UnitAsync("u4", new(UnitTier.Star4, 5, 0, 0, 1, None));
        var need = (await me.LookAsync(unit)).NextTier!.Ways[0].Needs.Single();
        Assert.Equal((5, 4, 1), (need.Count, need.Have, need.Missing));
        await me.RefusedAsync(WalletErrorCodes.NotEnough, unit, async seen => await me.TierUp(unit, seen, TierCall.Evolve), "crystals 1");
        await me.Phone.GiveAsync(Gift.Goods("crystals", 1));
        var done = await me.StepAsync(unit, TierCall.Evolve);
        Assert.Equal((0, 0), (done.Received.Balances.CrystalsFree, done.Received.Balances.CrystalsPaid));
    }

    /// <summary>T-108: the look before a step said that nothing is owed, whatever was.</summary>
    [Fact]
    public async Task ThePreviewSaysWhatIsOwed()
    {
        using var me = await NewAsync(_odd, ("loaf", 3), ("gold", 1_000));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star4, 1, 0, 0, 1, None));
        await CrystalsOwedTests.RefundAsync(me.Phone, Guid.NewGuid(), 7);
        var preview = await me.PreviewAsync(LevelUp(unit, "", ("loaf", 1)));
        var done = await me.DoneAsync(me.Growth.LevelUp(LevelUp(unit, preview.Seen, ("loaf", 1))));
        Assert.Equal((7, 7), (preview.After!.Received.Balances.CrystalsOwed, done.Received.Balances.CrystalsOwed));
        Assert.DoesNotContain(preview.After.Received.Balances.Items, item => item.Item == "crystals_owed");
    }

    [Fact]
    public async Task RefusedChargesNothing()
    {
        using var me = await NewAsync(_odd, Rich);
        var star5 = await me.UnitAsync("ua", new(UnitTier.Star5, 6, 0, 2, 2, None));
        var star4 = await me.UnitAsync("ua", new(UnitTier.Star4, 5, 0, 1, 2, None));
        var awakened = await me.UnitAsync("ua", new(UnitTier.Awakened, 9, 0, 3, 2, None));
        var low = await me.UnitAsync("ua", new(UnitTier.Star4, 4, 13, 0, 2, None));
        var high = await me.UnitAsync("ua", new(UnitTier.Ascended, 8, 0, 3, 2, new(160, 32, 0)));
        var lastOfFive = await me.UnitAsync("u5", new(UnitTier.Star5, 6, 0, 2, 2, None));

        // What the player saw is no longer so, or was never sent.
        await Refused(GrowthErrorCodes.Changed, low, seen => me.Growth.LevelUp(LevelUp(low, seen, ("loaf", 1))), seen: "0123456789abcdef");
        await Refused(GrowthErrorCodes.Changed, low, seen => me.Growth.LevelUp(LevelUp(low, seen, ("loaf", 1))), seen: "");
        await Refused(GrowthErrorCodes.Changed, low, _ => me.Growth.LevelUp(LevelUp(low, null!, ("loaf", 1))));
        var ofAnother = await me.SeenAsync(high);
        await Refused(GrowthErrorCodes.Changed, low, seen => me.Growth.LevelUp(LevelUp(low, seen, ("loaf", 1))), seen: ofAnother);

        await Refused(GrowthErrorCodes.UnknownItem, low, seen => me.Growth.LevelUp(LevelUp(low, seen, ("loaf", 1), ("gold", 1))));
        await Refused(GrowthErrorCodes.UnknownItem, low, seen => me.Growth.Boost(Boost(low, seen, "loaf", 1)));
        foreach (var count in new[] { 0, -1, long.MinValue, int.MaxValue + 1L, long.MaxValue, 4_294_967_297 })
            await Refused(GrowthErrorCodes.BadCount, low, seen => me.Growth.LevelUp(LevelUp(low, seen, ("loaf", 1), ("crumb", count))));
        await Refused(GrowthErrorCodes.BadCount, low, seen => me.Growth.LevelUp(LevelUp(low, seen)));
        foreach (var count in new[] { 0, -1, int.MinValue })
            await Refused(GrowthErrorCodes.BadCount, low, seen => me.Growth.Boost(Boost(low, seen, "bun", count)));
        // How many ways there are, one below the first, and far too many.
        foreach (var (unit, call, ways) in new[] { (star4, TierCall.Evolve, 1), (star5, TierCall.Awaken, 2), (awakened, TierCall.Ascend, 1) })
            foreach (var way in new[] { ways, -1, int.MaxValue, int.MinValue })
                await Refused(GrowthErrorCodes.UnknownWay, unit, seen => me.TierUp(unit, seen, call, way));

        await Refused(GrowthErrorCodes.LevelCap, star4, seen => me.Growth.LevelUp(LevelUp(star4, seen, ("loaf", 1))));
        await Refused(GrowthErrorCodes.OnlyBattles, high, seen => me.Growth.LevelUp(LevelUp(high, seen, ("loaf", 1))));
        await Refused(GrowthErrorCodes.LevelTooLow, low, seen => me.TierUp(low, seen, TierCall.Evolve));
        // One tier too early, two tiers at once, one that is long done.
        foreach (var (unit, call) in new[] { (star4, TierCall.Awaken), (star4, TierCall.Ascend), (star5, TierCall.Ascend), (star5, TierCall.Evolve), (awakened, TierCall.Awaken), (awakened, TierCall.Evolve), (high, TierCall.Ascend) })
            await Refused(GrowthErrorCodes.WrongTier, unit, seen => me.TierUp(unit, seen, call));
        await Refused(GrowthErrorCodes.LastTier, lastOfFive, seen => me.TierUp(lastOfFive, seen, TierCall.Awaken));

        await Refused(GrowthErrorCodes.MaxBreaks, star5, seen => me.Growth.LimitBreak(Break(star5, seen, BreakWith.Stone)));
        await Refused(GrowthErrorCodes.MaxBreaks, star5, seen => me.Growth.LimitBreak(Break(star5, seen, BreakWith.Duplicate, low)), seen: await me.SeenAsync(star5, low));
        await Refused(GrowthErrorCodes.CanStillBreak, star5, seen => me.Growth.LimitBreak(Break(star5, seen, BreakWith.DuplicateForTokens, low)), seen: await me.SeenAsync(star5, low));
        foreach (var with in new[] { BreakWith.Duplicate, BreakWith.DuplicateForTokens })
        {
            await Refused(GrowthErrorCodes.SameUnit, low, seen => me.Growth.LimitBreak(Break(low, seen, with, low)), seen: await me.SeenAsync(low, low));
            await Refused(GrowthErrorCodes.OtherKind, low, seen => me.Growth.LimitBreak(Break(low, seen, with, lastOfFive)), seen: await me.SeenAsync(low, lastOfFive));
        }
        await Refused(GrowthErrorCodes.BoostsFull, high, seen => me.Growth.Boost(Boost(high, seen, "bun", 1)));

        // Not there, not a unit, or not of this player: as the grown one and as the duplicate.
        var item = (await me.Phone.GiveAsync(Gift.Item("eq_1"))).Lines[0].Item!.Id;
        var good = await me.SeenAsync(low);
        foreach (var id in new[] { me.TheirUnit, item, 0, -1, long.MaxValue })
        {
            await NotFound(() => me.Growth.LevelUp(LevelUp(id, good, ("loaf", 1))));
            foreach (var call in Enum.GetValues<TierCall>()) await NotFound(() => me.TierUp(id, good, call));
            await NotFound(() => me.Growth.LimitBreak(Break(id, good, BreakWith.Stone)));
            await NotFound(() => me.Growth.Boost(Boost(id, good, "bun", 1)));
            foreach (var step in Steps(id, 0)) await NoPreview(StatusCode.NotFound, ErrorCodes.NotFound, step);
            if (id == 0) continue; // means none
            foreach (var with in new[] { BreakWith.Duplicate, BreakWith.DuplicateForTokens })
            {
                await NoPreview(StatusCode.NotFound, ErrorCodes.NotFound, Break(low, "", with, id));
                // A duplicate that is not there may be one that a second tap has used up. That of the neighbour is as little there as any.
                await Refused(GrowthErrorCodes.Changed, low, seen => me.Growth.LimitBreak(Break(low, seen, with, id)));
            }
        }

        // Requests that no app of ours sends.
        foreach (var step in new IGrowthRequest[]
        {
            new LevelUpRequest { RequestId = Guid.NewGuid(), UnitId = low, Seen = good, Items = null! }, new LevelUpRequest { RequestId = Guid.NewGuid(), UnitId = low, Seen = good, Items = [null!] },
            LevelUp(low, good, (null!, 1)), LevelUp(low, good, [.. Enumerable.Repeat(("crumb", 1L), 21)]), Boost(low, good, null!, 1),
            Break(low, good, BreakWith.Nothing), Break(low, good, BreakWith.Nothing, star4), Break(low, good, (BreakWith)4, star4), Break(low, good, BreakWith.Stone, star4),
            Break(low, good, BreakWith.Duplicate), Break(low, good, BreakWith.DuplicateForTokens),
        })
        {
            await me.NonsenseAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.RunAsync(step));
            await NoPreview(StatusCode.InvalidArgument, ErrorCodes.BadRequest, step);
        }
        foreach (var nothing in new Func<Task>[]
        {
            async () => await me.Growth.GetGrowth(null!), async () => await me.Growth.LevelUp(null!), async () => await me.Growth.Evolve(null!), async () => await me.Growth.LimitBreak(null!),
            async () => await me.Growth.Boost(null!), async () => await me.Growth.GetLevelUpPreview(null!), async () => await me.Growth.GetEvolvePreview(null!), async () => await me.Growth.GetAwakenPreview(null!),
            async () => await me.Growth.GetAscendPreview(null!), async () => await me.Growth.GetLimitBreakPreview(null!), async () => await me.Growth.GetBoostPreview(null!),
        })
            await me.NonsenseAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, nothing);

        // After all that the same step works: 20 lines are still fine.
        await me.DoneAsync(me.Growth.LevelUp(LevelUp(low, good, [.. Enumerable.Repeat(("crumb", 1L), 20)])));
        await me.AllIsWellAsync();

        Task Refused(string code, long unit, Func<string, UnaryResult<GrowthReply>> step, string? seen = null) => me.RefusedAsync(code, unit, async s => await step(s), seen: seen);
        Task NotFound(Func<UnaryResult<GrowthReply>> step) => me.NonsenseAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () => await step());
        Task NoPreview(StatusCode status, string code, IGrowthRequest step) => me.NonsenseAsync(status, code, () => me.PreviewAsync(step));
    }

    /// <summary>One of each call.</summary>
    private static IEnumerable<IGrowthRequest> Steps(long unit, int way) =>
    [
        LevelUp(unit, "", ("loaf", 1)), new EvolveRequest { UnitId = unit, Way = way }, new AwakenRequest { UnitId = unit, Way = way }, new AscendRequest { UnitId = unit, Way = way },
        Break(unit, "", BreakWith.Stone), Boost(unit, "", "bun", 1),
    ];

    /// <summary>
    /// For every call, in many states, on both servers: the preview changes nothing, and the step then answers exactly what it
    /// showed, or is refused as it said. What the steps have to answer is checked by the other tests, in numbers worked out by hand.
    /// </summary>
    [Theory]
    [InlineData(false, 11)]
    [InlineData(true, 12)]
    public async Task ThePreviewIsWhatTheStepDoes(bool spec, int seed)
    {
        var random = new Random(seed);
        var server = spec ? servers.Spec : _odd;
        var rules = spec ? GrowthTerms.From(ConfigLoader.Load(GrowthContent.Files)).Rules : GrowthContent.OddTerms.Rules;
        using var me = await NewAsync(server);
        var myBox = me.Phone.Service<IBoxService>();
        var item = (await me.Phone.GiveAsync(Gift.Item("eq_1"))).Lines[0].Item!.Id;
        string[] goods = [.. (spec ? GrowthContent.SpecItems.Append("soul") : GrowthContent.OddItems), "gold"];
        string[] kinds = ["ua", "ub", "ua", "ub", "u4", "u5", "uw"];
        var plain = new GrowthState(UnitTier.Star3, 1, 0, 0, 1, None);
        var seen = new HashSet<string>();
        for (var round = 0; round < 40; round++)
        {
            // A little of everything, so that now and then something is missing. Later there is plenty.
            await me.Phone.GiveAsync([.. goods.Select(good => Gift.Goods(good, random.Next(good == "gold" ? 100_000 : round < 10 ? 3 : 40)))]);
            var kind = kinds[random.Next(kinds.Length)];
            // Both come before one has all its breaks, or the second would be tokens at once.
            var (unit, other) = (await me.UnitAsync(kind, plain), await me.UnitAsync(random.Next(8) == 0 ? kinds[random.Next(kinds.Length)] : kind, plain));
            await me.SetAsync(unit, State(kind));
            await me.SetAsync(other, State("ua"));
            var blocked = random.Next(8);
            if (blocked == 0) await myBox.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = other, Locked = true });
            if (blocked == 1) await me.Phone.RunAsync(new() { Wear = [item], WornBy = other });
            if (blocked == 2) await myBox.SaveTeam(new() { RequestId = Guid.NewGuid(), Number = 1, Units = [other, 0, 0, 0] });

            var xp = rules.XpItems;
            var lines = Enumerable.Range(0, random.Next(1, 4)).Select(_ => (xp[random.Next(xp.Count)].Id, (long)random.Next(1, 1 << random.Next(1, 12)))).ToArray();
            var (boost, count, way) = (rules.BoostItems[random.Next(rules.BoostItems.Count)].Id, random.Next(1, 30), random.Next(8) == 0 ? 1 : 0);
            Func<string, IGrowthRequest>[] steps =
            [
                mark => LevelUp(unit, mark, lines), mark => Boost(unit, mark, boost, count), mark => Break(unit, mark, BreakWith.Stone),
                mark => new EvolveRequest { RequestId = Guid.NewGuid(), UnitId = unit, Seen = mark, Way = way }, mark => new AwakenRequest { RequestId = Guid.NewGuid(), UnitId = unit, Seen = mark, Way = way },
                mark => new AscendRequest { RequestId = Guid.NewGuid(), UnitId = unit, Seen = mark, Way = way },
                mark => Break(unit, mark, BreakWith.DuplicateForTokens, other), mark => Break(unit, mark, BreakWith.Duplicate, round % 13 == 0 ? unit : other),
            ];
            random.Shuffle(steps.AsSpan(0, 6)); // the duplicate comes last: it may be gone after that
            foreach (var step in steps)
            {
                if (step("") is LimitBreakRequest { DuplicateId: var id } && id == other && (await me.Phone.BoxAsync()).Units.All(there => there.Id != other)) continue;
                var name = step("") switch { LimitBreakRequest { With: var with } => $"{with}", var request => request.GetType().Name };
                seen.Add($"{name} {await me.LookThenStepAsync(step)}");
            }
            foreach (var there in (await me.Phone.BoxAsync()).Units.Where(there => there.Id == unit || there.Id == other)) await me.SetAsync(there.Id, plain);
        }
        // It did come across everything.
        string[] steady = ["LevelUpRequest", "EvolveRequest", "AwakenRequest", "AscendRequest", "Stone", "Duplicate", "DuplicateForTokens", "BoostRequest"];
        Assert.Empty(steady.Select(name => $"{name} ").Except(seen));
        string[] codes =
        [
            WalletErrorCodes.NotEnough, GrowthErrorCodes.LevelCap, GrowthErrorCodes.LevelTooLow, GrowthErrorCodes.WrongTier, GrowthErrorCodes.LastTier, GrowthErrorCodes.MaxBreaks, GrowthErrorCodes.CanStillBreak,
            GrowthErrorCodes.SameUnit, GrowthErrorCodes.OtherKind, BoxErrorCodes.UnitLocked, BoxErrorCodes.UnitEquipped, BoxErrorCodes.UnitInTeam,
        ];
        Assert.Empty(codes.Except(seen.Select(line => line.Split(' ')[1])));
        await me.AllIsWellAsync();

        GrowthState State(string of)
        {
            var last = rules.Types.Single(type => type.Type == of switch { "u4" => UnitTier.Star4, "u5" => UnitTier.Star5, "uw" => UnitTier.Awakened, _ => UnitTier.Ascended }).Last;
            var now = (UnitTier)random.Next((int)last + 1);
            var tier = rules.Tiers.Single(line => line.Tier == now);
            var level = random.Next(3) > 0 ? tier.LevelCap : random.Next(1, tier.LevelCap);
            return new(tier.Tier, level, level < tier.LevelCap ? random.Next(7) : 0, random.Next(3) == 0 ? tier.MaxBreaks : random.Next(tier.MaxBreaks + 1), random.Next(1, 40), new(random.Next(50), random.Next(20), random.Next(20)));
        }
    }

    /// <summary>What the preview of a duplicate and of XP items says, in numbers worked out by hand.</summary>
    [Fact]
    public async Task ThePreviewSaysWhatIsLost()
    {
        using var me = await NewAsync(_odd, ("loaf", 1), ("crumb", 9));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 5, 2, 1, 28, None));
        var other = await me.UnitAsync("ua", new(UnitTier.Ascended, 9, 3, 4, 7, new(5, 6, 7)));
        var fuse = await me.PreviewAsync(Break(unit, "", BreakWith.Duplicate, other));
        Assert.Null(fuse.Refused);
        Assert.Equal((unit, 1, 28), (fuse.Now.Unit.Id, fuse.Now.Unit.Breaks, fuse.Now.Unit.Luck));
        Assert.Equal((unit, 2, 31), (fuse.After!.Now.Unit.Id, fuse.After.Now.Unit.Breaks, fuse.After.Now.Unit.Luck));
        var lost = fuse.After.Duplicate!;
        Assert.Equal((other, 4, 9, 3, 4, 7, 5, 3, 4), (lost.Unit.Id, lost.Unit.Tier, lost.Unit.Level, lost.Unit.Xp, lost.Unit.Breaks, lost.Unit.Luck, lost.Unit.BoostHp, lost.KeptLuck, lost.LostLuck));

        // 13 are needed: one loaf and one crumb, 2 too much, which are too little for an item.
        var level = await me.PreviewAsync(LevelUp(unit, "", ("loaf", 1), ("crumb", 9)));
        Assert.Equal((6, 0, 2, "loaf 1, crumb 1"), (level.After!.Now.Unit.Level, level.After.Now.Unit.Xp, level.After.LostXp, Show(level.After.Used)));
        Assert.Equal("crumb 8, loaf 0", Show(level.After.Received.Balances.Items));
        Assert.Equal(Text(level.Now.Stats), Text(level.After.StatsBefore));
        var many = await me.PreviewAsync(LevelUp(unit, "", ("loaf", 3)));
        // Two are enough, one is there.
        Assert.Equal((WalletErrorCodes.NotEnough, "loaf 1"), (many.Refused, Show(many.Missing)));
        Assert.Null(many.After);

        await me.Phone.Service<IBoxService>().LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = other, Locked = true });
        var locked = await me.PreviewAsync(Break(unit, "", BreakWith.Duplicate, other));
        Assert.Equal(BoxErrorCodes.UnitLocked, locked.Refused);
        Assert.Null(locked.After);
        await me.AllIsWellAsync();
    }

    /// <summary>The duplicate grew after the player saw it. It stays, whatever it was that grew, and the mark of the unit alone never uses one up.</summary>
    [Theory]
    [InlineData(BreakWith.Duplicate)]
    [InlineData(BreakWith.DuplicateForTokens)]
    public async Task ADuplicateThatGrewIsNotUsedUp(BreakWith with)
    {
        using var me = await NewAsync(_odd, Rich);
        var unit = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, with == BreakWith.Duplicate ? 2 : 4, 2, None));
        var other = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 3, None));
        await Old(await me.SeenAsync(unit));
        foreach (var grow in new Func<Task>[]
        {
            () => me.LevelUpAsync(other, ("crumb", 1)), () => me.BreakAsync(other, BreakWith.Stone), () => me.BoostAsync(other, "rye", 1),
            () => me.LevelUpAsync(other, ("loaf", 50)), () => me.StepAsync(other, TierCall.Awaken),
        })
        {
            var seen = await me.SeenAsync(unit, other);
            await grow();
            await Old(seen);
        }
        var fresh = await me.SeenAsync(unit, other);
        // And the other way round: the one that grows is another one by now.
        await me.LevelUpAsync(unit, ("crumb", 1));
        await Old(fresh);
        var gone = (await me.BreakAsync(unit, with, other)).Duplicate!.Unit;
        Assert.Equal((3, 6, 1), (gone.Tier, gone.Level, gone.Breaks));
        await me.AllIsWellAsync();

        Task Old(string seen) => me.RefusedAsync(GrowthErrorCodes.Changed, unit, async _ => await me.Growth.LimitBreak(Break(unit, seen, with, other)), seen: seen);
    }

    /// <summary>At one moment the duplicate gets a break and is used up. Whichever comes first, no break is lost that the player did not see.</summary>
    [Fact]
    public async Task ADuplicateGrowsAtTheSameMoment()
    {
        using var me = await NewAsync(_odd, ("odd_stone", 100));
        for (var round = 0; round < 12; round++)
        {
            var (unit, other) = (await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 0, 2, None)), await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 3, None)));
            var (both, single) = (await me.SeenAsync(unit, other), await me.SeenAsync(other));
            var answers = await Task.WhenAll(CodeAsync(Break(other, single, BreakWith.Stone)), CodeAsync(Break(unit, both, BreakWith.Duplicate, other)));
            var left = (await me.Phone.BoxAsync()).Units.Where(there => there.Id == unit || there.Id == other).OrderBy(there => there.Id).Select(there => there.Breaks);
            if (answers[0] is null) Assert.Equal((GrowthErrorCodes.Changed, "0 1"), (answers[1], string.Join(' ', left)));
            else Assert.Equal((ErrorCodes.NotFound, null, "1"), (answers[0], answers[1], string.Join(' ', left)));
        }
        await me.AllIsWellAsync();

        async Task<string?> CodeAsync(LimitBreakRequest request)
        {
            try
            {
                await me.Growth.LimitBreak(request);
                return null;
            }
            catch (RpcException e)
            {
                return e.Status.Detail;
            }
        }
    }

    /// <summary>One too few of each thing in turn. The refusal names it, and with one more the same step goes through.</summary>
    [Fact]
    public async Task MissingGoodsAreNamed()
    {
        using var me = await NewAsync(_odd);
        var level = await me.UnitAsync("ua", new(UnitTier.Star4, 1, 0, 0, 1, None));
        var star3 = await me.UnitAsync("ub", new(UnitTier.Star3, 3, 0, 0, 1, None));
        var star5 = await me.UnitAsync("uw", new(UnitTier.Star5, 6, 0, 0, 1, None));
        await Short(level, seen => me.Growth.LevelUp(LevelUp(level, seen, ("loaf", 2), ("crumb", 3))), ("loaf", 2), ("crumb", 3));
        await Short(star3, seen => me.TierUp(star3, seen, TierCall.Evolve), ("pebble_water", 3), ("gold", 40));
        await Short(star5, seen => me.TierUp(star5, seen, TierCall.Awaken, 1), ("ghost", 25), ("gold", 130));
        await Short(level, seen => me.Growth.LimitBreak(Break(level, seen, BreakWith.Stone)), ("odd_stone", 1));
        await Short(level, seen => me.Growth.Boost(Boost(level, seen, "rye", 4)), ("rye", 4));
        Assert.Empty((await me.Phone.Service<IWalletService>().GetWallet()).Items);
        await me.AllIsWellAsync();

        async Task Short(long unit, Func<string, UnaryResult<GrowthReply>> step, params (string Item, long Count)[] price)
        {
            await me.RefusedAsync(WalletErrorCodes.NotEnough, unit, async seen => await step(seen), string.Join(", ", price.Select(line => $"{line.Item} {line.Count}")));
            await me.Phone.GiveAsync([.. price.Select(line => Gift.Goods(line.Item, line.Count - 1))]);
            foreach (var (item, _) in price)
            {
                var left = string.Join(", ", price.SkipWhile(line => line.Item != item).Select(line => $"{line.Item} 1"));
                await me.RefusedAsync(WalletErrorCodes.NotEnough, unit, async seen => await step(seen), left);
                await me.Phone.GiveAsync(Gift.Goods(item, 1));
            }
            var done = await me.DoneAsync(step(await me.SeenAsync(unit)));
            Assert.Equal(string.Join(", ", price.Select(line => $"{line.Item} {line.Count}")), Show(done.Used));
        }
    }

    /// <summary>
    /// Every call, eight times at one moment. As one request (the app repeats it) all get the same answer. As eight requests
    /// (eight taps) one is taken, the others learn that the unit is another one now. Both ways it costs once.
    /// </summary>
    [Fact]
    public async Task DoubleTap()
    {
        foreach (var oneRequest in new[] { true, false })
        {
            using var me = await NewAsync(_odd, Rich);
            var star4 = await me.UnitAsync("ua", new(UnitTier.Star4, 5, 0, 0, 2, None));
            var star5 = await me.UnitAsync("ua", new(UnitTier.Star5, 6, 0, 0, 2, None));
            var awakened = await me.UnitAsync("ua", new(UnitTier.Awakened, 9, 0, 0, 2, None));
            var small = await me.UnitAsync("ua", new(UnitTier.Ascended, 7, 0, 0, 2, None));
            var full = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 4, 2, None));
            var (food, food2) = (await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 3, None)), await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 3, None)));
            await Once(star4, seen => new EvolveRequest { RequestId = Guid.NewGuid(), UnitId = star4, Seen = seen }, r => me.Growth.Evolve(r), "rock_fire 111, leaf 101");
            await Once(star5, seen => new AwakenRequest { RequestId = Guid.NewGuid(), UnitId = star5, Seen = seen }, r => me.Growth.Awaken(r), "ghost 100, scale_ua 111, gold 9900");
            await Once(awakened, seen => new AscendRequest { RequestId = Guid.NewGuid(), UnitId = awakened, Seen = seen }, r => me.Growth.Ascend(r), "root 100, gold 9690");
            await Once(small, seen => LevelUp(small, seen, ("crumb", 1)), r => me.Growth.LevelUp(r), "crumb 100"); // the level stays, only its XP rises
            await Once(small, seen => Break(small, seen, BreakWith.Stone), r => me.Growth.LimitBreak(r), "odd_stone 105");
            await Once(small, seen => Boost(small, seen, "bun", 2), r => me.Growth.Boost(r), "bun 102");
            await Once(small, seen => Break(small, seen, BreakWith.Duplicate, food), r => me.Growth.LimitBreak(r), "odd_stone 105", food);
            var after = (await me.LookAsync(small)).Unit;
            Assert.Equal((7, 5, 2, 5, 22), (after.Level, after.Xp, after.Breaks, after.Luck, after.BoostHp));
            // The one step that leaves the unit as it was: nothing tells the taps apart but the duplicate, which is gone.
            await Once(full, seen => Break(full, seen, BreakWith.DuplicateForTokens, food2), r => me.Growth.LimitBreak(r), "dupe_token 23", food2);
            await me.AllIsWellAsync();

            async Task Once<T>(long unit, Func<string, T> make, Func<T, UnaryResult<GrowthReply>> call, string left, long duplicate = 0)
            {
                var others = GrowthErrorCodes.Changed;
                var seen = await me.SeenAsync(unit, duplicate);
                var one = make(seen);
                var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
                {
                    try
                    {
                        return Text(await call(oneRequest ? one : make(seen)));
                    }
                    catch (RpcException e)
                    {
                        return e.Status.Detail;
                    }
                }));
                Assert.Equal(oneRequest ? 0 : 7, answers.Count(answer => answer == others));
                Assert.StartsWith("[[[", Assert.Single(answers.Distinct(), answer => answer != others));
                foreach (var line in left.Split(", ")) Assert.Equal(line, $"{line.Split(' ')[0]} {await me.HasAsync(line.Split(' ')[0])}");
            }
        }
    }

    /// <summary>The connection broke after paying, and much happened before the app could ask again. Also when all is spent.</summary>
    [Fact]
    public async Task TheFirstAnswerStillComesLater()
    {
        using var me = await NewAsync(_odd, ("loaf", 1), ("odd_stone", 1));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 2, None));
        var food = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 3, None));
        var requests = (LevelUp(unit, await me.SeenAsync(unit), ("loaf", 1)), Break(unit, "", BreakWith.Duplicate, food));
        var first = Text(await me.Growth.LevelUp(requests.Item1));
        requests.Item2.Seen = await me.SeenAsync(unit, food);
        var second = Text(await me.Growth.LimitBreak(requests.Item2));
        await me.BreakAsync(unit, BreakWith.Stone);
        var state = await me.StateAsync();
        Assert.Equal(first, Text(await me.Growth.LevelUp(requests.Item1)));
        Assert.Equal(second, Text(await me.Growth.LimitBreak(requests.Item2)));
        // The same id for something else is no way in.
        requests.Item1.Items[0].Count = 2;
        await me.NonsenseAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () => await me.Growth.LevelUp(requests.Item1));
        Assert.Equal(state, await me.StateAsync());
        await me.AllIsWellAsync();
    }

    /// <summary>A refused request is not remembered: once the goods are there, the same one goes through.</summary>
    [Fact]
    public async Task ARefusedRequestMayBeRepeated()
    {
        using var me = await NewAsync(_odd);
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 2, None));
        var request = Break(unit, await me.SeenAsync(unit), BreakWith.Stone);
        await me.RefusedAsync(WalletErrorCodes.NotEnough, unit, async _ => await me.Growth.LimitBreak(request), "odd_stone 1");
        await me.Phone.GiveAsync(Gift.Goods("odd_stone", 1));
        Assert.Equal(1, (await me.DoneAsync(me.Growth.LimitBreak(request))).Now.Unit.Breaks);
    }

    /// <summary>At one moment for eight different units, and two units that shall eat each other.</summary>
    [Fact]
    public async Task OneDuplicateGoesIntoOneUnit()
    {
        using var me = await NewAsync(_odd);
        var food = await me.UnitAsync("ua", new(UnitTier.Star5, 2, 1, 0, 7, None));
        var eaters = new List<(long Id, string Seen)>();
        for (var i = 0; i < 8; i++)
        {
            var id = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, i % 2 == 0 ? 0 : 4, 2, None));
            eaters.Add((id, await me.SeenAsync(id, food)));
        }
        var won = await Task.WhenAll(eaters.Select((unit, i) => WonAsync(unit.Id, unit.Seen, i % 2 == 0 ? BreakWith.Duplicate : BreakWith.DuplicateForTokens, food)));
        Assert.Single(won, true);
        var box = (await me.Phone.BoxAsync()).Units;
        Assert.DoesNotContain(box, unit => unit.Id == food);
        Assert.Equal(8, box.Length);
        Assert.Equal(23, (box.Count(unit => unit.Luck == 9) * 23) + await me.HasAsync("dupe_token"));
        Assert.Equal(16 + box.Count(unit => unit.Luck == 9), box.Sum(unit => unit.Breaks));

        for (var round = 0; round < 6; round++)
        {
            var (a, b) = (await me.UnitAsync("u5", new(UnitTier.Star5, 1, 0, 0, 2, None)), await me.UnitAsync("u5", new(UnitTier.Star5, 1, 0, 0, 2, None)));
            var (seenA, seenB) = (await me.SeenAsync(a, b), await me.SeenAsync(b, a));
            var both = await Task.WhenAll(WonAsync(a, seenA, BreakWith.Duplicate, b), WonAsync(b, seenB, BreakWith.Duplicate, a));
            Assert.Single(both, true);
            Assert.Equal((both[0] ? a : b, 1, 4), (await me.Phone.BoxAsync()).Units.Where(unit => unit.Id == a || unit.Id == b).Select(unit => (unit.Id, unit.Breaks, unit.Luck)).Single());
        }
        await me.AllIsWellAsync();

        async Task<bool> WonAsync(long unit, string seen, BreakWith with, long duplicate)
        {
            try
            {
                await me.Growth.LimitBreak(Break(unit, seen, with, duplicate));
                return true;
            }
            catch (RpcException e) when (e.Status.Detail is ErrorCodes.NotFound or GrowthErrorCodes.Changed)
            {
                return false;
            }
        }
    }

    [Fact]
    public async Task OverflowComesBack()
    {
        using var me = await NewAsync(_odd, ("hot_loaf", 30), ("loaf", 31), ("crumb", 32), ("rock_fire", 2), ("leaf", 6));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star4, 4, 3, 1, 6, new(1, 2, 3)));
        // 11 are needed. One of 27 is 16 too much, which is 5 without the bonus: a crumb.
        var one = await me.LevelUpAsync(unit, ("hot_loaf", 9), ("crumb", 9));
        Assert.Equal((5, 0, 0), (one.Now.Unit.Level, one.Now.Unit.Xp, one.LostXp));
        Assert.Equal(("hot_loaf 1", "Goods crumb 1"), (Show(one.Used), BoxSamples.Show(one.Received)));
        Assert.Equal("crumb 33, hot_loaf 29", Show(one.Received.Balances.Items));
        Assert.Equal("[3115,1622,1127]", Text(one.StatsBefore)); // 3,114.3 + 1, 1,620.5 + 2, 1,124.3 + 3
        Assert.Null(one.Duplicate);

        // The level is kept, and everything else too.
        var evolved = await me.StepAsync(unit, one.Now.Seen, TierCall.Evolve);
        var now = evolved.Now.Unit;
        Assert.Equal((2, 5, 0, 1, 6, 1, 2, 3), (now.Tier, now.Level, now.Xp, now.Breaks, now.Luck, now.BoostHp, now.BoostAtk, now.BoostDef));
        Assert.Equal(("leaf 6, rock_fire 2", ""), (Show(evolved.Used.OrderBy(line => line.Item)), BoxSamples.Show(evolved.Received)));
        Assert.Equal(Text(one.Now.Stats), Text(evolved.StatsBefore));

        // A new cap: 15 to go. The first line fills 10 of it, the second gives 5 too much, the third is not touched.
        var two = await me.LevelUpAsync(unit, ("loaf", 1), ("loaf", 1), ("hot_loaf", 1));
        Assert.Equal((6, "loaf 2", "Goods crumb 1", 0), (two.Now.Unit.Level, Show(two.Used), BoxSamples.Show(two.Received), two.LostXp));

        // 16 to level 3 of 3, and 20 of water, which gets no bonus: 4 are too little for an item.
        var water = await me.UnitAsync("ub", new(UnitTier.Star3, 1, 0, 0, 1, None));
        var lost = await me.LevelUpAsync(water, ("hot_loaf", int.MaxValue));
        Assert.Equal((3, "hot_loaf 2", "", 4), (lost.Now.Unit.Level, Show(lost.Used), BoxSamples.Show(lost.Received), lost.LostXp));
        await me.AllIsWellAsync();
    }

    [Theory]
    [InlineData(BreakWith.Duplicate)]
    [InlineData(BreakWith.DuplicateForTokens)]
    public async Task BlockedUnits(BreakWith with)
    {
        using var me = await NewAsync(_odd);
        var box = me.Phone.Service<IBoxService>();
        var unit = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, with == BreakWith.Duplicate ? 3 : 4, 2, None));
        var other = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 5, None));
        var item = (await me.Phone.GiveAsync(Gift.Item("eq_1"))).Lines[0].Item!.Id;
        var free = await me.SeenAsync(unit, other);

        await box.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = other, Locked = true });
        await Blocked(BoxErrorCodes.UnitLocked);
        await box.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = other, Locked = false });
        await me.Phone.RunAsync(new() { Wear = [item], WornBy = other });
        await Blocked(BoxErrorCodes.UnitEquipped);
        await me.Phone.RunAsync(new() { Wear = [item], WornBy = unit });
        await box.SaveTeam(new() { RequestId = Guid.NewGuid(), Number = 2, Units = [0, other, 0, 0] });
        await Blocked(BoxErrorCodes.UnitInTeam);
        await box.SaveTeam(new() { RequestId = Guid.NewGuid(), Number = 2, Units = [unit, 0, 0, 0] });

        // The one that grows may be all of that, and stays so.
        await box.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = unit, Locked = true });
        var done = await me.BreakAsync(unit, with, other);
        Assert.Equal((other, 5), (done.Duplicate!.Unit.Id, done.Duplicate.Unit.Luck));
        Assert.True(done.Now.Unit.Locked);
        var state = await me.Phone.BoxAsync();
        Assert.Equal((unit, true), (state.Units.Single().Id, state.Units.Single().Locked));
        Assert.Equal((unit, unit), (state.Items.Single().WornBy, state.Teams.Single().Units[0]));
        await me.AllIsWellAsync();

        // The lock, the item or the team came after the look: the player learns which it is, not only that something changed.
        async Task Blocked(string code)
        {
            await me.RefusedAsync(code, unit, async seen => await me.Growth.LimitBreak(Break(unit, seen, with, other)), seen: free);
            Assert.Equal(code, await me.LookThenStepAsync(seen => Break(unit, seen, with, other)));
        }
    }

    /// <summary>LuckRules.Fuse decides, with the cap of the stars it has now. What the duplicate had besides is lost, and said.</summary>
    [Theory]
    [InlineData("ua", UnitTier.Star3, 4, 6, 10, 6, 0)]
    [InlineData("ua", UnitTier.Star3, 4, 11, 13, 9, 2)]
    [InlineData("ua", UnitTier.Star4, 9, 11, 19, 10, 1)]
    [InlineData("ua", UnitTier.Awakened, 9, 30, 31, 22, 8)]
    [InlineData("ub", UnitTier.Ascended, 9, 30, 27, 18, 12)]
    [InlineData("ub", UnitTier.Star5, 29, 5, 29, 0, 5)] // the cap was lowered later
    public async Task ADuplicateAddsItsLuck(string kind, UnitTier tier, int luck, int more, int after, int kept, int lost)
    {
        using var me = await NewAsync(_odd);
        var unit = await me.UnitAsync(kind, new(tier, 2, 3, 0, luck, new(4, 5, 6)));
        var other = await me.UnitAsync(kind, new(UnitTier.Star5, 5, 8, 2, more, new(7, 9, 10)));
        var done = await me.BreakAsync(unit, BreakWith.Duplicate, other);
        var now = done.Now.Unit;
        Assert.Equal(((int)tier, 2, 3, 1, after, 4, 5, 6), (now.Tier, now.Level, now.Xp, now.Breaks, now.Luck, now.BoostHp, now.BoostAtk, now.BoostDef));
        Assert.Equal((other, 5, 8, 2, more, kept, lost), (done.Duplicate!.Unit.Id, done.Duplicate.Unit.Level, done.Duplicate.Unit.Xp, done.Duplicate.Unit.Breaks, done.Duplicate.Unit.Luck, done.Duplicate.KeptLuck, done.Duplicate.LostLuck));
        Assert.Empty(done.Used);
        Assert.Empty(done.Received.Lines);
        Assert.Equal([unit], (await me.Phone.BoxAsync()).Units.Select(u => u.Id));
        // Both lines of the history name the call and the same request.
        Assert.Equal("used,changed 1", await ScalarAsync<string>(_odd.Database,
            "SELECT string_agg(event, ',' ORDER BY id) || ' ' || count(DISTINCT request_id) FROM box_history WHERE player_id = @me AND reason = 'Growth.LimitBreak'", ("me", me.Me)));
        await me.AllIsWellAsync();
    }

    [Theory]
    [InlineData("u4", UnitTier.Star5, 2, 19)]
    [InlineData("u5", UnitTier.Star5, 2, 14)]
    [InlineData("uw", UnitTier.Star5, 3, 16)]
    [InlineData("ua", UnitTier.Awakened, 4, 23)]
    public async Task ADuplicateNobodyCanUseBecomesTokens(string kind, UnitTier tier, int breaks, int tokens)
    {
        using var me = await NewAsync(_odd);
        var state = new GrowthState(tier, 2, 3, breaks, 6, new(4, 5, 6));
        var (unit, other) = (await me.UnitAsync(kind, state), await me.UnitAsync(kind, state with { Breaks = 0, Luck = 7 }));
        Assert.Equal(tokens, (await me.LookAsync(unit)).TokensForDuplicate);
        var done = await me.BreakAsync(unit, BreakWith.DuplicateForTokens, other);
        Assert.Equal((breaks, 6, 0, 7), (done.Now.Unit.Breaks, done.Now.Unit.Luck, done.Duplicate!.KeptLuck, done.Duplicate.LostLuck));
        Assert.Equal($"Goods dupe_token {tokens}", BoxSamples.Show(done.Received));
        Assert.Equal(tokens, await me.HasAsync("dupe_token"));
        await me.AllIsWellAsync();
    }

    [Fact]
    public async Task BoostsUseNoMoreThanHelps()
    {
        using var me = await NewAsync(_odd, ("bun", 40), ("rye", 41));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 1, 2, None));
        var some = await me.BoostAsync(unit, "bun", 3);
        Assert.Equal((33, 6, 0, "bun 3", 37), (some.Now.Unit.BoostHp, some.Now.Unit.BoostAtk, some.Now.Unit.BoostDef, Show(some.Used), some.Received.Balances.Items.Single().Count));
        Assert.Equal((33, 6, 0), (some.Now.Stats.Hp - some.StatsBefore.Hp, some.Now.Stats.Atk - some.StatsBefore.Atk, some.Now.Stats.Def - some.StatsBefore.Def));
        // Room for 120, 24 and 36. 87 HP to go are 8 buns, but 18 ATK are 9.
        var full = await me.BoostAsync(unit, "bun", int.MaxValue);
        Assert.Equal((120, 24, "bun 9"), (full.Now.Unit.BoostHp, full.Now.Unit.BoostAtk, Show(full.Used)));
        var rye = await me.BoostAsync(unit, "rye", 9);
        Assert.Equal((36, "rye 9"), (rye.Now.Unit.BoostDef, Show(rye.Used)));
        Assert.Equal((28, 32), (await me.HasAsync("bun"), await me.HasAsync("rye")));
        await me.AllIsWellAsync();
    }

    /// <summary>What comes back is counted goods, so it never lands in the mail.</summary>
    [Fact]
    public async Task AFullBoxIsNoObstacle()
    {
        using var me = await NewAsync(_odd, ("loaf", 2));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 5, 0, 4, 2, None));
        var other = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 2, None));
        await BoxSamples.FillAsync(_odd, me.Me, units: 1_005);
        Assert.Equal("Goods crumb 1", BoxSamples.Show((await me.LevelUpAsync(unit, ("loaf", 2))).Received));
        Assert.Equal("Goods dupe_token 23", BoxSamples.Show((await me.BreakAsync(unit, BreakWith.DuplicateForTokens, other)).Received));
        Assert.Equal((0, 1, 23), ((await me.Phone.BoxAsync()).MailWaiting, await me.HasAsync("crumb"), await me.HasAsync("dupe_token")));
    }

    /// <summary>The two servers have different prices, as during a deploy. Nobody pays what they did not see.</summary>
    [Fact]
    public async Task AConfigThatChangedAfterTheLook()
    {
        var player = await servers.Spec.NewPlayerAsync();
        using var before = servers.Spec.Connect(player.Token);
        using var after = _odd.Connect(player.Token);
        var unit = (await before.GiveAsync(Gift.Unit("u4", 1), Gift.Goods("break_stone", 5), Gift.Goods("odd_stone", 5))).Lines[0].Unit!.Id;
        var seen = (await before.Service<IGrowthService>().GetGrowth(new() { UnitId = unit })).Seen;

        var refusal = await Assert.ThrowsAsync<RpcException>(async () => await after.Service<IGrowthService>().LimitBreak(Break(unit, seen, BreakWith.Stone)));
        Assert.Equal(GrowthErrorCodes.Changed, refusal.Status.Detail);
        Assert.Equal((0, 5, 5), await Now());
        // The new price came along, and with it the step goes through.
        var fresh = GrowthRefused.Of(refusal)!.Now;
        Assert.Equal("odd_stone", fresh.Stone!.Needs.Single().Item);
        await after.Service<IGrowthService>().LimitBreak(Break(unit, fresh.Seen, BreakWith.Stone));
        Assert.Equal((1, 5, 4), await Now());

        async Task<(int, long, long)> Now()
        {
            var goods = (await after.Service<IWalletService>().GetWallet()).Items.ToDictionary(line => line.Item, line => line.Count);
            return ((await after.BoxAsync()).Units.Single().Breaks, goods["break_stone"], goods["odd_stone"]);
        }
    }

    /// <summary>Each number of the unit, of its content and of the rules is part of what the player saw.</summary>
    [Fact]
    public void SeenStandsForEveryNumber()
    {
        var config = ConfigLoader.Load(GrowthContent.Files);
        var (terms, book) = (GrowthContent.OddTerms, new GrowthBook(GrowthContent.OddTerms, config));
        var state = new GrowthState(UnitTier.Star5, 2, 3, 1, 4, new(5, 6, 7));
        var unit = new BoxUnit(8, "ua", state);
        string Mark(GrowthBook of, BoxUnit u) => of.Mark(of.Owned(u));
        string[] marks =
        [
            Mark(book, unit), Mark(book, unit with { Id = 9 }), Mark(book, unit with { Unit = "uw" }),
            .. new[]
            {
                state with { Tier = UnitTier.Awakened }, state with { Level = 3 }, state with { Xp = 2 }, state with { Breaks = 2 }, state with { Luck = 5 },
                state with { Boosts = new(6, 5, 7) }, state with { Boosts = new(5, 7, 6) },
            }.Select(other => Mark(book, unit with { State = other })),
            .. new[]
            {
                terms with { Rules = terms.Rules with { BoostPerBreakBp = 1_001 } }, terms with { Rules = terms.Rules with { XpItems = [new("crumb", 5, null), new("loaf", 15, null), new("hot_loaf", 10, UnitElement.Fire)] } },
                terms with { Rules = terms.Rules with { Tiers = [.. terms.Rules.Tiers.Select(tier => tier.Tier == UnitTier.Awakened ? tier with { Ways = [[new(9, "root"), new(211, "gold")]] } : tier)] } },
                terms with { Rules = terms.Rules with { Tiers = [.. terms.Rules.Tiers.Select(tier => tier.Tier == UnitTier.Star3 ? tier with { Ways = [[new(3, ByElement: GrowthSamples.Each("rock")), new(40, "gold")]] } : tier)] } },
                terms with { Luck = terms.Luck with { Caps = [new(3, 13, 12), new(4, 19, 18), new(5, 32, 27)] } }, terms with { Farmed = _ => true }, terms with { Fragment = _ => "leaf" },
            }.Select(other => Mark(new(other, config), unit)),
        ];
        // With a duplicate: every number of that one too, and which of the two grows.
        var other = new BoxUnit(9, "ua", state);
        marks =
        [
            .. marks, book.Mark(book.Owned(unit), book.Owned(other)), book.Mark(book.Owned(other), book.Owned(unit)), book.Mark(book.Owned(unit), book.Owned(other with { Id = 10 })),
            .. new[]
            {
                state with { Tier = UnitTier.Awakened }, state with { Level = 3 }, state with { Xp = 2 }, state with { Breaks = 2 }, state with { Luck = 5 },
                state with { Boosts = new(6, 5, 7) }, state with { Boosts = new(5, 7, 6) },
            }.Select(grown => book.Mark(book.Owned(unit), book.Owned(other with { State = grown }))),
        ];
        Assert.Equal(marks.Length, marks.Distinct().Count());
        Assert.Equal(marks[0], Mark(new(terms, ConfigLoader.Load(GrowthContent.Files)), unit)); // the same on every server
        Assert.Equal(marks[0], Mark(book, unit with { Locked = true, Equipped = true, InTeam = true })); // these change no step of its own
    }

    /// <summary>A step that comes between the two reads of the look is in both or in neither.</summary>
    [Fact]
    public async Task TheLookIsOfOneMoment()
    {
        using var me = await NewAsync(_odd, ("odd_stone", 5));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 2, None));
        await using var hand = new NpgsqlConnection(_odd.Database);
        await hand.OpenAsync();
        await using var transaction = await hand.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE wallet", hand, transaction)) await hold.ExecuteNonQueryAsync();
        var call = me.LookAsync(unit); // has read the unit, and waits for the goods
        while (!call.IsCompleted && await ScalarAsync<long>(_odd.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'wallet'::regclass") == 0) await Task.Delay(20);
        Assert.False(call.IsCompleted, "it did not have to wait, so this test proves nothing");
        await using (var write = new NpgsqlCommand("UPDATE wallet SET amount = 4 WHERE player_id = @me", hand, transaction))
        {
            write.Parameters.AddWithValue("me", me.Me);
            Assert.Equal(1, await write.ExecuteNonQueryAsync());
        }
        await transaction.CommitAsync();
        Assert.Equal(5, (await call).Stone!.Needs.Single().Have);
        Assert.Equal(4, (await me.LookAsync(unit)).Stone!.Needs.Single().Have);
    }

    /// <summary>gRPC servers and proxies refuse headers of more than 8 KB.</summary>
    [Fact]
    public async Task ARefusalIsSmall()
    {
        using var me = await NewAsync(servers.Spec, ("gold", int.MaxValue));
        var unit = await me.UnitAsync("ua", new(UnitTier.Star5, 70, int.MaxValue, 2, 300, new(1_000, 375, 375)));
        var refusal = await Assert.ThrowsAsync<RpcException>(async () => await me.TierUp(unit, await me.SeenAsync(unit), TierCall.Awaken));
        Assert.Equal("soul 30, giant_fire_fragment 5", Show(GrowthRefused.Of(refusal)!.Missing));
        Assert.InRange(refusal.Trailers.Single(line => line.Key == GrowthRefused.Trailer).ValueBytes.Length, 100, 3_000);
    }

    /// <summary>
    /// The numbers that the server shows go into the sim of main, and come out of it as health and damage worked out by hand
    /// with the damage rules of /config. How T-052 fills the rest of a battle is not here.
    /// </summary>
    [Fact]
    public async Task SameAsSim()
    {
        using var me = await NewAsync(servers.Spec, ("break_stone", 3), ("boost_atk", 9), ("boost_def", 8), ("boost_hp", 7));
        var unit = await me.UnitAsync("ua", new(UnitTier.Awakened, 90, 0, 2, 1, None));
        for (var i = 0; i < 3; i++) await me.BreakAsync(unit, BreakWith.Stone);
        await me.BoostAsync(unit, "boost_atk", 9);
        await me.BoostAsync(unit, "boost_def", 8);
        var strong = (await me.BoostAsync(unit, "boost_hp", 7)).Now.Stats;
        var weak = (await me.LookAsync(await me.UnitAsync("ua", new(UnitTier.Star5, 70, 0, 3, 1, None)))).Stats;
        // 5,900, 3,070 and 2,130 x 1.2, and the boosts. 0.809 of them x 1.12.
        Assert.Equal(("[7129,3711,2580]", "[5345,2781,1929]"), (Text(strong), Text(weak)));

        var rules = ConfigLoader.Load(GrowthContent.Files).Combat.Damage;
        var config = new Sim.BattleConfig
        {
            Damage = new()
            {
                AttackScale = rules.AttackScale,
                AttackHalf = rules.AttackHalf,
                DefenseHalf = rules.DefenseHalf,
                MinimumDamage = rules.MinimumDamage,
                BrokenBp = rules.BrokenBp,
                ElementNeutralBp = Sim.SimInfo.FullBp,
            },
        };
        var setup = new Sim.BattleSetup { Players = [In(strong)], Waves = [new() { Enemies = [In(weak)] }] };
        var battle = Sim.Battle.Create(config, setup, seed: 5);
        var (a, b) = (battle.State.Units[0], battle.State.Units[1]);
        Assert.Equal((7_129, 5_345), (a.MaxHealth, b.MaxHealth));
        Assert.Equal((7_129, 5_345), (a.Health, b.Health));
        Assert.Equal((25_994L, 20_443L), (Hit(a, b), Hit(b, a)));

        long Hit(Sim.UnitState source, Sim.UnitState target) => new Sim.DamageModule().Calculate(
            new(config, setup, battle.State, new()), source, target, new Sim.ActionConfig(), new Sim.HitConfig { RateBp = 100 * Sim.SimInfo.FullBp }).Amount;

        static Sim.UnitSetup In(StatsInfo stats) => new() { Unit = new() { MaxHealth = stats.Hp, Attack = stats.Atk, Defense = stats.Def } };
    }

    /// <summary>The values behind the config type, against the table that the tests of the rules took from the spec.</summary>
    [Fact]
    public void TermsAreThoseOfTheSpec()
    {
        var config = ConfigLoader.Load(GrowthContent.Files);
        var terms = GrowthTerms.From(config);
        var (ours, spec) = (terms.Rules, GrowthSamples.Rules);
        Assert.Equal(Json(spec with { XpItems = [], BoostItems = [] }), Json(ours with { XpItems = [], BoostItems = [] }));
        Assert.Equal(Json(DropSamples.Luck), Json(terms.Luck));
        Assert.Equal(["boost_hp 7 0 0", "boost_atk 0 3 0", "boost_def 0 0 3", "boost_hp_king 22 0 0", "boost_atk_king 0 9 0", "boost_def_king 0 0 9"],
            ours.BoostItems.Select(item => $"{item.Id} {item.Adds.Hp} {item.Adds.Atk} {item.Adds.Def}"));
        Assert.Equal(["xp_small 100 ", "xp_big 1000 ", "xp_fire 1000 Fire", "xp_water 1000 Water", "xp_earth 1000 Earth", "xp_light 1000 Light", "xp_dark 1000 Dark"],
            ours.XpItems.Select(item => $"{item.Id} {item.Xp} {item.Element}"));
        // The box judges new copies by the same breaks.
        foreach (var line in BoxRules.From(config).Duplicates)
            Assert.Equal(line.LastBreak, ours.Tiers.Single(tier => tier.Tier == ours.Types.Single(type => type.Type.ToString() == line.Type.ToString()).Last).MaxBreaks);
        Assert.Equal("u4 False, u4b False, u5 False, ua False, ub True, uw False",
            string.Join(", ", config.Tables.UnitTable.All.Select(unit => $"{unit.Id} {terms.Farmed(unit)}").Order(StringComparer.Ordinal)));

        static string Json<T>(T value) => System.Text.Json.JsonSerializer.Serialize(value);
    }

    /// <summary>
    /// Both stand at the unit, and nothing is guessed: a unit that no banner has is not farmed because of that.
    /// </summary>
    [Fact]
    public void TheFragmentAndWhatIsFarmed()
    {
        var units = System.Text.Json.Nodes.JsonNode.Parse(GrowthContent.Files.Text("units")!)!;
        foreach (var unit in units["units"]!.AsArray())
        {
            var id = (string)unit!["id"]!;
            if (id == "u4b") unit["farmed"] = true;
            if (id == "uw") unit["fragment"] = "giant_dark_fragment"; // its element is fire
        }
        var config = ConfigLoader.Load(GrowthContent.Files.With("units", units.ToJsonString()));
        Assert.DoesNotContain(config.Tables.BannerTable.All, banner => banner.Pool.Contains("uw"));

        var terms = GrowthTerms.From(config);
        Assert.Equal(
            "u4 False , u4b True , u5 False , ua False giant_fire_fragment, ub True giant_water_fragment, uw False giant_dark_fragment",
            string.Join(", ", config.Tables.UnitTable.All.OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => $"{unit.Id} {terms.Farmed(unit)} {terms.Fragment(unit)}")));
    }

    /// <summary>A price in the config that would count for nothing stops the server.</summary>
    [Fact]
    public async Task StepsThatNobodyCouldReadAreRefusedAtTheStart()
    {
        const string Without = """{ "materials": [{ "id": "ma_1", "unearnable": "test" }], "steps": [{ "id": "gr_01", "costs": [{ "kind": "material", "id": "ma_1", "count": 3 }] }] }""";
        var database = await postgres.NewDatabaseAsync();
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, TestConfig.With(("growth", Without))));
        Assert.Contains("growth.json, gr_01: steps[0].from: is missing", refusal.Message);

        var twice = GrowthContent.Files.With("growth", GrowthContent.Files.Text("growth")!.Replace("\"star4\",\n      \"costs\"", "\"star3\",\n      \"costs\"", StringComparison.Ordinal));
        Assert.NotEqual(GrowthContent.Files.Version, twice.Version);
        Assert.Contains("2 steps from Star3 on, such as evolve_star4", Assert.Throws<InvalidOperationException>(() => GrowthTerms.From(ConfigLoader.Load(twice))).Message);
    }

    /// <summary>Not even with rules that did not come from the config.</summary>
    [Fact]
    public void ItemsTheConfigLacksAreNamed()
    {
        var (terms, config) = (GrowthContent.OddTerms, ConfigLoader.Load(GrowthContent.Files));
        _ = new GrowthBook(terms, config);
        var refusal = Assert.Throws<ArgumentException>(() => new GrowthBook(terms with { Rules = terms.Rules with { BreakStone = "no_stone" }, Fragment = unit => "no_" + unit.Id }, config));
        Assert.Contains("Units cannot grow fully: the config has no currency or material no_stone, no_u4", refusal.Message);
        Assert.Contains("no_uw", refusal.Message);
        Assert.DoesNotContain("gold", refusal.Message);
    }
}
