using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Server.Tests.Box;
using Grpc.Core;
using MagicOnion;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Equipment.Smith;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Equipment;

[Collection(ServerTests.Name)]
public sealed partial class EquipmentTests(EquipmentServers servers, PostgresFixture postgres) : IClassFixture<EquipmentServers>
{
    private const string Changed = EquipmentErrorCodes.Changed;

    private readonly TestServer _odd = servers.Odd;

    /// <summary>Everything on the screen of a unit, in numbers worked out by hand from the odd rules.</summary>
    [Fact]
    public async Task TheScreenOfAUnit()
    {
        using var me = await NewAsync(_odd);
        var (unit, other) = (await me.UnitAsync("ua", 2), await me.UnitAsync());
        var worn = await me.ItemAsync("sword", 2, 1);
        var (balm3, balm4, axe, sword) = (await me.ItemAsync("balm3", 2), await me.ItemAsync("balm4"), await me.ItemAsync("axe"), await me.ItemAsync());
        await me.ItemAsync("wand");
        await me.ItemAsync("shield");
        await me.Phone.RunAsync(new() { Wear = [worn], WornBy = unit });
        await me.Phone.RunAsync(new() { Wear = [axe], WornBy = other });
        await me.LockAsync(balm3);

        var look = await me.UnitScreenAsync(unit);
        Assert.Equal(unit, look.Unit.UnitId);
        // 3 to 5 stars and 2 to 4 stars over 4 breaks, of which there are 2.
        Assert.Equal([(ItemType.Physical, 5, 5), (ItemType.Heal, 4, 5), (ItemType.Support, 3, 4)], look.Unit.Slots.Select(slot => (slot.Type, slot.Stars, slot.StarsAtMost)));
        Assert.Equal([worn, null, null], look.Unit.Slots.Select(slot => slot.Item?.Item.Id));
        Assert.Equal([worn, balm3, balm4, axe, sword], look.Choices.Select(choice => choice.Item.Item.Id)); // no slot takes magic or defense

        var swordLook = look.Unit.Slots[0].Item!;
        Assert.Equal(Text(new ItemInfo { Id = worn, Item = "sword", Level = 2, Breaks = 1, WornBy = unit, Slot = 0 }), Text(swordLook.Item));
        // 91% of 1,000, 250 and 33, 97% of 700,000, and 93% of 37,000.
        Assert.Equal((ItemType.Physical, 5, "[910,227,30,9700,679000,34410]"), (swordLook.Type, swordLook.Stars, Text(swordLook.Numbers)));
        Assert.Equal(Text(swordLook), Text(look.Choices[0].Item));
        var balm = look.Choices[1].Item;
        Assert.Equal((true, ItemType.Heal, 3, "[99,0,7,10500,0,30000]"), (balm.Item.Locked, balm.Type, balm.Stars, Text(balm.Numbers)));

        const string Wrong = EquipmentErrorCodes.WrongType;
        Assert.Equal([EquipmentErrorCodes.AlreadyThere, Wrong, Wrong], look.Choices[0].Slots.AsEnumerable());
        Assert.Equal([Wrong, null, Wrong], look.Choices[1].Slots.AsEnumerable()); // a locked one can be worn
        Assert.Equal([Wrong, null, Wrong], look.Choices[2].Slots.AsEnumerable());
        Assert.Equal([EquipmentErrorCodes.WornByOther, Wrong, Wrong], look.Choices[3].Slots.AsEnumerable());
        Assert.Equal([null, Wrong, Wrong], look.Choices[4].Slots.AsEnumerable());
        // Without breaks 4 stars are too many.
        Assert.Equal([Wrong, EquipmentErrorCodes.TooManyStars, Wrong], (await me.UnitScreenAsync(other)).Choices.Single(choice => choice.Item.Item.Id == balm4).Slots.AsEnumerable());
        // Two physical slots, and one sword is enough for a unit.
        var two = await me.UnitAsync("uw", 4);
        await me.Phone.RunAsync(new() { Wear = [sword], WornBy = two });
        Assert.Equal([EquipmentErrorCodes.WornByOther, EquipmentErrorCodes.SameKindTwice, Wrong], (await me.UnitScreenAsync(two)).Choices.Single(choice => choice.Item.Item.Id == worn).Slots.AsEnumerable());
        await me.AllIsWellAsync();
    }

    [Fact]
    public async Task TheScreenOfAnItem()
    {
        using var me = await NewAsync(_odd);
        var item = await me.ItemAsync("sword", 2, 1);
        var (grown, broken, fresh, locked, worn) = (await me.ItemAsync("sword", 3), await me.ItemAsync("sword", 1, 2), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync());
        await me.ItemAsync("axe");
        await me.LockAsync(locked);
        await me.Phone.RunAsync(new() { Wear = [worn], WornBy = await me.UnitAsync() });
        var look = await me.ItemScreenAsync(item);
        Assert.Equal((item, "[910,227,30,9700,679000,34410]", 4, 4, false), (look.Item.Item.Id, Text(look.Item.Numbers), look.MaxLevel, look.MaxBreaks, look.MoreCopies));
        Assert.Equal(
            [(fresh, null, 1), (grown, null, 3), (broken, null, 1), (locked, BoxErrorCodes.ItemLocked, 1), (worn, BoxErrorCodes.ItemWorn, 1)],
            look.Copies.Select(copy => (copy.Item.Item.Id, copy.Refused, copy.Item.Item.Level)));
        Assert.Equal(2, (await me.ItemScreenAsync(await me.ItemAsync("twig"))).MaxLevel);

        // At its end no copy helps. Also above it, when the config was made smaller: it counts as at the limit.
        foreach (var (level, breaks) in new[] { (4, 4), (7, 9) })
        {
            var full = await me.ItemScreenAsync(await me.ItemAsync("sword", level, breaks));
            Assert.Equal("[1270,317,41,13100,917000,26640]", Text(full.Item.Numbers));
            Assert.All(full.Copies, copy => Assert.NotNull(copy.Refused));
        }

        // More copies than fit: the good ones stay.
        var axe = await me.ItemAsync("axe");
        var got = await me.Phone.GiveAsync(Gift.Item("axe", 1, new(3, 0)), Gift.Item("axe", 49, new(2, 0)));
        await me.LockAsync(got.Lines[2].Item!.Id);
        look = await me.ItemScreenAsync(axe);
        Assert.Equal((50, true), (look.Copies.Length, look.MoreCopies));
        Assert.Equal([1, .. Enumerable.Repeat(2, 48), 3], look.Copies.Select(copy => copy.Item.Item.Level));
        Assert.All(look.Copies, copy => Assert.Null(copy.Refused));
        await me.Phone.RunAsync(new() { UseItems = [got.Lines[0].Item!.Id] });
        look = await me.ItemScreenAsync(axe);
        Assert.Equal((50, false, BoxErrorCodes.ItemLocked), (look.Copies.Length, look.MoreCopies, look.Copies[^1].Refused));
        await me.AllIsWellAsync();
    }

