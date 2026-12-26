using System.Buffers;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Growth;
using Game.Server.Tests.Box;
using Grpc.Core;
using MessagePack;
using static Game.Server.Tests.Growth.Grower;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Growth;

/// <summary>Several breaks in one call. Those with one material are in the other file.</summary>
public sealed partial class GrowthTests
{
    /// <summary>With the numbers of /config: five at most, whatever the unit still has room for. One change, whatever comes in.</summary>
    [Fact]
    public async Task SeveralBreaks()
    {
        using var me = await NewAsync(servers.Spec, ("break_stone", 9));
        var unit = await me.UnitAsync("ua", new(UnitTier.Ascended, 4, 3, 0, 2, new(4, 5, 6)));
        var food = await FoodAsync(me, 1, 2, 3, 4, 5, 6);
        Assert.Equal(5, (await me.LookAsync(unit)).MostAtOnce); // it has room for seven
        await RefusedAsync(me, GrowthErrorCodes.BadCount, Breaks(unit, "", food));
        await RefusedAsync(me, GrowthErrorCodes.BadCount, Breaks(unit, "", food[..5], stones: 1));
        await RefusedAsync(me, GrowthErrorCodes.BadCount, Breaks(unit, "", [], stones: 6, BreakWith.Stone));

        var request = await me.SeeAsync(Breaks(unit, "", food[..5]));
        var done = await me.DoneAsync(me.Growth.LimitBreak(request));
        var now = done.Now.Unit;
        Assert.Equal((5, 17, 4, 3, 4, 5, 6), (now.Breaks, now.Luck, now.Level, now.Xp, now.BoostHp, now.BoostAtk, now.BoostDef));
        Assert.Equal(food[..5], done.Duplicates.Select(used => used.Unit.Id));
        Assert.Equal((food[0], 0, 0), (done.Duplicate!.Unit.Id, done.Used.Length, done.Received.Lines.Length));
        Assert.Equal([unit, food[5]], (await me.Phone.BoxAsync()).Units.Select(there => there.Id).Order());
        // Each break counts for the missions, and the whole call is one request in the history. A repeat adds nothing to either.
        await Assert5Async();
        Assert.Equal(Text(done), Text(await me.Growth.LimitBreak(request)));
        await Assert5Async();

        // Two places are left, so three are too many, and with a stone two are enough.
        Assert.Equal(2, done.Now.MostAtOnce);
        await RefusedAsync(me, GrowthErrorCodes.MaxBreaks, Breaks(unit, "", [food[5]], stones: 2));
        var last = await me.DoneAsync(me.Growth.LimitBreak(await me.SeeAsync(Breaks(unit, "", [food[5]], stones: 1))));
        Assert.Equal((7, 23, "break_stone 1", 8), (last.Now.Unit.Breaks, last.Now.Unit.Luck, Show(last.Used), await me.HasAsync("break_stone")));
        Assert.Equal((5, 50), (last.Now.MostAtOnce, last.Now.TokensForDuplicate)); // from now on tokens, as many at once
        Assert.Equal(7, await me.GrownAsync());

        await me.AllIsWellAsync();

        // Stones alone, by the mark of the screen, and one that is short of them.
        using var smith = await NewAsync(servers.Spec, ("break_stone", 8));
        var plain = await smith.UnitAsync("ua", new(UnitTier.Star3, 1, 0, 0, 1, None));
        var stones = await smith.DoneAsync(smith.Growth.LimitBreak(Breaks(plain, await smith.SeenAsync(plain), [], stones: 5, BreakWith.Stone)));
        Assert.Equal((5, 1, "break_stone 5", 0, 0), (stones.Now.Unit.Breaks, stones.Now.Unit.Luck, Show(stones.Used), stones.Duplicates.Length, stones.Now.MostAtOnce));
        var poor = await smith.UnitAsync("ua", new(UnitTier.Star3, 1, 0, 0, 1, None));
        var copy = await FoodAsync(smith, 1);
        await RefusedAsync(smith, WalletErrorCodes.NotEnough, Breaks(poor, "", [], stones: 5, BreakWith.Stone), "break_stone 2");
        await RefusedAsync(smith, WalletErrorCodes.NotEnough, Breaks(poor, "", copy, stones: 4), "break_stone 1");
        await smith.AllIsWellAsync();

        async Task Assert5Async()
        {
            Assert.Equal(5, await me.GrownAsync());
            Assert.Equal("used,used,used,used,used,changed 1", await ScalarAsync<string>(servers.Spec.Database,
                "SELECT string_agg(event, ',' ORDER BY id) || ' ' || count(DISTINCT request_id) FROM box_history WHERE player_id = @me AND reason = 'Growth.LimitBreak'", ("me", me.Me)));
        }
    }

