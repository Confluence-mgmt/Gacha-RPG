using Game.Contracts;
using Game.Server.Box;
using Grpc.Core;
using static Game.Server.Tests.Box.BoxSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Box;

[Collection(ServerTests.Name)]
public sealed class MailTests(BoxServer box) : IClassFixture<BoxServer>
{
    private readonly TestServer _server = box.Server;

    [Fact]
    public async Task ClaimOnce()
    {
        var player = await _server.NewPlayerAsync();
        TestClient[] phones = [_server.Connect(player.Token), _server.Connect(player.Token)];
        var first = await SendAsync(phones[0], Gift.Goods("gold", 5), Gift.Unit("u4", 1), Gift.Item("eq_1", 2));
        var second = await SendAsync(phones[0], Gift.Goods("gold", 7), Gift.Unit("u5", 2));

        // Each phone asks for one, the other, or both in the other order, all at one moment.
        var replies = await Task.WhenAll(Enumerable.Range(0, 24).Select(i =>
            phones[i % 2].ClaimAsync((i % 4) switch { 0 => [first], 1 => [second], 2 => [first, second], _ => [second, first] })));

        Assert.Equal(1, replies.Count(r => r.Received.Lines.Any(l => l.Id == "u4")));
        Assert.Equal(1, replies.Count(r => r.Received.Lines.Any(l => l.Id == "u5")));
        Assert.All(replies.SelectMany(r => r.Left), left => Assert.Equal(BoxErrorCodes.MailClaimed, left.Why));
        Assert.Equal((12 * 1) + 24 - 2, replies.Sum(r => r.Left.Length));
        var state = await phones[0].BoxAsync();
        Assert.Equal((2, 2, 0), (state.Units.Length, state.Items.Length, state.MailWaiting));
        Assert.Equal(12, (await phones[0].Service<IWalletService>().GetWallet()).Items.Single().Count);

        // It leaves a trace: which request claimed it, and what came out of it.
        Assert.Equal(2, await ScalarAsync<long>(_server.Database,
            """
            SELECT count(*) FROM mail m JOIN requests r ON (r.player_id, r.request_id) = (m.player_id, m.claimed_request)
            WHERE m.player_id = @me AND r.call = 'Box.ClaimMail' AND m.reason = 'Test.Run' AND m.claimed_at IS NOT NULL
            """, ("me", player.Id)));
        Assert.Equal("eq_1 eq_1 u4", await ScalarAsync<string>(_server.Database,
            "SELECT string_agg(kind, ' ' ORDER BY kind) FROM box_history WHERE mail_id = @mail AND event = 'given'", ("mail", first)));
        Assert.Equal(0, await WrongAsync(_server));
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task ARepeatedClaimGetsTheFirstAnswer()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var request = new ClaimMailRequest { RequestId = Guid.NewGuid(), MailIds = [await SendAsync(phone, Gift.Unit("u4", 1))] };
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ => await phone.Service<IBoxService>().ClaimMail(request)));
        Assert.All(answers, answer => Assert.Equivalent(answers[0], answer, strict: true));
        Assert.Equal("Unit u4 1", Show(answers[0].Received));
        Assert.Single((await phone.BoxAsync()).Units);
    }

    [Fact]
    public async Task StaysWhenFull()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var three = await SendAsync(phone, Gift.Goods("gold", 5), Gift.Unit("u4", 1), Gift.Unit("u5", 1), Gift.Unit("ua", 1));
        var two = await SendAsync(phone, Gift.Unit("u4", 1), Gift.Unit("u5", 1));
        var item = await SendAsync(phone, Gift.Item("eq_1"));
        var gold = await SendAsync(phone, Gift.Goods("gold", 1));
        await FillAsync(_server, player.Id, units: 998, items: 1000);

        // Whole or not at all: no gold out of the one that stays. The one behind it still fits.
        var reply = await phone.ClaimAsync(three, two, item, gold);
        Assert.Equal([(three, BoxErrorCodes.Full), (item, BoxErrorCodes.Full)], reply.Left.Select(l => (l.MailId, l.Why)));
        Assert.Equal("Unit u4 1, Unit u5 1, Goods gold 1", Show(reply.Received));
        Assert.Equal(1, reply.Received.Balances.Items.Single().Count);
        Assert.Equal([item, three], (await phone.MailAsync()).Select(m => m.Id));

        // With room it comes, with a new request id.
        await ExecuteAsync(_server.Database, "DELETE FROM units WHERE player_id = @me AND unit = 'u4b'", ("me", player.Id));
        Assert.Equal("Goods gold 5, Unit u4 1, Unit u5 1, Unit ua 1", Show((await phone.ClaimAsync(three)).Received));
    }

    /// <summary>A unit that waited in the mail is judged when it is claimed, not when it was sent.</summary>
    [Fact]
    public async Task AWaitingDuplicateBecomesTokens()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var mail = await SendAsync(phone, Gift.Unit("u4", 1), Gift.Unit("u4", 1));
        var unit = (await phone.GiveAsync(Gift.Unit("u4", 1))).Lines[0].Unit!.Id;
        for (var i = 0; i < 5; i++) await phone.RunAsync(new() { Grow = unit });
        await FillAsync(_server, player.Id, units: 999);
        Assert.Equal("UnitAsTokens u4 1, UnitAsTokens u4 1", Show((await phone.ClaimAsync(mail)).Received));
        Assert.Equal(2, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM box_history WHERE event = 'tokens' AND mail_id = @mail", ("mail", mail)));
    }

    /// <summary>A balance that is as high as can be. The mails that still can be paid are, in the order they are named.</summary>
    [Theory]
    [InlineData("gold", "gold")]
    [InlineData("crystals", "crystals_free")]
    [InlineData("dupe_token", "dupe_token")]
    public async Task WhatCannotBePaidHoldsNobodyBack(string item, string row)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var unit = (await phone.GiveAsync(Gift.Unit("u4", 1))).Lines[0].Unit!.Id;
        for (var i = 0; i < 5; i++) await phone.RunAsync(new() { Grow = unit });
        var one = item == "dupe_token" ? Gift.Unit("u4", 1) : Gift.Goods(item, 1);
        long[] mail = [await SendAsync(phone, one), await SendAsync(phone, Gift.Item("eq_1"), one, one), await SendAsync(phone, one), await SendAsync(phone, one), await SendAsync(phone, Gift.Goods("ma_1", 1))];
        await ExecuteAsync(_server.Database, "INSERT INTO wallet (player_id, item, amount) VALUES (@me, @row, @most)", ("me", player.Id), ("row", row), ("most", long.MaxValue - 2));

        var reply = await phone.ClaimAsync(mail);
        Assert.Equal([(mail[1], BoxErrorCodes.Full), (mail[3], BoxErrorCodes.Full)], reply.Left.Select(l => (l.MailId, l.Why)));
        Assert.Equal(3, reply.Received.Lines.Length);
        Assert.Equal(long.MaxValue, await ScalarAsync<long>(_server.Database, "SELECT amount FROM wallet WHERE player_id = @me AND item = @row", ("me", player.Id), ("row", row)));
        Assert.Empty((await phone.BoxAsync()).Items);
    }

    [Theory]
    [InlineData("""{ "kind": "goods" }""")]
    [InlineData("[]")]
    [InlineData("[null]")]
    [InlineData("""[{ "kind": "goods" }]""")]
    [InlineData("""[{ "kind": "goods", "id": null, "count": 1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "goods", "id": "golb", "count": 1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "goods", "id": "crystals_paid", "count": 1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "goods", "id": "gold", "count": -1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "goods", "id": "gold", "count": 9223372036854775807, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "goods", "id": "gold", "count": 1e999, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": 1, "id": "u4", "count": 1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "unit", "id": "gone", "count": 1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "unit", "id": "u4", "count": 2, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "unit", "id": "u4", "count": 1, "luck": -1, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "item", "id": "eq_1", "count": 1, "luck": 0, "level": 0, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "item", "id": "eq_1", "count": 1001, "luck": 0, "level": 1, "breaks": 0 }]""")]
    [InlineData("""[{ "kind": "item", "id": "eq_1", "count": 2147483647, "luck": 0, "level": 1, "breaks": 0 }]""")]
    [InlineData("huge")]
    public async Task BrokenMailStaysAndHarmsNothing(string contents)
    {
        if (contents == "huge") contents = $"[{string.Join(",", Enumerable.Repeat("""{ "kind": "goods", "id": "gold", "count": 1, "luck": 0, "level": 0, "breaks": 0 }""", 100_000))}]";
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var good = await SendAsync(phone, Gift.Goods("gold", 3));
        var broken = await ScalarAsync<long>(_server.Database,
            "INSERT INTO mail (player_id, id, contents, reason, request_id) VALUES (@me, nextval('box_id'), @contents::jsonb, 'Hand', gen_random_uuid()) RETURNING id",
            ("me", player.Id), ("contents", contents));

        var shown = await phone.MailAsync();
        Assert.Equal([(broken, 0), (good, 1)], shown.Select(m => (m.Id, m.Things.Length)));
        var reply = await phone.ClaimAsync(broken, good);
        Assert.Equal((broken, BoxErrorCodes.MailBroken), (reply.Left.Single().MailId, reply.Left.Single().Why));
        Assert.Equal("Goods gold 3", Show(reply.Received));
        Assert.Equal(1, (await phone.BoxAsync()).MailWaiting);
    }

    [Fact]
    public async Task PageByPage()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        await phone.RunAsync(new() { Mail = MailContents.Write([Gift.Item("eq_1", 1000)]) }); // 50 mails
        var one = await SendAsync(phone, Gift.Goods("gold", 1));
        var service = phone.Service<IBoxService>();
        var newest = await service.GetMail(new());
        Assert.Equal((one, 50, true), (newest.Mail[0].Id, newest.Mail.Length, newest.More));
        var rest = await service.GetMail(new() { Before = newest.Mail[^1].Id });
        Assert.Equal((1, false), (rest.Mail.Length, rest.More));
        Assert.Equal(51, newest.Mail.Concat(rest.Mail).Select(m => m.Id).Distinct().Count());
        // All that one call can name fits into one answer.
        Assert.Equal(1000, (await phone.ClaimAsync([rest.Mail[0].Id, .. newest.Mail.Skip(1).Select(m => m.Id)])).Received.Lines.Length);
    }

    [Fact]
    public async Task NonsenseIsRefused()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var mail = await SendAsync(phone, Gift.Goods("gold", 1));
        foreach (var ids in new long[]?[] { null, [], [mail, mail], [.. Enumerable.Range(1, 51)] })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => phone.ClaimAsync(ids!));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await phone.Service<IBoxService>().GetMail(null!));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await phone.Service<IBoxService>().GetMail(new() { Before = -1 }));
        // One that is not there: nothing of the others is claimed.
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.ClaimAsync(mail, long.MaxValue));
        Assert.Equal(1, (await phone.BoxAsync()).MailWaiting);
    }

    private static async Task<long> SendAsync(TestClient phone, params Gift[] gifts)
    {
        var sent = await phone.RunAsync(new() { Mail = MailContents.Write(gifts) });
        Assert.All(sent.Lines, line => Assert.True(line.As is ReceivedAs.GoodsInMail or ReceivedAs.UnitInMail or ReceivedAs.ItemInMail));
        return sent.Lines.Select(line => line.MailId).Distinct().Single();
    }
}
