using Game.Contracts;
using Game.Server.Tests.Box;
using Game.Server.Tests.Growth;
using Grpc.Core;
using static Game.Server.Tests.Equipment.Smith;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Equipment;

/// <summary>Several breaks of an item in one call.</summary>
public sealed partial class EquipmentTests
{
    /// <summary>With the numbers of /config ten at most, because an item has no more. All or nothing, one change, and each break counts for the missions.</summary>
    [Fact]
    public async Task SeveralBreaks()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), EquipmentContent.ConfigWithStones);
        GrowthContent.CountGrowing(server);
        using var me = await NewAsync(server, ("stone_physical", 11));
        var (sword, copies) = (await me.ItemAsync("sword", 1, 0), new List<long>());
        for (var i = 0; i < 11; i++) copies.Add(await me.ItemAsync("sword", 1, i == 4 ? 2 : 0));
        await me.RefusedAsync(EquipmentErrorCodes.MaxBreaks, Break(sword, 0, [.. copies]));
        await me.RefusedAsync(EquipmentErrorCodes.MaxBreaks, Break(sword, 11));
        Assert.Equal(0, await GrowthContent.GrownAsync(me.Database, me.Me));

        // Eight times at one moment, as the app repeats it, and once more later: one change, one answer.
        var request = await me.SeeAsync(Break(sword, 0, [.. copies[..10]]));
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => Text(await me.Work.LimitBreakItem(request))));
        var step = (await me.Work.LimitBreakItem(request)).Step;
        Assert.Equal(Text(await me.Work.LimitBreakItem(request)), Assert.Single(answers.Distinct()));
        Assert.Equal((10, 25_900, 10, 2), (step.After.Item.Breaks, step.After.Numbers.CooldownMs, step.Used.Sum(used => used.Gives), step.Used[4].LostBreaks));
        Assert.Equal(copies[..10], step.Used.Select(used => used.Item.Id));
        Assert.Equal([sword, copies[10]], (await me.Phone.BoxAsync()).Items.Select(item => item.Id).Order());
        Assert.Equal(10, await GrowthContent.GrownAsync(me.Database, me.Me));
        Assert.Equal("10 used, 1 changed, 1 request", await ScalarAsync<string>(me.Database,
            """
            SELECT count(*) FILTER (WHERE event = 'used') || ' used, ' || count(*) FILTER (WHERE event = 'changed') || ' changed, ' || count(DISTINCT request_id) || ' request'
            FROM box_history WHERE player_id = @me AND reason = 'Equipment.LimitBreakItem'
            """, ("me", me.Me)));
        await me.RefusedAsync(EquipmentErrorCodes.MaxBreaks, Break(sword, 0, copies[10]));

        // With stones the same: ten in one tap.
        await me.DoAsync(Break(copies[10], 10));
        Assert.Equal((20, 1), (await GrowthContent.GrownAsync(me.Database, me.Me), await me.HasAsync("stone_physical")));
        await me.AllIsWellAsync();
    }

    /// <summary>One bad copy, wherever it stands in the list, and none is used. Nor does any mission move.</summary>
    [Fact]
    public async Task SeveralBreaksOneOfThemBad()
    {
        using var me = await NewAsync(_odd);
        var (sword, good, more) = (await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync());
        var (locked, worn, axe) = (await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync("axe"));
        await me.LockAsync(locked);
        await me.Phone.RunAsync(new() { Wear = [worn], WornBy = await me.UnitAsync() });
        foreach (var (bad, code) in new[]
        {
            (good, EquipmentErrorCodes.SameItem), (sword, EquipmentErrorCodes.SameItem), (axe, EquipmentErrorCodes.OtherKind), (locked, BoxErrorCodes.ItemLocked), (worn, BoxErrorCodes.ItemWorn),
        })
            foreach (var list in new long[][] { [bad, good, more], [good, bad, more], [good, more, bad] })
                await me.RefusedAsync(code, Break(sword, 0, list));
        foreach (var gone in new[] { me.TheirItem, 0, -1, long.MaxValue })
            await me.RefusedAsync(ErrorCodes.NotFound, async () => await me.Work.GetLimitBreakItemPreview(Break(sword, 0, good, gone)), StatusCode.NotFound);
        Assert.Equal(0, await GrowthContent.GrownAsync(me.Database, me.Me));

        // Two items want one copy in common at one moment: one gets both of its own, the other nothing.
        for (var round = 0; round < 4; round++)
        {
            var (a, b, own, shared, other) = (await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync());
            var (first, second) = (await me.SeeAsync(Break(a, 0, own, shared)), await me.SeeAsync(Break(b, 0, shared, other)));
            var answers = await Task.WhenAll(AnswerAsync(() => StepAsync(me.Work, first)), AnswerAsync(() => StepAsync(me.Work, second)));
            Assert.Equal(["", Changed], answers.Order(StringComparer.Ordinal));
            var (winner, loser, left) = answers[0].Length == 0 ? (a, b, other) : (b, a, own);
            var items = (await me.Phone.BoxAsync()).Items.ToDictionary(item => item.Id, item => item.Breaks);
            Assert.Equal((2, 0), (items[winner], items[loser]));
            Assert.Equal([left], new[] { own, shared, other }.Where(items.ContainsKey));
            Assert.Equal((round + 1) * 2, await GrowthContent.GrownAsync(me.Database, me.Me));
        }
        await me.AllIsWellAsync();
    }
}