    [Fact]
    public async Task TheScreenOfTheRecipes()
    {
        using var me = await NewAsync(_odd, ("ore_physical", 11), ("gold", 58), ("dust", 2), ("core", 80), ("crystals", 27));
        await PaidCrystalsAsync(me, 14);
        var recipes = (await me.Work.GetRecipes()).Recipes;
        Assert.Equal(["craft_sword", "craft_twig", "craft_axe", "craft_begun"], recipes.Select(recipe => recipe.Recipe)); // nobody hears of the secret one
        Assert.Equal("""["craft_sword","sword",0,5,[800,200,26,9000,630000,37000],2,true,[["ore_physical",4,11,0],["gold",19,58,0]],2]""", Text(recipes[0]));
        Assert.Equal("""["craft_twig","twig",0,3,[1,2,3,10000,0,30000],0,true,[["dust",3,2,1]],0]""", Text(recipes[1]));
        Assert.Equal("""["craft_axe","axe",0,5,[0,1,2,9000,0,30000],3,false,[["core",8,80,0]],0]""", Text(recipes[2])); // chapter 3 is not won
        Assert.Equal("""["craft_begun","shield",2,4,[1,2,3,10000,0,30000],1,true,[["crystals",10,41,0]],4]""", Text(recipes[3])); // of both kinds
        await me.Phone.GiveAsync(Gift.Goods("dust", 97));
        Assert.Equal(6, (await me.RecipeAsync("craft_twig")).Most); // enough for 33, but no more than 6 at once
        var paid = await me.DoAsync(Craft("craft_begun", 3));
        Assert.Equal((0, 11), (paid.Received.Balances.CrystalsFree, paid.Received.Balances.CrystalsPaid));
        await me.AllIsWellAsync();
    }

    /// <summary>All that the previews and answers say, in numbers worked out by hand. DoAsync compares each preview with its step.</summary>
    [Fact]
    public async Task TheAnswers()
    {
        using var me = await NewAsync(_odd, Rich);
        var (first, second) = (await me.UnitAsync(), await me.UnitAsync());
        var (sword, axe) = (await me.ItemAsync("sword", 2, 1), await me.ItemAsync("axe"));

        var on = await me.DoAsync(Equip(first, 0, sword));
        Assert.Equal((first, sword, null), (on.Unit.UnitId, on.Unit.Slots[0].Item!.Item.Id, on.TakenFrom));
        Assert.Equal([(sword, first)], on.Moved.Select(item => (item.Item.Id, item.Item.WornBy)));
        await me.DoAsync(Equip(second, 0, axe));
        var taken = await me.DoAsync(Equip(second, 0, sword, true));
        Assert.Equal([(axe, 0), (sword, second)], taken.Moved.Select(item => (item.Item.Id, item.Item.WornBy)));
        Assert.Equal((first, null), (taken.TakenFrom!.UnitId, taken.TakenFrom.Slots[0].Item));
        var off = await me.DoAsync(Equip(second, 0, 0));
        Assert.Equal((second, null, null), (off.Unit.UnitId, off.Unit.Slots[0].Item, off.TakenFrom));
        Assert.Equal([(sword, 0L)], off.Moved.Select(item => (item.Item.Id, item.Item.WornBy)));

        var enhanced = await me.DoAsync(Enhance(sword, 4));
        Assert.Equal((sword, 4, 1), (enhanced.Step.After.Item.Id, enhanced.Step.After.Item.Level, enhanced.Step.After.Item.Breaks));
        Assert.Equal(("[910,227,30,9700,679000,34410]", "[1270,317,41,13100,917000,34410]"), (Text(enhanced.Step.Before), Text(enhanced.Step.After.Numbers)));
        Assert.Equal(("ore_physical 12/103, core 2/102, gold 30/1007", 0), (Show(enhanced.Step.Price), enhanced.Step.Used.Length));
        Assert.Equal((0, 108, "core 100, gold 977, ore_physical 91"), (enhanced.Balances.CrystalsPaid, enhanced.Balances.CrystalsFree, Show(enhanced.Balances.Items)));

        var stones = (await me.DoAsync(Break(sword, 2))).Step;
        Assert.Equal((4, 3), (stones.After.Item.Level, stones.After.Item.Breaks));
        Assert.Equal((34410, 29230, "odd_physical 4/105", 0), (stones.Before.CooldownMs, stones.After.Numbers.CooldownMs, Show(stones.Price), stones.Used.Length)); // 7% of 37,000 for each

        var (eater, copy, old) = (await me.ItemAsync("sword", 3), await me.ItemAsync("sword", 2), await me.ItemAsync("sword", 1, 2));
        var used = await me.DoAsync(Break(eater, 0, old, copy));
        Assert.Equal((3, 2, 0, 108), (used.Step.After.Item.Level, used.Step.After.Item.Breaks, used.Step.Price.Length, used.Balances.CrystalsFree));
        Assert.Equal([(copy, "sword", 2, 0, 1, 0), (old, "sword", 1, 2, 1, 2)], used.Step.Used.Select(gone => (gone.Item.Id, gone.Item.Item, gone.Item.Level, gone.Item.Breaks, gone.Gives, gone.LostBreaks)));

        // Where they count, two breaks and the copy itself are three. Only two of them fit.
        using var phone = me.SecondPhone(servers.Kept);
        var over = Break(eater, 0, await me.ItemAsync("sword", 1, 2));
        over = With(over, (await PreviewAsync(phone.Service<IEquipmentService>(), over)).Seen);
        var full = (await phone.Service<IEquipmentService>().LimitBreakItem(over)).Step;
        Assert.Equal((4, 2, 1), (full.After.Item.Breaks, full.Used.Single().Gives, full.Used.Single().LostBreaks));

        var made = await me.DoAsync(Craft("craft_sword", 2));
        Assert.Equal(("sword", 2, 0, "ore_physical 8/91, gold 38/977"), (made.Step.Makes, made.Step.Count, made.Step.ToMail, Show(made.Step.Price)));
        Assert.Equal(("Item sword 1, Item sword 1", "gold 939, ore_physical 83"), (BoxSamples.Show(made.Received), Show(made.Received.Balances.Items)));
        foreach (var line in made.Received.Lines) Assert.Equal((1, 0, "sword"), ((await me.InfoAsync(line.Item!.Id)).Level, line.Item.Breaks, line.Item.Item));
        await me.AllIsWellAsync();
    }

    /// <summary>From every state every step is asked for first. What the preview says is what comes, a refusal just as well.</summary>
    [Fact]
    public async Task ThePreviewIsTheStep()
    {
        using var me = await NewAsync(_odd, [.. Rich.Select(line => (line.Item, 1_000L * line.Count))]);
        var counts = (Done: 0, Refused: 0);
        foreach (var server in new[] { _odd, servers.Kept })
        {
            using var phone = me.SecondPhone(server);
            var work = phone.Service<IEquipmentService>();
            for (var level = 1; level <= 4; level++)
                for (var to = 0; to <= 5; to++)
                    await Same(work, Enhance(await me.ItemAsync("sword", level, level % 3), to));
            for (var breaks = 0; breaks <= 5; breaks++)
            {
                for (var more = -1; more <= 5; more++)
                    if (more != 0) await Same(work, Break(await me.ItemAsync("wand", 2, breaks), more));
                for (var own = 0; own <= 4; own++)
                {
                    await Same(work, Break(await me.ItemAsync("axe", 1, breaks), 0, await me.ItemAsync("axe", 2, own)));
                    await Same(work, Break(await me.ItemAsync("axe", 1, breaks), 0, await me.ItemAsync("axe", 2, own), await me.ItemAsync("axe", 3), await me.ItemAsync("axe", 1, 1)));
                }
            }
            foreach (var recipe in new[] { "craft_sword", "craft_twig", "craft_axe", "craft_begun" })
                foreach (var count in new[] { 0, 1, 6, 7, 8 })
                    await Same(work, Craft(recipe, count));
        }
        // Every item into every slot of units with and without breaks, one after the other, so that the slots fill. And off again.
        await me.Phone.RunAsync(new() { UseItems = [.. (await me.Phone.BoxAsync()).Items.Select(item => item.Id)] });
        var items = new List<long> { 0 };
        foreach (var kind in new[] { "sword", "sword", "axe", "twig", "balm3", "balm4", "wand", "shield" }) items.Add(await me.ItemAsync(kind));
        foreach (var unit in new[] { await me.UnitAsync(), await me.UnitAsync("ua", 2), await me.UnitAsync("uw"), await me.UnitAsync("uw", 4) })
            foreach (var item in items)
                for (var slot = 0; slot <= 3; slot++)
                    foreach (var yes in new[] { false, true })
                        await Same(me.Work, Equip(unit, slot, item, yes));
        Assert.True(counts.Done > 100 && counts.Refused > 100, counts.ToString());
        await me.AllIsWellAsync();

        async Task Same(IEquipmentService work, IChangeRequest request)
        {
            var state = await me.StateAsync();
            var (seen, refused, shown) = await PreviewAsync(work, request);
            if (request is EquipRequest { TakeFromOther: false, ItemId: not 0, Slot: < 3 } wear) // the list of the unit says the same
                Assert.Equal(refused, (await me.UnitScreenAsync(wear.UnitId)).Choices.SingleOrDefault(choice => choice.Item.Item.Id == wear.ItemId) is { } choice ? choice.Slots[wear.Slot] : EquipmentErrorCodes.WrongType);
            Assert.Equal(state, await me.StateAsync()); // looking changes nothing
            request.GetType().GetProperty("Seen")!.SetValue(request, seen);
            if (refused is null)
            {
                counts.Done++;
                Assert.Equal(shown, await StepAsync(work, request));
                if (request is EquipRequest equip)
                    Assert.Equal(equip.ItemId, (await me.UnitScreenAsync(equip.UnitId)).Unit.Slots[equip.Slot].Item?.Item.Id ?? 0);
            }
            else
            {
                counts.Refused++;
                await me.RefusedAsync(refused, () => StepAsync(work, request));
            }
        }
    }

