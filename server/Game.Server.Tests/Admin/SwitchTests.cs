using System.Net;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Hosting;
using Game.Server.Shops;
using Game.Server.Switches;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Shops;
using Game.Server.Tests.Summon;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

public sealed partial class AdminTests
{
    private static (string, string)[] AdminOn => [("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0")];

    /// <summary>Maintenance, pressed on one server. The players are on another one.</summary>
    [Fact]
    public async Task Switches()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var founder = await TestServer.StartAsync(database, [BattleSamples.Content, .. AdminOn]);
        await using var game = await TestServer.StartAsync(database, BattleSamples.Content);
        using var browser = await founder.LoggedInAsync();
        using var wins = await game.NewFighterAsync();
        using var gives = await game.NewFighterAsync();
        using var begins = await game.NewFighterAsync();
        var first = wins.Start();
        var battle = await wins.StartAsync(first);
        var open = await gives.StartAsync();
        var played = BattleSamples.Play(battle);
        var player = game.Connect(begins.Player.Token);
        using var _ = player;
        Assert.Null((await player.Service<ISwitchesService>().GetSwitches()).Maintenance);
        var line = await founder.LogEndAsync();

        // Without a text nothing goes off.
        Assert.Equal(HttpStatusCode.Conflict, (await browser.SwitchOffAsync("all:", " ")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await browser.SwitchOffAsync("all:", new string('x', 301))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await browser.SwitchOffAsync("all:", "We are back soon", "0")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await browser.SwitchOffAsync("feature:Nothing", "We are back soon")).Status);
        await begins.StartAsync(begins.Start());
        await begins.GiveUpAsync((await begins.Battles.GetOpenBattle()).Battle!.Token);

        const string Text = "Back at 3 & <b>better</b>";
        Assert.Equal((HttpStatusCode.Redirect, "/Switches"), ((await browser.SwitchOffAsync("all:", Text, "45")) is var off ? off.Status : default, off.Location));
        Assert.Equal(HttpStatusCode.Conflict, (await browser.SwitchOffAsync("all:", "Another")).Status); // it stays as it is
        Assert.Contains("Back at 3 &amp; &lt;b&gt;better&lt;/b&gt;", (await browser.GetAsync("/Switches")).Text);