    /// <summary>Several duplicates of a unit that has all its breaks: tokens for each, and no break that a mission could count.</summary>
    [Fact]
    public async Task SeveralDuplicatesBecomeTokens()
    {
        using var me = await NewAsync(_odd);
        var full = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 4, 2, None));
        var food = await FoodAsync(me, 5, 6, 7, 8);
        Assert.Equal(3, (await me.LookAsync(full)).MostAtOnce);
        await RefusedAsync(me, GrowthErrorCodes.BadCount, Breaks(full, "", food, with: BreakWith.DuplicateForTokens));
        await RefusedAsync(me, GrowthErrorCodes.MaxBreaks, Breaks(full, "", food[..2]));
        await RefusedAsync(me, GrowthErrorCodes.SameUnit, Breaks(full, "", [food[0], food[1], food[0]], with: BreakWith.DuplicateForTokens));
        Assert.Null(await me.LookThenStepAsync(seen => Breaks(full, seen, food[..3], with: BreakWith.DuplicateForTokens)));
        Assert.Equal((69, 1, 0), (await me.HasAsync("dupe_token"), (await me.Phone.BoxAsync()).Units.Length - 1, await me.GrownAsync()));
        var last = await me.DoneAsync(me.Growth.LimitBreak(await me.SeeAsync(Breaks(full, "", food[3..], with: BreakWith.DuplicateForTokens))));
        Assert.Equal((4, 2, 0, 8), (last.Now.Unit.Breaks, last.Now.Unit.Luck, last.Duplicates[0].KeptLuck, last.Duplicates[0].LostLuck));
        await me.AllIsWellAsync();
    }

    /// <summary>
    /// The Luck of each duplicate stops at the cap right after its own break, so the first ones keep more. What the preview says is
    /// what comes, and at the end it is the same as one call after the other.
    /// </summary>
    [Fact]
    public async Task SeveralBreaksPreview()
    {
        using var me = await NewAsync(_odd, ("odd_stone", 9));
        foreach (var (luck, kept) in new[]
        {
            (new[] { 6, 9, 4 }, "6-0 5-4 0-4"), ([9, 4, 6], "9-0 2-2 0-6"), ([11, 1, 1], "11-0 0-1 0-1"), ([1, 1, 1], "1-0 1-0 1-0"),
        })
        {
            var state = new GrowthState(UnitTier.Ascended, 4, 3, 1, 20, new(4, 5, 6)); // the cap is 31
            var (unit, twin) = (await me.UnitAsync("ua", state), await me.UnitAsync("ua", state));
            var (food, same) = (await FoodAsync(me, luck), await FoodAsync(me, luck));
            var before = (await me.StateAsync(), await me.GrownAsync());
            var request = Breaks(unit, "", food);
            var look = await me.Growth.GetLimitBreakPreview(request);
            Assert.Equal(before, (await me.StateAsync(), await me.GrownAsync()));
            Assert.Equal(kept, string.Join(' ', look.After!.Duplicates.Select(used => $"{used.KeptLuck}-{used.LostLuck}")));
            Assert.Equal((4, 20 + look.After.Duplicates.Sum(used => used.KeptLuck)), (look.After.Now.Unit.Breaks, look.After.Now.Unit.Luck));
            request.Seen = look.Seen;
            Assert.Equal(Text(look.After), Text(await me.DoneAsync(me.Growth.LimitBreak(request))));

            // The twin the old way, one tap for each.
            var grown = await me.GrownAsync();
            Assert.Equal(before.Item2 + 3, grown);
            var one = new List<UsedDuplicate>();
            foreach (var id in same) one.Add((await me.BreakAsync(twin, BreakWith.Duplicate, id)).Duplicate!);
            Assert.Equal(grown + 3, await me.GrownAsync());
            Assert.Equal(kept, string.Join(' ', one.Select(used => $"{used.KeptLuck}-{used.LostLuck}")));
            var (many, single) = (await me.LookAsync(unit), await me.LookAsync(twin));
            Assert.Equal((Text(many.Stats), many.Unit.Breaks, many.Unit.Luck), (Text(single.Stats), single.Unit.Breaks, single.Unit.Luck));
        }
        // Any mixture, also with one that cannot be: what the preview says is what the step does.
        foreach (var (breaks, copies, stones, code) in new[]
        {
            (0, 2, 1, null), (0, 1, 2, null), (2, 2, 0, null), (2, 2, 1, GrowthErrorCodes.MaxBreaks), (3, 0, 2, GrowthErrorCodes.MaxBreaks), (0, 2, 2, GrowthErrorCodes.BadCount), (0, 0, 3, (string?)null),
        })
        {
            var unit = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, breaks, 2, None));
            var food = await FoodAsync(me, [.. Enumerable.Repeat(3, copies)]);
            Assert.Equal(code, await me.LookThenStepAsync(seen => Breaks(unit, seen, food, stones, copies == 0 ? BreakWith.Stone : BreakWith.Duplicate)));
        }
        await me.AllIsWellAsync();
    }

    /// <summary>One bad material, wherever it stands in the list, and nothing of the list is used.</summary>
    [Fact]
    public async Task SeveralBreaksOneOfThemBad()
    {
        using var me = await NewAsync(_odd, ("odd_stone", 9));
        var box = me.Phone.Service<IBoxService>();
        var unit = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 0, 2, None));
        var food = await FoodAsync(me, 3, 4);
        var (locked, worn, inTeam) = (await FoodAsync(me, 5), await FoodAsync(me, 6), await FoodAsync(me, 7));
        await box.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = locked[0], Locked = true });
        await me.Phone.RunAsync(new() { Wear = [(await me.Phone.GiveAsync(Gift.Item("eq_1"))).Lines[0].Item!.Id], WornBy = worn[0] });
        await box.SaveTeam(new() { RequestId = Guid.NewGuid(), Number = 2, Units = [0, inTeam[0], 0, 0] });
        var foreign = await me.UnitAsync("ub", new(UnitTier.Star5, 1, 0, 0, 2, None));
        foreach (var (bad, code) in new[]
        {
            (food[0], GrowthErrorCodes.SameUnit), (unit, GrowthErrorCodes.SameUnit), (foreign, GrowthErrorCodes.OtherKind),
            (locked[0], BoxErrorCodes.UnitLocked), (worn[0], BoxErrorCodes.UnitEquipped), (inTeam[0], BoxErrorCodes.UnitInTeam),
        })
            foreach (var list in new long[][] { [bad, .. food], [food[0], bad, food[1]], [.. food, bad] })
                foreach (var with in new[] { BreakWith.Duplicate, BreakWith.DuplicateForTokens })
                    await RefusedAsync(me, code, Breaks(unit, "", list, with: with));

        // Also when there would be too few places anyway: the reason is the one that the player can see and mend.
        var tight = await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 3, 2, None));
        await RefusedAsync(me, BoxErrorCodes.UnitLocked, Breaks(tight, "", [.. food, locked[0]]));

        // Of another player, never there, or used up by now: nothing to look at, and the step says that things have changed.
        var gone = await FoodAsync(me, 8);
        await me.BreakAsync(tight, BreakWith.Duplicate, gone[0]);
        foreach (var id in new[] { me.TheirUnit, gone[0], 0, -1, long.MaxValue })
        {
            await me.NonsenseAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => me.PreviewAsync(Breaks(unit, "", [food[0], id])));
            await me.RefusedAsync(GrowthErrorCodes.Changed, unit, async seen => await me.Growth.LimitBreak(Breaks(unit, seen, [food[0], id])));
        }

        // One of them was locked, or grew, after the look. And the mark of other materials, or of another order, is no yes to these.
        var request = await me.SeeAsync(Breaks(unit, "", food));
        await me.RefusedAsync(GrowthErrorCodes.Changed, unit, async _ => await me.Growth.LimitBreak(Breaks(unit, request.Seen, [food[1], food[0]])));
        await me.RefusedAsync(GrowthErrorCodes.Changed, unit, async _ => await me.Growth.LimitBreak(Breaks(unit, request.Seen, food[..1])));
        await me.RefusedAsync(GrowthErrorCodes.Changed, unit, async seen => await me.Growth.LimitBreak(Breaks(unit, seen, food)));
        await box.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = food[1], Locked = true });
        await me.RefusedAsync(BoxErrorCodes.UnitLocked, unit, async _ => await me.Growth.LimitBreak(request));
        await box.LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = food[1], Locked = false });
        await me.BreakAsync(food[1], BreakWith.Stone);
        await me.RefusedAsync(GrowthErrorCodes.Changed, unit, async _ => await me.Growth.LimitBreak(request));

        // A duplicate that was broken itself counts as one break, and says what goes with it.
        var done = await me.DoneAsync(me.Growth.LimitBreak(await me.SeeAsync(Breaks(unit, "", food))));
        Assert.Equal((2, 9, "0 1"), (done.Now.Unit.Breaks, done.Now.Unit.Luck, string.Join(' ', done.Duplicates.Select(used => used.Unit.Breaks))));

        // Requests that no app of ours sends.
        foreach (var nonsense in new[]
        {
            Breaks(unit, "", null!), Breaks(unit, "", []), Breaks(unit, "", [.. Enumerable.Range(1, 21).Select(id => (long)id)]), Breaks(unit, "", food, with: BreakWith.Stone), Breaks(unit, "", food, with: BreakWith.Nothing),
            Breaks(unit, "", food, 1, BreakWith.DuplicateForTokens), Breaks(unit, "", [], 1), Breaks(unit, "", food, -1), Breaks(unit, "", [], -1, BreakWith.Stone), Both(),
        })
        {
            await me.NonsenseAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.PreviewAsync(nonsense));
            await me.NonsenseAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => me.RunAsync(nonsense));
        }
        await RefusedAsync(me, GrowthErrorCodes.BadCount, Breaks(unit, "", locked, int.MaxValue));
        await RefusedAsync(me, GrowthErrorCodes.BadCount, Breaks(unit, "", [], int.MaxValue, BreakWith.Stone));
        await me.AllIsWellAsync();

        LimitBreakRequest Both()
        {
            var both = Breaks(unit, "", food);
            both.DuplicateId = locked[0];
            return both;
        }
    }

    /// <summary>
    /// At one moment, eight times: as one request everybody gets the one answer, as eight taps one is taken. And two units that want
    /// one duplicate in common: one of them gets all of its own, the other nothing at all.
    /// </summary>
    [Fact]
    public async Task SeveralBreaksOnce()
    {
        using var me = await NewAsync(_odd, ("odd_stone", 99));
        foreach (var oneRequest in new[] { true, false })
        {
            var (unit, food, grown) = (await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 0, 2, None)), await FoodAsync(me, 3, 4), await me.GrownAsync());
            var (one, stones) = (await me.SeeAsync(Breaks(unit, "", food, 1)), await me.HasAsync("odd_stone"));
            var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AnswerAsync(oneRequest ? one : Breaks(unit, one.Seen, food, 1))));
            Assert.Equal(oneRequest ? 0 : 7, answers.Count(answer => answer == GrowthErrorCodes.Changed));
            var won = Assert.Single(answers.Distinct(), answer => answer != GrowthErrorCodes.Changed);
            Assert.StartsWith("[[[", won);
            var now = (await me.LookAsync(unit)).Unit;
            Assert.Equal((3, 9, stones - 1, grown + 3), (now.Breaks, now.Luck, await me.HasAsync("odd_stone"), await me.GrownAsync()));
            if (!oneRequest) continue;
            // The answer got lost, and much happened before the app asked again.
            await me.BreakAsync(unit, BreakWith.Stone);
            Assert.Equal(won, Text(await me.Growth.LimitBreak(one)));
            one.Stones = 0;
            await me.NonsenseAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () => await me.Growth.LimitBreak(one));
        }
        for (var round = 0; round < 6; round++)
        {
            var plain = new GrowthState(UnitTier.Ascended, 1, 0, 0, 2, None);
            var (a, b, food) = (await me.UnitAsync("ua", plain), await me.UnitAsync("ua", plain), await FoodAsync(me, 10, 1, 10));
            var (first, second) = (await me.SeeAsync(Breaks(a, "", food[..2])), await me.SeeAsync(Breaks(b, "", food[1..])));
            var answers = await Task.WhenAll(AnswerAsync(first), AnswerAsync(second));
            var units = (await me.Phone.BoxAsync()).Units.ToDictionary(unit => unit.Id);
            var (winner, loser, left) = answers[0].StartsWith('[') ? (a, b, food[2]) : (b, a, food[0]);
            Assert.Single(answers, GrowthErrorCodes.Changed);
            Assert.Equal((2, 13, 0, 2), (units[winner].Breaks, units[winner].Luck, units[loser].Breaks, units[loser].Luck));
            Assert.Equal([left], food.Where(units.ContainsKey));
        }
        await me.AllIsWellAsync();

        async Task<string> AnswerAsync(LimitBreakRequest request)
        {
            try
            {
                return Text(await me.Growth.LimitBreak(request));
            }
            catch (RpcException e)
            {
                return e.Status.Detail;
            }
        }
    }

    /// <summary>An app from before several breaks: its bytes mean what they meant, and it finds what it knows in the answer.</summary>
    [Fact]
    public async Task ABreakOfAnOldApp()
    {
        using var me = await NewAsync(_odd, ("odd_stone", 2));
        var (unit, food) = (await me.UnitAsync("ua", new(UnitTier.Ascended, 1, 0, 0, 2, None)), await FoodAsync(me, 3));
        var stone = MessagePackSerializer.Deserialize<LimitBreakRequest>(First(5, MessagePackSerializer.Serialize(Break(unit, await me.SeenAsync(unit), BreakWith.Stone))));
        Assert.Equal((unit, BreakWith.Stone, 0L, 0, 0), (stone.UnitId, stone.With, stone.DuplicateId, stone.Duplicates.Length, stone.Stones));
        Assert.Equal((1, "odd_stone 1"), (await me.DoneAsync(me.Growth.LimitBreak(stone)) is var one ? one.Now.Unit.Breaks : 0, Show(one.Used)));
        var copy = MessagePackSerializer.Deserialize<LimitBreakRequest>(First(5, MessagePackSerializer.Serialize(Break(unit, await me.SeenAsync(unit, food[0]), BreakWith.Duplicate, food[0]))));
        var answer = await me.DoneAsync(me.Growth.LimitBreak(copy));
        var old = MessagePackSerializer.Deserialize<GrowthReply>(First(6, MessagePackSerializer.Serialize(answer)));
        Assert.Equal((2, food[0], 3, 0), (old.Now.Unit.Breaks, old.Duplicate!.Unit.Id, old.Duplicate.KeptLuck, old.Duplicates.Length));

        static byte[] First(int keys, byte[] message)
        {
            var reader = new MessagePackReader(message);
            var buffer = new ArrayBufferWriter<byte>();
            var writer = new MessagePackWriter(buffer);
            Assert.True(reader.ReadArrayHeader() > keys);
            writer.WriteArrayHeader(keys);
            for (var i = 0; i < keys; i++) writer.WriteRaw(reader.ReadRaw());
            writer.Flush();
            return buffer.WrittenSpan.ToArray();
        }
    }

    /// <summary>Duplicates of "ua" that never grew, one for each of these, with so much Luck.</summary>
    private static async Task<long[]> FoodAsync(Grower me, params int[] luck)
    {
        var ids = new List<long>();
        foreach (var each in luck) ids.Add(await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, each, None)));
        return [.. ids];
    }

    /// <summary>The preview says so, the step does so, nothing is different afterwards, and no mission has moved.</summary>
    private static async Task RefusedAsync(Grower me, string code, LimitBreakRequest request, string missing = "")
    {
        var grown = await me.GrownAsync();
        var look = await me.Growth.GetLimitBreakPreview(request);
        Assert.Equal((code, null, missing), (look.Refused, look.After, Show(look.Missing)));
        request.Seen = look.Seen;
        await me.RefusedAsync(code, request.UnitId, async _ => await me.Growth.LimitBreak(request), missing);
        Assert.Equal(grown, await me.GrownAsync());
    }
}