    /// <summary>Eight units and two phones on two servers want the same item at one moment, first a free one, then a worn one.</summary>
    [Fact]
    public async Task OneOwner()
    {
        using var me = await NewAsync(_odd);
        using var second = me.SecondPhone(servers.Twin);
        IEquipmentService[] phones = [me.Work, second.Service<IEquipmentService>()];
        var units = new List<long>();
        for (var i = 0; i < 8; i++) units.Add(await me.UnitAsync());
        var item = await me.ItemAsync();
        for (var round = 0; round < 4; round++)
        {
            var owner = (await me.InfoAsync(item)).WornBy;
            var requests = new List<EquipRequest>();
            foreach (var unit in units.Where(unit => unit != owner)) requests.Add(await me.SeeAsync(Equip(unit, 0, item, round > 0)));
            var answers = await Task.WhenAll(requests.Select((request, i) => AnswerAsync(() => StepAsync(phones[i % 2], request))));
            var won = Assert.Single(Enumerable.Range(0, requests.Count), i => answers[i] == "");
            Assert.All(answers.Where((_, i) => i != won), answer => Assert.Equal(Changed, answer));
            Assert.Equal((requests[won].UnitId, 0), ((await me.InfoAsync(item)).WornBy, (await me.InfoAsync(item)).Slot));
        }

        // Two items into one slot: the second does not throw the first off without having seen it.
        var last = await me.UnitAsync();
        var both = new[] { await me.SeeAsync(Equip(last, 0, await me.ItemAsync("axe"))), await me.SeeAsync(Equip(last, 0, await me.ItemAsync())) };
        var two = await Task.WhenAll(both.Select((request, i) => AnswerAsync(() => StepAsync(phones[i], request))));
        Assert.Equal(["", Changed], two.Order());
        Assert.Equal(1, (await me.Phone.BoxAsync()).Items.Count(worn => worn.WornBy == last));
        await me.AllIsWellAsync();
    }

    /// <summary>
    /// Every call eight times at one moment, from two phones on two servers. As one request (the app repeats it) all get the
    /// same answer. As eight requests (eight taps) one is done, the others learn that something changed. Both ways it costs once.
    /// </summary>
    [Fact]
    public async Task ChargesOnce()
    {
        foreach (var oneRequest in new[] { true, false })
        {
            using var me = await NewAsync(_odd, Rich);
            using var second = me.SecondPhone(servers.Twin);
            IEquipmentService[] phones = [me.Work, second.Service<IEquipmentService>()];
            var (sword, copy, unit) = (await me.ItemAsync(), await me.ItemAsync(), await me.UnitAsync());
            await Once(() => Enhance(sword, 3), async (work, r) => Text(await work.Enhance(r)));
            Assert.Equal((95, 100, 983), (await me.HasAsync("ore_physical"), await me.HasAsync("core"), await me.HasAsync("gold")));
            await Once(() => Break(sword, 1), async (work, r) => Text(await work.LimitBreakItem(r)));
            Assert.Equal(103, await me.HasAsync("odd_physical"));
            await Once(() => Break(sword, 0, copy), async (work, r) => Text(await work.LimitBreakItem(r)));
            Assert.Equal((3, 2), ((await me.InfoAsync(sword)).Level, (await me.InfoAsync(sword)).Breaks));
            await Once(() => Craft("craft_twig", 2), async (work, r) => Text(await work.Craft(r)));
            Assert.Equal((95, 2), (await me.HasAsync("dust"), (await me.Phone.BoxAsync()).Items.Count(item => item.Item == "twig")));
            await Once(() => Craft("craft_twig", 2), async (work, r) => Text(await work.Craft(r))); // and wanted once more
            Assert.Equal((89, 4), (await me.HasAsync("dust"), (await me.Phone.BoxAsync()).Items.Count(item => item.Item == "twig")));
            await Once(() => Equip(unit, 0, sword), async (work, r) => Text(await work.Equip(r)));
            await Once(() => Equip(unit, 0, 0), async (work, r) => Text(await work.Equip(r)));
            Assert.Equal((5, 0), ((await me.Phone.BoxAsync()).Items.Length, (await me.InfoAsync(sword)).WornBy));
            await me.AllIsWellAsync();

            async Task Once<TRequest>(Func<TRequest> make, Func<IEquipmentService, TRequest, Task<string>> call)
                where TRequest : IChangeRequest
            {
                var one = await me.SeeAsync(make());
                var requests = new List<TRequest>();
                for (var i = 0; i < 8; i++) requests.Add(oneRequest ? one : await me.SeeAsync(make()));
                var answers = await Task.WhenAll(requests.Select(async (request, i) =>
                {
                    try
                    {
                        return await call(phones[i % 2], request);
                    }
                    catch (RpcException e)
                    {
                        return e.Status.Detail;
                    }
                }));
                Assert.Equal(oneRequest ? 0 : 7, answers.Count(answer => answer == Changed));
                Assert.StartsWith("[", Assert.Single(answers.Distinct(), answer => answer != Changed));
            }
        }
    }

    /// <summary>The connection broke after paying, and much happened before the app could ask again.</summary>
    [Fact]
    public async Task TheFirstAnswerStillComesLater()
    {
        using var me = await NewAsync(_odd, Rich);
        var (sword, copy, unit) = (await me.ItemAsync(), await me.ItemAsync(), await me.UnitAsync());
        var enhance = await me.SeeAsync(Enhance(sword, 2));
        var enhanced = Text(await me.Work.Enhance(enhance));
        var limit = await me.SeeAsync(Break(sword, 0, copy));
        var broken = Text(await me.Work.LimitBreakItem(limit));
        var craft = await me.SeeAsync(Craft("craft_twig"));
        var crafted = Text(await me.Work.Craft(craft));
        var equip = await me.SeeAsync(Equip(unit, 0, sword));
        var equipped = Text(await me.Work.Equip(equip));
        await me.DoAsync(Equip(unit, 0, 0));
        await me.DoAsync(Enhance(sword, 3));
        await me.DoAsync(Craft("craft_twig"));

        var state = await me.StateAsync();
        Assert.Equal([enhanced, broken, crafted, equipped],
            [Text(await me.Work.Enhance(enhance)), Text(await me.Work.LimitBreakItem(limit)), Text(await me.Work.Craft(craft)), Text(await me.Work.Equip(equip))]);

        // The same id for something else is no way in, also not in another call.
        enhance.ToLevel = 4;
        craft.Count = 2;
        (limit.Copies, limit.Breaks) = ([], 1);
        equip.TakeFromOther = true;
        var other = await me.SeeAsync(Enhance(sword, 4));
        other.RequestId = craft.RequestId;
        foreach (var request in new IChangeRequest[] { enhance, craft, limit, equip, other })
            await me.RefusedAsync(ErrorCodes.RequestIdReused, () => StepAsync(me.Work, request), StatusCode.AlreadyExists);
        Assert.Equal(state, await me.StateAsync());
        await me.AllIsWellAsync();
    }