        // The app learns it before anybody taps, also right after a login.
        var again = await game.Connect().Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = (await game.NewPlayerAsync()).Secret });
        using (var phone = game.Connect(again.SessionToken))
        {
            var said = await phone.Service<ISwitchesService>().GetSwitches();
            Assert.Equal((SwitchKinds.All, "", Text), (said.Maintenance!.Kind, said.Maintenance.Name, said.Maintenance.Text));
            Assert.InRange(said.Maintenance.UntilMs!.Value - said.NowMs, 44 * 60_000, 46 * 60_000);
            Assert.Empty(said.Off);
        }

        // Nothing begins any more, and what has begun ends with all it is worth.
        var refused = begins.Start();
        var before = await StateAsync(database, begins.Id);
        await RefusedAsync(SwitchesErrorCodes.Maintenance, SwitchKinds.All, "", Text, () => begins.Battles.StartBattle(refused).ResponseAsync);
        await RefusedAsync(SwitchesErrorCodes.Maintenance, SwitchKinds.All, "", Text, () => player.Service<IDailyService>().Open(new() { RequestId = Guid.NewGuid() }).ResponseAsync);
        await RefusedAsync(SwitchesErrorCodes.Maintenance, SwitchKinds.All, "", Text, () => player.Test.AddRank(new() { RequestId = Guid.NewGuid(), Amount = 1 }).ResponseAsync); // a call that says nothing
        Assert.Equal(before, await StateAsync(database, begins.Id));
        Assert.Equal(battle.Token, (await wins.Battles.StartBattle(first)).Token); // a repeat gets its first answer
        Assert.Equal(BattleResult.Won, (await wins.FinishAsync(played)).Result);
        Assert.Equal("won", await wins.EndAsync(battle.Token));
        Assert.Equal(BattleSamples.Energy, await gives.GiveUpAsync(open.Token));

        // The page and its job go on.
        var gift = Guid.NewGuid();
        await browser.GiftAsync(gift, begins.Id.ToString(), (Gold, "5"));
        await founder.EndedAsync(gift);
        Assert.Equal((1L, 1L), await MailAsync(database, gift));

        // A server that starts later knows it too.
        await using (var later = await TestServer.StartAsync(database, BattleSamples.Content))
            await RefusedAsync(SwitchesErrorCodes.Maintenance, SwitchKinds.All, "", Text, () => begins.On(later).Battles.StartBattle(refused).ResponseAsync);

        var id = await ScalarAsync<long>(database, "SELECT id FROM switches");
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/Switches", "/Switches?handler=text", ("id", id.ToString()), ("text", "Later"))).Status);
        await RefusedAsync(SwitchesErrorCodes.Maintenance, SwitchKinds.All, "", "Later", () => begins.Battles.StartBattle(refused).ResponseAsync);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/Switches", "/Switches?handler=on", ("id", id.ToString()))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync("/Switches", "/Switches?handler=on", ("id", id.ToString()))).Status);
        Assert.Equal("st_rats", (await begins.Battles.StartBattle(refused)).Stage); // with the very id that was refused
        Assert.Null((await player.Service<ISwitchesService>().GetSwitches()).Maintenance);

        Assert.Equal(
            ["switch.off false no_text", "switch.off false no_text", "switch.off false bad_minutes", "switch.off false unknown_switch", "switch.off true", "switch.off false already_off",
                "gift.order true", "gift.send true", "gift.ended true", "switch.text true", "switch.on true", "switch.on false already_on"], await founder.LogAsync(line));
        Assert.Equal(3L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE switch_id = @id", ("id", id)));
        Assert.Contains("The whole game (maintenance)", (await browser.GetAsync("/Log")).Text);
        // How long it was off decides an end, so nobody writes that down anew.
        foreach (var sql in new[] { "DELETE FROM switches", "UPDATE switches SET on_at = off_at", "UPDATE switches SET text = 'x'" })
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(database, sql));
    }

    /// <summary>One thing off, and everything beside it works.</summary>
    [Fact]
    public async Task SwitchesForOneEventShopOrFeature()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, [ShopContents.Setting, ShopKnobs.Start(ShopContents.Normal), DailyServer.AnyTime, .. AdminOn]);
        server.Clock().Now = ShopSamples.Noon;
        using var browser = await server.LoggedInAsync();
        using var player = await server.PlayerAsync(("medal", 1_000), ("kaeda_token", 1_000), ("snowflake", 1_000));

        // Nothing that players have not seen yet is on the page, and nothing that is over.
        var page = (await browser.GetAsync("/Switches")).Text;
        Assert.Contains("value=\"event:kaeda_farm\"", page);
        Assert.Contains("value=\"shop:arena\"", page);
        Assert.DoesNotContain("ice_fest", page);
        Assert.Equal(HttpStatusCode.Conflict, (await browser.SwitchOffAsync("event:ice_fest", "x")).Status);

        var (medal, kaeda, snow) = (await player.RequestAsync("arena", "a_gold"), await player.RequestAsync("kaeda_shop", "k_soul"), await player.RequestAsync("snow_shop", "w_gold"));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SwitchOffAsync("shop:arena", "The arena shop is broken")).Status);
        await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Shop, "arena", "The arena shop is broken", () => player.BuyAsync(medal));
        await player.BuyAsync(await player.RequestAsync("snow_shop", "w_gold"));

        // The shop of an event goes with it.
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SwitchOffAsync("event:kaeda_farm", "Kaeda rests")).Status);
        await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Event, "kaeda_farm", "Kaeda rests", () => player.BuyAsync(kaeda));
        await player.BuyAsync(await player.RequestAsync("snow_shop", "w_gold"));
        Assert.Equal(["event kaeda_farm", "shop arena"], (await player.Phone.Service<ISwitchesService>().GetSwitches()).Off.Select(off => $"{off.Kind} {off.Name}").Order(StringComparer.Ordinal));

        // The feature: all shops, and nothing else.
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SwitchOffAsync("feature:Shops", "No shops today")).Status);
        await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Feature, "Shops", "No shops today", () => player.BuyAsync(snow));
        await player.Phone.Service<IDailyService>().Open(new() { RequestId = Guid.NewGuid() });

        // How much later its end must be (R52). It ended on 2027-01-19 at 04:00 for the players.
        await ExecuteAsync(database, "ALTER TABLE switches DISABLE TRIGGER written_once; UPDATE switches SET off_at = off_at - interval '30 hours 10 minutes'; ALTER TABLE switches ENABLE ALWAYS TRIGGER written_once");
        page = (await browser.GetAsync("/Switches")).Text;
        Assert.Contains("The event &quot;kaeda_farm&quot; was off for 1 day 6 hours 1", page);
        Assert.Contains("Move it to 2027-01-20 10:1", page);
        Assert.Contains("The live config says 2027-01-19 04:00:00 UTC", page);
        ShopContents.GoLive(server, ShopContents.With(ShopContents.KaedaPlan with { End = ShopContents.KaedaPlan.End.AddDays(2) }));
        Assert.Contains("Done: the live config has moved it far enough", (await browser.GetAsync("/Switches")).Text);
    }

    [Fact]
    public async Task SwitchesForOneBanner()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, [SummonContent.Setting(SummonContent.AsItIs), .. AdminOn]);
        SummonContent.OpenAll(server);
        using var browser = await server.LoggedInAsync();
        var (player, phone) = await server.PlayerAsync(1_000);
        using var _ = phone;
        var (limited, standard) = (await phone.RequestAsync("lim_a"), await phone.RequestAsync("std_a"));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SwitchOffAsync("banner:lim_a", "Wrong picture")).Status);
        var before = await SummonContent.EverythingAsync(server, player.Id);
        await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Banner, "lim_a", "Wrong picture", () => phone.PullAsync(limited));
        await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Banner, "lim_a", "Wrong picture", () => phone.ChooseAsync("lim_a", "ub"));
        Assert.Equal(before, await SummonContent.EverythingAsync(server, player.Id));
        await phone.PullAsync(standard);
        // A name that no banner can have is no fault of the server.
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.ChooseAsync("a\0b", "ub"));
    }

    /// <summary>The stage of an event cannot be begun while the event is off. The story can.</summary>
    [Fact]
    public async Task SwitchesForTheStageOfAnEvent()
    {
        var database = await postgres.NewDatabaseAsync();
        var now = DateTimeOffset.UtcNow;
        var content = new ShopContent
        {
            Rules = new(9, new Dictionary<string, long>()),
            EventRules = new(TimeSpan.FromDays(2), "gold", UnitLevels: 1, UnitBosses: 0, UnitCopies: 1),
            Events = [new("rats", EventTemplate.Unit, now.AddDays(-1), now.AddDays(5), "rat_shop", "ma_tooth", 3, [new("st_more", 2)], Unit: "u_four")],
            Shops = [new("rat_shop", [new("r_copy", [new("u_four", 1)], [new("ma_tooth", 1)], new(1, StockPer.Event))])],
            Stages = [new("st_rats", BattleSamples.Energy, 5), new("st_more", 9, 500, EventOnly: true), new("st_giant", 11, 5)],
            UnitLuck = 1,
        };
        await using var server = await TestServer.StartAsync(database, [BattleSamples.Content, ShopKnobs.Start(content), .. AdminOn]);
        using var browser = await server.LoggedInAsync();
        using var fighter = await server.NewFighterAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SwitchOffAsync("event:rats", "The rats are asleep")).Status);
        await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Event, "rats", "The rats are asleep", () => fighter.StartAsync("st_more"));
        await fighter.GiveUpAsync((await fighter.StartAsync()).Token);
    }

    /// <summary>Nothing is guessed: the change fails as something that passes, and what has begun still ends.</summary>
    [Fact]
    public async Task SwitchesThatCannotBeReadCloseNothingForGood()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();
        var open = await fighter.StartAsync();
        await ExecuteAsync(database, "ALTER TABLE switches RENAME TO gone");
        Assert.Equal(BattleSamples.Energy, await fighter.GiveUpAsync(open.Token));
        var request = fighter.Start();
        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => fighter.Battles.StartBattle(request).ResponseAsync);
        await ExecuteAsync(database, "ALTER TABLE gone RENAME TO switches");
        Assert.Equal("st_rats", (await fighter.Battles.StartBattle(request)).Stage);
    }

    /// <summary>By hand: off for 3 hours, then for 5, the end moved in between or not.</summary>
    [Fact]
    public void HowMuchLaterAnEndMustBe()
    {
        var board = _server.Services.CreateScope().ServiceProvider.GetRequiredService<SwitchBoard>();
        var end = new DateTimeOffset(2027, 1, 19, 4, 0, 0, TimeSpan.Zero);
        var key = new SwitchKey(SwitchKinds.Banner, "no_such_banner");
        OffTime At(int day, DateTimeOffset? shown, int? hours) => new(1, key, "x", null, shown, end.AddDays(-day), hours is { } h ? end.AddDays(-day).AddHours(h) : null);

        var one = Assert.Single(board.EndsToMove([At(9, end, 3)], end));
        Assert.Equal((TimeSpan.FromHours(3), end.AddHours(3), (DateTimeOffset?)null, false), (one.Off, one.Needed, one.Live, one.Done));
        Assert.Equal(end.AddHours(8), Assert.Single(board.EndsToMove([At(9, end, 3), At(4, end, 5)], end)).Needed); // not moved: both are owed
        Assert.Equal(end.AddHours(8), Assert.Single(board.EndsToMove([At(9, end, 3), At(4, end.AddHours(3), 5)], end)).Needed); // moved as asked
        Assert.Equal(end.AddDays(2).AddHours(5), Assert.Single(board.EndsToMove([At(9, end, 3), At(4, end.AddDays(2), 5)], end)).Needed); // moved further, and seen
        Assert.Equal(end.AddHours(24), Assert.Single(board.EndsToMove([At(1, end, null)], end)).Needed); // still off
        Assert.Empty(board.EndsToMove([At(9, null, 3)], end)); // it had no end
    }

    /// <summary>A refusal in the one form: the code, and beside it what is off and the text for the player.</summary>
    private static async Task RefusedAsync(string code, string kind, string name, string text, Func<Task> call)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(call);
        Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        var says = SwitchedOff.Of(refusal)!;
        Assert.Equal((kind, name, text), (says.Kind, says.Name, says.Text));
    }

    private static Task<string> StateAsync(string database, Guid player) => ScalarAsync<string>(database,
        """
        SELECT concat_ws(' | ', (SELECT string_agg(item || ' ' || amount, ',' ORDER BY item) FROM wallet WHERE player_id = @me), (SELECT p::text FROM players p WHERE id = @me),
            (SELECT count(*) FROM battles WHERE player_id = @me), (SELECT count(*) FROM requests WHERE player_id = @me))
        """, ("me", player));
}