    /// <summary>Worn (also by a unit in a team) and locked copies stay, also among good ones. The item that grows may be both.</summary>
    [Fact]
    public async Task BlockedItems()
    {
        using var me = await NewAsync(_odd, Rich);
        var (sword, locked, worn, good, unit) = (await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.UnitAsync());
        await me.LockAsync(locked);
        await me.Phone.RunAsync(new() { Wear = [worn], WornBy = unit });
        await me.Phone.Service<IBoxService>().SaveTeam(new() { RequestId = Guid.NewGuid(), Number = 1, Units = [unit, 0, 0, 0] });
        foreach (var (item, code) in new[] { (locked, BoxErrorCodes.ItemLocked), (worn, BoxErrorCodes.ItemWorn) })
        {
            await me.RefusedAsync(code, Break(sword, 0, item));
            await me.RefusedAsync(code, Break(sword, 0, good, item));
        }
        // The preview says which one it is, and why.
        Assert.Equal([(worn, BoxErrorCodes.ItemWorn), (locked, BoxErrorCodes.ItemLocked)],
            (await me.Work.GetLimitBreakItemPreview(Break(sword, 0, worn, good, locked))).Blocked.Select(copy => (copy.ItemId, copy.Refused)));

        // Locked, or put on, while the player looked at it.
        var request = await me.SeeAsync(Break(sword, 0, good));
        await me.LockAsync(good);
        var now = (await me.TrailerAsync(Changed, request, () => StepAsync(me.Work, request))).Item!;
        Assert.Equal([(sword, null), (good, BoxErrorCodes.ItemLocked)], now.Copies.Append(new() { Item = now.Item }).Where(copy => copy.Item.Item.Id == good || copy.Item.Item.Id == sword)
            .OrderBy(copy => copy.Item.Item.Id).Select(copy => (copy.Item.Item.Id, copy.Refused)));
        await me.LockAsync(good, false);
        await me.Phone.RunAsync(new() { Wear = [good], WornBy = await me.UnitAsync() });
        await me.RefusedAsync(Changed, () => StepAsync(me.Work, request));

        await me.LockAsync(worn);
        Assert.Equal(2, (await me.DoAsync(Enhance(worn, 2))).Step.After.Item.Level);
        var broken = (await me.DoAsync(Break(worn, 0, sword))).Step.After.Item;
        Assert.Equal((1, true, unit), (broken.Breaks, broken.Locked, broken.WornBy));
        await me.AllIsWellAsync();
    }

    /// <summary>Whatever the step touches, once it is another thing than in the preview nothing is done and nothing is charged.</summary>
    [Fact]
    public async Task OnlyWhatThePlayerSaw()
    {
        using var me = await NewAsync(_odd, Rich);
        var (unit, other, third) = (await me.UnitAsync(), await me.UnitAsync("uw", 4), await me.UnitAsync());
        var (sword, copy, second, axe, wand) = (await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync("axe"), await me.ItemAsync("wand"));

        // The copy, not the item, has become worth something since. Or it is gone.
        await Old(() => me.DoAsync(Enhance(copy, 2)), Break(sword, 0, second, copy));
        var spare = await me.ItemAsync();
        await Old(() => me.Phone.RunAsync(new() { UseItems = [spare] }), Break(sword, 0, second, spare), Equip(unit, 0, spare));
        // The item itself, by a level, by a break, by where it is.
        await Old(() => me.DoAsync(Enhance(sword, 2)), Enhance(sword, 3), Break(sword, 1), Break(sword, 0, second), Equip(unit, 0, sword));
        await Old(() => me.DoAsync(Break(sword, 1)), Enhance(sword, 3), Break(sword, 2), Break(sword, 0, second), Equip(unit, 0, sword));
        // Free when it was seen, worn by another unit now: the yes of the player was for nobody.
        await Old(() => me.DoAsync(Equip(other, 0, sword)), Equip(unit, 0, sword, true), Equip(unit, 0, sword));
        // The slot was empty when it was seen, or held another item, or the same one with a level less.
        await Old(() => me.DoAsync(Equip(unit, 0, axe)), Equip(unit, 0, copy));
        await Old(() => me.DoAsync(Equip(unit, 0, copy)), Equip(unit, 0, 0), Equip(unit, 0, second));
        await Old(() => me.DoAsync(Enhance(copy, 3)), Equip(unit, 0, 0), Equip(unit, 0, second));
        // Another unit would lose it by now, or that one has something else on beside it.
        await Old(() => me.DoAsync(Equip(third, 0, sword, true)), Equip(unit, 0, sword, true));
        await me.DoAsync(Equip(other, 0, sword, true));
        await Old(() => me.DoAsync(Equip(other, 2, wand)), Equip(unit, 0, sword, true));
        // A unit got a break: its slots take other items than in the preview.
        await Old(() => me.Phone.RunAsync(new() { Grow = unit }), Equip(unit, 0, second), Equip(unit, 0, 0));
        await Old(() => me.Phone.RunAsync(new() { Grow = other }), Equip(unit, 0, sword, true));

        // The preview was for something else: every value of a request counts.
        await NotFor(Enhance(second, 2), Enhance(second, 3));
        await NotFor(Enhance(second, 2), Enhance(axe, 2));
        await NotFor(Break(second, 1), Break(second, 2));
        await NotFor(Break(second, 1), Break(second, 0, copy));
        await NotFor(Break(second, 0, sword), Break(second, 0, copy));
        await NotFor(Craft("craft_twig"), Craft("craft_twig", 2));
        await NotFor(Craft("craft_twig"), Craft("craft_sword"));
        await NotFor(Equip(third, 0, second), Equip(unit, 0, second));
        await NotFor(Equip(third, 0, second), Equip(third, 1, second));
        await NotFor(Equip(third, 0, second), Equip(third, 0, axe));
        await NotFor(Equip(third, 0, sword), Equip(third, 0, sword, true));

        // The preview came from a server with other prices, or is made up, or there was none.
        using var phone = me.SecondPhone(servers.Kept);
        foreach (var make in new Func<IChangeRequest>[] { () => Enhance(second, 2), () => Break(second, 1), () => Break(second, 0, axe), () => Craft("craft_twig"), () => Equip(third, 0, second), () => Equip(unit, 0, 0) })
        {
            var ofAnother = (await PreviewAsync(phone.Service<IEquipmentService>(), make())).Seen;
            foreach (var seen in new[] { ofAnother, "0123456789abcdef", "", null })
            {
                var request = make();
                request.GetType().GetProperty("Seen")!.SetValue(request, seen);
                await me.RefusedAsync(Changed, () => StepAsync(me.Work, request));
            }
        }

        // What does not matter does not disturb: more goods, another recipe, another item.
        IChangeRequest[] fine = [await me.SeeAsync(Craft("craft_twig")), await me.SeeAsync(Equip(third, 0, second)), await me.SeeAsync(Enhance(axe, 2))];
        await me.Phone.GiveAsync(Gift.Goods("dust", 1), Gift.Goods("gold", 1));
        await me.DoAsync(Craft("craft_sword"));
        await me.LockAsync(copy);
        foreach (var request in fine) await StepAsync(me.Work, request);
        await me.AllIsWellAsync();

        async Task Old(Func<Task> meanwhile, params IChangeRequest[] looks)
        {
            foreach (var request in looks) request.GetType().GetProperty("Seen")!.SetValue(request, (await PreviewAsync(me.Work, request)).Seen);
            await meanwhile();
            foreach (var request in looks)
            {
                var before = await me.StateAsync();
                await me.TrailerAsync(Changed, request, () => StepAsync(me.Work, request));
                Assert.Equal(before, await me.StateAsync());
            }
        }

        async Task NotFor(IChangeRequest seen, IChangeRequest sent)
        {
            sent.GetType().GetProperty("Seen")!.SetValue(sent, (await PreviewAsync(me.Work, seen)).Seen);
            await me.RefusedAsync(Changed, () => StepAsync(me.Work, sent));
        }
    }

    [Fact]
    public async Task RefusedChangesNothing()
    {
        using var me = await NewAsync(_odd, Rich);
        var (unit, other, two) = (await me.UnitAsync(), await me.UnitAsync(), await me.UnitAsync("uw", 4));
        var (sword, copy, axe, wand, balm4, spare) = (await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync("axe"), await me.ItemAsync("wand"), await me.ItemAsync("balm4"), await me.ItemAsync());
        var full = await me.ItemAsync("sword", 4, 4);
        await me.Phone.RunAsync(new() { Wear = [sword], WornBy = other });
        await me.Phone.RunAsync(new() { Wear = [full], WornBy = two });

        foreach (var slot in new[] { -1, 3, int.MaxValue, int.MinValue })
        {
            await me.RefusedAsync(EquipmentErrorCodes.UnknownSlot, Equip(unit, slot, copy));
            await me.RefusedAsync(EquipmentErrorCodes.UnknownSlot, Equip(other, slot, 0));
        }
        await me.RefusedAsync(EquipmentErrorCodes.SlotEmpty, Equip(other, 1, 0));
        await me.RefusedAsync(EquipmentErrorCodes.WrongType, Equip(unit, 0, wand));
        await me.RefusedAsync(EquipmentErrorCodes.TooManyStars, Equip(unit, 1, balm4));
        await me.RefusedAsync(EquipmentErrorCodes.WornByOther, Equip(unit, 0, sword));
        await me.RefusedAsync(EquipmentErrorCodes.AlreadyThere, Equip(other, 0, sword, true));
        await me.RefusedAsync(EquipmentErrorCodes.SameKindTwice, Equip(two, 1, copy));

        foreach (var level in new[] { 5, int.MaxValue }) await me.RefusedAsync(EquipmentErrorCodes.MaxLevel, Enhance(copy, level));
        await me.RefusedAsync(EquipmentErrorCodes.MaxLevel, Enhance(full, 4));
        foreach (var level in new[] { 1, 0, -1, int.MinValue }) await me.RefusedAsync(EquipmentErrorCodes.LevelReached, Enhance(copy, level));

        foreach (var breaks in new[] { 5, int.MaxValue }) await me.RefusedAsync(EquipmentErrorCodes.MaxBreaks, Break(copy, breaks));
        await me.RefusedAsync(EquipmentErrorCodes.MaxBreaks, Break(full, 1));
        await me.RefusedAsync(EquipmentErrorCodes.MaxBreaks, Break(full, 0, copy));
        foreach (var breaks in new[] { -1, int.MinValue }) await me.RefusedAsync(EquipmentErrorCodes.BadCount, Break(copy, breaks));
        await me.RefusedAsync(EquipmentErrorCodes.SameItem, Break(copy, 0, copy));
        await me.RefusedAsync(EquipmentErrorCodes.SameItem, Break(copy, 0, spare, spare));
        await me.RefusedAsync(EquipmentErrorCodes.OtherKind, Break(copy, 0, spare, axe));

        foreach (var count in new[] { 0, -1, 7, int.MaxValue, int.MinValue }) await me.RefusedAsync(EquipmentErrorCodes.BadCount, Craft("craft_twig", count));
        await me.RefusedAsync(EquipmentErrorCodes.ChapterNotWon, Craft("craft_axe"));
        // One that is still to come answers exactly as one that never was, whatever is sent with it.
        foreach (var recipe in new[] { "craft_secret", "craft_nothing", "", "CRAFT_TWIG", null! })
            foreach (var count in new[] { 1, 0, 99 })
                await Both(EquipmentErrorCodes.UnknownRecipe, StatusCode.FailedPrecondition, Craft(recipe, count));

        // Not there, not an item, or not of this player: everywhere the same. Zero as an item to wear means none.
        foreach (var id in new[] { me.TheirItem, unit, 0, -1, long.MaxValue })
        {
            await Both(ErrorCodes.NotFound, StatusCode.NotFound, Enhance(id, 2));
            await Both(ErrorCodes.NotFound, StatusCode.NotFound, Break(id, 1));
            await Both(ErrorCodes.NotFound, StatusCode.NotFound, Break(copy, 0, spare, id), Changed);
            if (id != 0) await Both(ErrorCodes.NotFound, StatusCode.NotFound, Equip(unit, 0, id, true), Changed);
            await me.RefusedAsync(ErrorCodes.NotFound, () => me.ItemScreenAsync(id), StatusCode.NotFound);
        }
        foreach (var id in new[] { me.TheirUnit, copy, 0, -1, long.MaxValue })
        {
            await Both(ErrorCodes.NotFound, StatusCode.NotFound, Equip(id, 0, copy));
            await Both(ErrorCodes.NotFound, StatusCode.NotFound, Equip(id, 0, 0));
            await me.RefusedAsync(ErrorCodes.NotFound, () => me.UnitScreenAsync(id), StatusCode.NotFound);
        }

        // Requests that no app of ours sends.
        foreach (var request in new[] { Break(copy, 0), Break(copy, 1, spare), Break(copy, 0, null!), Break(copy, 1, null!), Break(copy, 0, [.. Enumerable.Repeat(spare, 51)]) })
            await Both(ErrorCodes.BadRequest, StatusCode.InvalidArgument, request);
        await me.AllIsWellAsync();

        // The step too, though nobody could have a mark for it. After a second tap a copy is gone: then the player hears that something changed.
        async Task Both(string code, StatusCode status, IChangeRequest request, string? ofTheStep = null)
        {
            await me.RefusedAsync(code, () => PreviewAsync(me.Work, request), status);
            await me.RefusedAsync(ofTheStep ?? code, () => StepAsync(me.Work, request), ofTheStep is null ? status : StatusCode.FailedPrecondition);
        }
    }

    /// <summary>One too few of each thing in turn: the preview names it. With one more the same request goes through.</summary>
    [Fact]
    public async Task OneTooFew()
    {
        using var me = await NewAsync(_odd);
        var item = await me.ItemAsync("sword", 2);
        await Short(Enhance(item, 3), ("ore_physical", 5), ("core", 2), ("gold", 13));
        await Short(Break(item, 3), ("odd_physical", 6));
        await Short(Craft("craft_sword", 3), ("ore_physical", 12), ("gold", 57));
        await Short(Craft("craft_begun"), ("crystals", 10));
        Assert.DoesNotContain((await me.Phone.Service<IWalletService>().GetWallet()).Items, line => line.Count > 0);
        await me.AllIsWellAsync();

        async Task Short(IChangeRequest request, params (string Item, long Count)[] price)
        {
            await me.Phone.GiveAsync([.. price.Select(line => Gift.Goods(line.Item, line.Count - 1))]);
            foreach (var (name, count) in price)
            {
                var shown = await me.RefusedAsync(WalletErrorCodes.NotEnough, request);
                Assert.Contains($"""["{name}",{count},{count - 1},1]""", shown);
                var tooFew = price.SkipWhile(line => line.Item != name).Select(line => $"{line.Item} 1");
                Assert.Equal(string.Join(", ", tooFew), Show((await me.TrailerAsync(WalletErrorCodes.NotEnough, request, () => StepAsync(me.Work, request))).Missing));
                // Of another step than the player saw nobody says what is missing.
                var seen = (string)request.GetType().GetProperty("Seen")!.GetValue(request)!;
                await me.TrailerAsync(Changed, See("old"), () => StepAsync(me.Work, request));
                See(seen);
                await me.Phone.GiveAsync(Gift.Goods(name, 1));
            }
            await StepAsync(me.Work, request); // with the mark from before: more goods make it no other step

            IChangeRequest See(string mark)
            {
                request.GetType().GetProperty("Seen")!.SetValue(request, mark);
                return request;
            }
        }
    }

    /// <summary>One place is left for three: the preview says so, the others wait in the mail and come whole.</summary>
    [Fact]
    public async Task CraftedIntoAFullBox()
    {
        using var me = await NewAsync(_odd, ("dust", 40));
        await BoxSamples.FillAsync(_odd, me.Me, 0, 998);
        Assert.Equal((0, 1), ((await me.Work.GetCraftPreview(Craft("craft_twig", 2))).Step!.ToMail, (await me.Work.GetCraftPreview(Craft("craft_twig", 3))).Step!.ToMail));
        var old = await me.SeeAsync(Craft("craft_twig", 3));
        await BoxSamples.FillAsync(_odd, me.Me, 0, 1);
        await me.RefusedAsync(Changed, () => StepAsync(me.Work, old)); // two of them would go to the mail by now

        var made = await me.DoAsync(Craft("craft_twig", 3));
        Assert.Equal((2, "Item twig 1, ItemInMail twig 1, ItemInMail twig 1"), (made.Step.ToMail, BoxSamples.Show(made.Received)));
        Assert.Equal((31, 1_000), (await me.HasAsync("dust"), (await me.Phone.BoxAsync()).Items.Length));
        // The second tap finds that this recipe was used, also when nothing changed in the box.
        var again = await me.SeeAsync(Craft("craft_twig", 3));
        await me.DoAsync(Craft("craft_twig", 3));
        await me.RefusedAsync(Changed, () => StepAsync(me.Work, again));

        // Places that were bought count, and a box that is too full has none.
        await ExecuteAsync(_odd.Database, "UPDATE players SET item_places_bought = 2 WHERE id = @me", ("me", me.Me));
        Assert.Equal(2, (await me.DoAsync(Craft("craft_twig", 4))).Step.ToMail);
        await BoxSamples.FillAsync(_odd, me.Me, 0, 5);
        Assert.Equal(1, (await me.DoAsync(Craft("craft_twig"))).Step.ToMail);

        var mails = await me.Phone.MailAsync();
        Assert.Contains(mails, mail => mail.Id == made.Received.Lines[1].MailId && mail.Id == made.Received.Lines[2].MailId);
        Assert.All(mails, mail => Assert.Equal("Equipment.Craft", mail.Reason));
        await me.Phone.RunAsync(new() { UseItems = [.. (await me.Phone.BoxAsync()).Items.Where(item => item.Item == "eq_2").Take(20).Select(item => item.Id)] });
        Assert.Empty((await me.Phone.ClaimAsync([.. mails.Select(mail => mail.Id)])).Left);
        Assert.Equal(11, (await me.Phone.BoxAsync()).Items.Count(item => item.Item == "twig" && item.Level == 1));
        await me.AllIsWellAsync();
    }

    /// <summary>With items in the config but without its numbers: what needs none works, the rest is closed, and the log says why.</summary>
    [Fact]
    public async Task WhatTheConfigLacksIsClosed()
    {
        using var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, EquipmentContent.Config);
        string[] lines = [.. log.Lines.Where(line => line.StartsWith("Error Equipment: ", StringComparison.Ordinal))];
        Assert.Equal(2, lines.Length);
        Assert.Contains("enhancing is closed", lines[0]);
        Assert.Contains("crafting is closed", lines[1]);

        using var me = await NewAsync(server, Rich);
        var (sword, copy, unit) = (await me.ItemAsync(), await me.ItemAsync(), await me.UnitAsync());
        var look = await me.ItemScreenAsync(sword);
        Assert.Equal((1, 10), (look.MaxLevel, look.MaxBreaks));
        await me.RefusedAsync(EquipmentErrorCodes.Closed, Enhance(sword, 2));
        await me.RefusedAsync(WalletErrorCodes.NotEnough, Break(sword, 1)); // the stones are there, the player has none
        Assert.Empty((await me.Work.GetRecipes()).Recipes);
        await me.RefusedAsync(EquipmentErrorCodes.UnknownRecipe, () => StepAsync(me.Work, Craft("craft_twig")));
        Assert.Equal((1, 35_890), ((await me.DoAsync(Break(sword, 0, copy))).Step.After.Item.Breaks, (await me.ItemScreenAsync(sword)).Item.Numbers.CooldownMs)); // 3% off 37,000
        Assert.Equal(sword, (await me.DoAsync(Equip(unit, 0, sword))).Unit.Slots[0].Item!.Item.Id);

        // Nobody has won a chapter as long as nothing saves it.
        server.Services.GetRequiredService<EquipmentKnobs>().Terms = EquipmentContent.OddTerms;
        Assert.Equal(["craft_twig"], (await me.Work.GetRecipes()).Recipes.Where(recipe => recipe.Open).Select(recipe => recipe.Recipe));
    }

    /// <summary>
    /// What comes out of equipment.json, compared with the spec, ruling R42 and our own names, written down here once more. TestConfig
    /// leaves only level 1, so that items have the numbers their test wrote. Then the same through a step.
    /// </summary>
    [Fact]
    public async Task TheValuesOfTheConfig()
    {
        var terms = EquipmentTerms.From(Load(EquipmentContent.Config));
        Assert.Equal(JsonSerializer.Serialize(new EquipRules
        {
            SlotCount = 3,                      // spec 8
            SlotsFullAtBreaks = 5,              // R42
            SameKindTwice = false,              // R42
            Stars = [new(3, [new(1, 10_000, 10_000, [])]), new(4, [new(1, 10_000, 10_000, [])]), new(5, [new(1, 10_000, 10_000, [])])],
            MaxBreaks = 10,                     // spec 8
            CooldownPerBreakBp = 300,           // spec 8
            BreakStones = new Dictionary<EquipType, string>
            {
                [EquipType.Physical] = "stone_physical",
                [EquipType.Magic] = "stone_magic",
                [EquipType.Defense] = "stone_defense",
                [EquipType.Heal] = "stone_heal",
                [EquipType.Support] = "stone_support",
            },
            StonesPerBreak = 1,                 // spec 8: "with a stone of its type"
            CopyBreaksCount = false,            // R42
            Recipes = [],
            MostCraftedAtOnce = 1,
        }), JsonSerializer.Serialize(terms.Rules));
        Assert.Empty(terms.RecipeStarts);

        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), EquipmentContent.ConfigWithStones);
        using var me = await NewAsync(server, ("stone_physical", 11));
        var done = await me.DoAsync(Break(await me.ItemAsync(), 10));
        Assert.Equal((10, 25_900, "stone_physical 10/11"), (done.Step.After.Item.Breaks, done.Step.After.Numbers.CooldownMs, Show(done.Step.Price))); // 30% off 37,000
    }

    /// <summary>Rules that would show a wrong price, or one that nobody can pay, never go live. Nor is a price in the config passed over in silence.</summary>
    [Fact]
    public async Task WhatDoesNotFitStopsTheStart()
    {
        var database = await postgres.NewDatabaseAsync();
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, EquipmentContent.ConfigWithSteps));
        Assert.Contains("growth.json, sword_2: steps[0].from: is missing", refused.Message);

        var config = Load(EquipmentContent.Config);
        var good = EquipmentContent.OddTerms;
        const string FourStars = "items with 4 stars cannot be enhanced, the config has only level 1 for them";
        Assert.Equal([FourStars, "recipes that wait for a chapter are closed, nothing saves which chapters are won"], new EquipmentBook(good, config).Closed(noChapters: true));
        Assert.Equal([FourStars], new EquipmentBook(good, config).Closed(noChapters: false));
        Bad("nobody_has_it", good.Rules with { Recipes = [new("craft_twig", "twig", 0, [new(1, "nobody_has_it")])] });
        Bad("what_magic", good.Rules with { Recipes = [new("craft_twig", "twig", 0, [new(1, ByType: EquipSamples.Each("what"))])] });
        Bad("no_dust", good.Rules with { Stars = [.. good.Rules.Stars.Skip(1), new(3, [new(1, 1, 1, []), new(2, 1, 1, [new(1, "no_dust")])])] });
        Bad("odd_heal", good.Rules with { BreakStones = EquipSamples.Each("odd").ToDictionary(pair => pair.Key, pair => pair.Key == EquipType.Heal ? "odd_heall" : pair.Value) });
        Bad("1001", good.Rules with { MostCraftedAtOnce = 1_001 });
        Bad("number of slots", good.Rules with { SlotCount = 2 });
        Bad("craft_secret", good.Rules with { Recipes = [.. good.Rules.Recipes.Where(recipe => recipe.Id != "craft_secret")] });

        // The slots of an awakened unit are looked at too, not only those it begins with.
        var units = ConfigLoader.Parse(TestConfig.Shipped, "units");
        units["units"]![0]!["slots"]![0]!["maxAwakened"] = 6;
        var awakened = ConfigLoader.Load(TestConfig.Shipped.With("units", units.ToString()));
        Assert.Contains("the stars do not fit", Assert.Throws<ArgumentException>(() => new EquipmentBook(EquipmentTerms.From(awakened), awakened)).Message);

        void Bad(string problem, EquipRules rules) => Assert.Contains(problem, Assert.Throws<ArgumentException>(() => new EquipmentBook(good with { Rules = rules }, config)).Message);
    }

    /// <summary>From one slot of a unit into another of the same unit: nobody loses anything, so nobody has to be asked.</summary>
    [Fact]
    public async Task FromSlotToSlotOfOneUnit()
    {
        using var me = await NewAsync(_odd);
        var (unit, sword, axe) = (await me.UnitAsync("uw", 4), await me.ItemAsync(), await me.ItemAsync("axe"));
        await me.DoAsync(Equip(unit, 0, sword));
        await me.DoAsync(Equip(unit, 1, axe));
        var moved = await me.DoAsync(Equip(unit, 1, sword));
        Assert.Null(moved.TakenFrom);
        Assert.Equal([null, sword, null], moved.Unit.Slots.Select(slot => slot.Item?.Item.Id));
        Assert.Equal([(axe, 0, 0), (sword, unit, 1)], moved.Moved.Select(item => (item.Item.Id, item.Item.WornBy, item.Item.Slot)));
        await me.AllIsWellAsync();
    }

    /// <summary>Support reads these reasons. A name that is stored never changes.</summary>
    [Fact]
    public async Task TheReasonsThatAreWrittenDown()
    {
        using var me = await NewAsync(_odd, Rich);
        var (sword, copy) = (await me.ItemAsync(), await me.ItemAsync());
        await me.DoAsync(Enhance(sword, 2));
        await me.DoAsync(Break(sword, 1));
        await me.DoAsync(Break(sword, 0, copy));
        await me.DoAsync(Craft("craft_twig"));
        Assert.Equal("Equipment.Enhance gold -11, Equipment.Enhance ore_physical -3, Equipment.LimitBreakItem odd_physical -2, Equipment.Craft dust -3", await ScalarAsync<string>(_odd.Database,
            "SELECT string_agg(concat_ws(' ', reason, item, change), ', ' ORDER BY array_position(ARRAY['Equipment.Enhance', 'Equipment.LimitBreakItem', 'Equipment.Craft'], reason), item) FROM wallet_ledger WHERE player_id = @me AND change < 0",
            ("me", me.Me)));
        Assert.Equal("Equipment.Enhance changed sword, Equipment.LimitBreakItem changed sword, Equipment.LimitBreakItem used sword, Equipment.LimitBreakItem changed sword, Equipment.Craft given twig", await ScalarAsync<string>(_odd.Database,
            "SELECT string_agg(concat_ws(' ', reason, event, kind), ', ' ORDER BY id) FROM box_history WHERE player_id = @me AND reason LIKE 'Equipment.%'", ("me", me.Me)));
        await me.AllIsWellAsync();
    }

    /// <summary>During a deploy the preview comes from a server whose sword is a better one. The rules and prices are the same.</summary>
    [Fact]
    public async Task ABetterSwordIsAnotherSword()
    {
        using var me = await NewAsync(_odd, Rich);
        await using var next = await TestServer.StartAsync(_odd.Database, EquipmentContent.ConfigWithBetterSword, EquipmentContent.OddFromTheStart);
        next.Services.GetRequiredService<EquipmentKnobs>().ChaptersWon = 2;
        using var phone = me.SecondPhone(next);
        var work = phone.Service<IEquipmentService>();
        var (unit, bare, sword, copy, worn, axe) = (await me.UnitAsync(), await me.UnitAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync(), await me.ItemAsync("axe"));
        await me.DoAsync(Equip(unit, 0, worn));
        foreach (var request in new IChangeRequest[] { Enhance(sword, 2), Break(sword, 1), Break(sword, 0, copy), Craft("craft_sword"), Equip(bare, 0, sword), Equip(unit, 0, 0), Equip(unit, 0, axe), Equip(bare, 0, worn, true) })
        {
            request.GetType().GetProperty("Seen")!.SetValue(request, (await PreviewAsync(work, request)).Seen);
            await me.RefusedAsync(Changed, () => StepAsync(me.Work, request));
        }
        // What has nothing to do with a sword is the same on both.
        foreach (var request in new IChangeRequest[] { Enhance(await me.ItemAsync("twig"), 2), Craft("craft_twig"), Equip(bare, 0, axe) })
        {
            request.GetType().GetProperty("Seen")!.SetValue(request, (await PreviewAsync(work, request)).Seen);
            await StepAsync(me.Work, request);
        }
        await me.AllIsWellAsync();
    }

    /// <summary>All or none: with some of the stones the server does not start, and the others are named.</summary>
    [Fact]
    public async Task SomeStonesAreNotEnough()
    {
        var growth = ConfigLoader.Parse(TestConfig.Shipped, "growth");
        foreach (var row in growth["materials"]!.Where(row => (string?)row["id"] is "stone_defense" or "stone_support").ToArray()) row.Remove();
        var database = await postgres.NewDatabaseAsync();
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, TestConfig.With(("growth", growth.ToString()))));
        Assert.Contains("equipment.json, rules.breakStones: points at Defense \"stone_defense\"", refused.Message);
        Assert.Contains("equipment.json, rules.breakStones: points at Support \"stone_support\"", refused.Message);
        Assert.DoesNotContain("stone_magic", refused.Message);
    }

    /// <summary>What a real start writes into the log: about recipes that nobody can open, and nothing while the config has no items.</summary>
    [Fact]
    public async Task TheLogOfTheStart()
    {
        using var log = new LogCatcher();
        await using (await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, EquipmentContent.Config, EquipmentContent.OddFromTheStart)) { }
        Assert.Equal(["items with 4 stars cannot be enhanced, the config has only level 1 for them", "recipes that wait for a chapter are closed, nothing saves which chapters are won"],
            log.Lines.Where(line => line.StartsWith("Error Equipment: ", StringComparison.Ordinal)).Select(line => line["Error Equipment: ".Length..].TrimEnd()));
        // A game without a single item: there is nothing to miss.
        using var bare = new LogCatcher();
        await using (await TestServer.StartAsync(await postgres.NewDatabaseAsync(), bare, TestConfig.With(("equipment", """{ "equipment": [] }""")))) { }
        Assert.DoesNotContain(bare.Lines, line => line.Contains("Equipment: ", StringComparison.Ordinal));
    }

    /// <summary>Another phone gets goods while this one looks. All that a look shows is from one moment.</summary>
    [Fact]
    public async Task OneMomentForTheWholeLook()
    {
        await using var server = await TestServer.StartAsync(_odd.Database, EquipmentContent.Config, EquipmentContent.OddFromTheStart);
        var knobs = server.Services.GetRequiredService<EquipmentKnobs>();
        knobs.ChaptersWon = 2;
        using var me = await NewAsync(server, ("dust", 2));
        knobs.Meanwhile = () => me.Phone.GiveAsync(Gift.Goods("dust", 5));
        var shown = await me.Work.GetCraftPreview(Craft("craft_twig"));
        Assert.Equal((null, WalletErrorCodes.NotEnough, "dust 1", "dust 3/2 -1"), (knobs.Meanwhile, shown.Refused, Show(shown.Missing), Show(shown.Step!.Price)));
        Assert.Equal(7, await me.HasAsync("dust"));
        Assert.Null((await me.Work.GetCraftPreview(Craft("craft_twig"))).Refused);
    }

    /// <summary>To the moment: a tick before its start nobody hears of a recipe.</summary>
    [Fact]
    public void ARecipeBeforeItOpens()
    {
        var book = new EquipmentBook(EquipmentContent.OddTerms, Load(EquipmentContent.Config));
        var start = EquipmentContent.OddTerms.RecipeStarts["craft_secret"];
        foreach (var early in new[] { start.AddDays(-1), start.AddTicks(-1) })
        {
            Assert.Null(book.Recipe("craft_secret", early));
            Assert.Equal(4, book.Recipes(early).Count());
        }
        Assert.Equal("craft_secret", book.Recipe("craft_secret", start)!.Id);
        Assert.Equal(5, book.Recipes(start).Count());
    }

    /// <summary>The largest one, an item with fifty copies and real ids, stays below what every proxy and client lets through (8 kB as text).</summary>
    [Fact]
    public async Task ARefusalFitsIntoATrailer()
    {
        using var me = await NewAsync(_odd);
        var item = await me.ItemAsync();
        await me.Phone.GiveAsync(Gift.Item("sword", 60, new(3, 3)));
        await me.Phone.RunAsync(new() { Wear = [item], WornBy = await me.UnitAsync() });
        var refusal = await Assert.ThrowsAsync<RpcException>(async () => await me.Work.Enhance(Enhance(item, 2)));
        Assert.InRange(refusal.Trailers.Single(line => line.Key == EquipmentRefused.Trailer).ValueBytes.Length, 1_000, 6_000);
        Assert.Equal(50, EquipmentRefused.Of(refusal)!.Item!.Copies.Length);
    }

    /// <summary>Both kinds of crystals together may be more than can be counted. No screen may fail for that.</summary>
    [Fact]
    public async Task MoreCrystalsThanCanBeCounted()
    {
        using var me = await NewAsync(_odd, ("crystals", 27));
        await PaidCrystalsAsync(me, long.MaxValue - 5);
        Assert.Equal(long.MaxValue, (await me.RecipeAsync("craft_begun")).Price.Single().Have);
        Assert.Equal((17, long.MaxValue - 5), (await me.Work.Craft(await me.SeeAsync(Craft("craft_begun")))).Received.Balances is var left ? (left.CrystalsFree, left.CrystalsPaid) : default);
    }

    /// <summary>The slots of the unit are looked at no more often for a thousand items than for one of each sort.</summary>
    [Fact]
    public void AFullBoxIsNoMoreWork()
    {
        var book = new EquipmentBook(EquipmentContent.OddTerms, Load(EquipmentContent.Config));
        var (few, reads) = Choose(1);
        Assert.InRange(reads, 1, 2_000);
        var (many, more) = Choose(250);
        Assert.Equal(reads, more);
        Assert.Equal((5, 1_001), (few.Length, many.Length));
        const string Wrong = EquipmentErrorCodes.WrongType;
        foreach (var choice in many)
        {
            Assert.Equal((choice.Item.Item.Item, choice.Item.Item.WornBy) switch
            {
                ("sword", 1) => [EquipmentErrorCodes.AlreadyThere, EquipmentErrorCodes.TooManyStars, Wrong],
                ("sword", 0) => [null, EquipmentErrorCodes.TooManyStars, Wrong],
                ("twig", 0) => [null, null, Wrong],
                ("twig", _) => [EquipmentErrorCodes.WornByOther, EquipmentErrorCodes.WornByOther, Wrong],
                _ => [Wrong, Wrong, null],
            }, choice.Slots);
        }

        (WearChoice[] Choices, int Reads) Choose(int times)
        {
            var slots = new CountedSlots([new(EquipType.Physical, 5, 5), new(EquipType.Physical, 3, 5), new(EquipType.Magic, 5, 5)]);
            var items = new List<OwnedItem> { new(1, "sword", new(1, 0), Worn: new(1, 0)) };
            for (var i = 0; i < times; i++)
            {
                var id = 10 * (i + 1);
                items.AddRange([new(id, "sword", new(2, 1)), new(id + 1, "twig", new(1, 0)), new(id + 2, "twig", new(1, 0), Worn: new(id, 0)), new(id + 3, "wand", new(1, 0)), new(id + 4, "shield", new(1, 0))]);
            }
            var choices = book.Choices(new(1, slots, 0), items);
            return (choices, slots.Reads);
        }
    }

    /// <summary>Every reason of the rules has a code of its own, so that no new one is forgotten.</summary>
    [Fact]
    public void EveryRefusalHasItsOwnCode() =>
        Assert.Equal(Enum.GetValues<EquipRefusal>().Length, Enum.GetValues<EquipRefusal>().Select(EquipmentBook.CodeOf).Distinct().Count());

    private sealed class CountedSlots(UnitSlot[] slots) : IReadOnlyList<UnitSlot>
    {
        public int Reads { get; private set; }

        public int Count => slots.Length;

        public UnitSlot this[int index]
        {
            get
            {
                Reads++;
                return slots[index];
            }
        }

        public IEnumerator<UnitSlot> GetEnumerator()
        {
            for (var i = 0; i < slots.Length; i++) yield return this[i];
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static GameConfig Load((string Name, string Folder) config) => ConfigLoader.Load(ConfigFiles.FromFolder(config.Folder));

    private static Task PaidCrystalsAsync(Smith me, long count) => ExecuteAsync(me.Database,
        """
        INSERT INTO wallet (player_id, item, amount) VALUES (@me, 'crystals_paid', @count);
        INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id) VALUES (@me, 'crystals_paid', @count, @count, 'Test', gen_random_uuid())
        """, ("me", me.Me), ("count", count));

    /// <summary>Empty: it was done.</summary>
    private static async Task<string> AnswerAsync(Func<Task> step)
    {
        try
        {
            await step();
            return "";
        }
        catch (RpcException e)
        {
            return e.Status.Detail;
        }
    }
}
