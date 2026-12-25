using Game.Contracts;
using Game.Server.Privacy;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Social;

/// <summary>30 for each new person, 70 at most, 11 hours to ask somebody after a battle, and three people are shown.</summary>
[Collection(ServerTests.Name)]
public sealed class FirstBattleTests(FriendServer server) : IClassFixture<FriendServer>
{
    [Fact]
    public async Task OnceForEachPersonAndNeverMoreThanTheMost()
    {
        var players = await server.PlayersAsync(6);
        var ann = players[0];
        var first = await ann.FightAsync(players[1]);
        Assert.Equal(("ma_1 30", 30), (Gives(first), Have(first)));
        // Unfriended and with a new code it is still the same person.
        await ann.BefriendAsync(players[1]);
        await ann.UnfriendAsync((await ann.LookAsync()).Friends.Single().Id);
        await players[1].Friends.ChangeFriendCode(new() { RequestId = Guid.NewGuid(), SeenCode = players[1].Code });
        await server.LaterAsync(TimeSpan.FromHours(12), ann);
        var again = await ann.FightAsync(players[1]);
        Assert.Equal(("", (Balances?)null, 1), (Gives(again), again.Balances, again.People.Length));

        // Two new ones, and only 10 more than one are left.
        var last = await ann.FightAsync(players[1], players[2], players[3]);
        Assert.Equal(("ma_1 40", 70), (Gives(last), Have(last)));
        Assert.Equal(3, last.People.Length);
        Assert.Equal("", Gives(await ann.FightAsync(players[4], players[5])));
        Assert.Equal(70, await LedgerAsync(ann));
        Assert.Equal(2, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM wallet_ledger WHERE player_id = @me AND reason = 'Social.FirstBattle'", ("me", ann.Id)));
        // Each player's own side: nobody else got anything.
        foreach (var other in players[1..]) Assert.Equal(0, await LedgerAsync(other));
        Assert.Equal(30, Have(await players[1].FightAsync(ann)));
    }

    [Fact]
    public async Task ManyBattlesAtOncePayOnce()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        var infos = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            (i % 2 == 0 ? ann.Phone : ann.SecondPhone).Service<ITestBattleService>().End(new() { Others = [bob.Id, bob.Id] }).ResponseAsync));
        Assert.Equal(1, infos.Count(info => info.Gives.Length == 1));
        Assert.Equal(30, await LedgerAsync(ann));

        var same = new EndBattleRequest { Others = [(await server.PlayerAsync()).Id] };
        var answers = new[] { await ann.Phone.Service<ITestBattleService>().End(same), await ann.SecondPhone.Service<ITestBattleService>().End(same) };
        Assert.Equivalent(answers[0], answers[1], strict: true);
        Assert.Equal((60, 60), (Have(answers[1]), await LedgerAsync(ann)));
    }

    [Fact]
    public async Task ABattleThatFailsLeavesNothing()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        var before = await server.RowsAsync(ann, bob);
        foreach (var wrong in new EndBattleRequest[] { new() { Others = [bob.Id], FailsAtTheEnd = true }, new() { Others = [ann.Id] }, new() { Others = [bob.Id, Guid.NewGuid()] } })
            await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () => await ann.Phone.Service<ITestBattleService>().End(wrong));
        Assert.Equal(before, await server.RowsAsync(ann, bob));
        Assert.Empty((await ann.FightAsync()).People);
        Assert.Equal(30, Have(await ann.FightAsync(bob)));
    }

    /// <summary>For whoever has no friends a battle leaves nothing. The first one after that still pays.</summary>
    [Fact]
    public async Task AChildGetsAndLeavesNothing()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        ann.Is(AgeBand.Child);
        var info = await ann.FightAsync(bob);
        Assert.Equal((0, (Balances?)null, 0), (info.Gives.Length, info.Balances, info.People.Length));
        Assert.Equal(0, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM friend_met WHERE player_id = @me", ("me", ann.Id)));
        ann.Is(AgeBand.Adult);
        Assert.Equal(30, Have(await ann.FightAsync(bob)));
    }

    [Fact]
    public async Task TheListIsShortAndRunsOut()
    {
        var players = await server.PlayersAsync(6);
        var ann = players[0];
        var gone = await ann.MetAsync(players[1]);
        await ann.FightAsync(players[2]);
        await ann.FightAsync(players[3]);
        var unpaid = await ann.MetAsync(players[4]);
        Assert.Equal([players[4].Tag, players[3].Tag, players[2].Tag], (await ann.LookAsync()).Met.Select(met => met.Tag));

        await server.LaterAsync(TimeSpan.FromHours(10.9), ann);
        Assert.Equal(3, (await ann.LookAsync()).Met.Length);
        await server.LaterAsync(TimeSpan.FromHours(0.1), ann);
        Assert.Empty((await ann.LookAsync()).Met);
        foreach (var call in new Func<Task>[] { () => ann.AskMetAsync(gone), () => ann.BlockAsync(gone), () => ann.AskMetAsync(unpaid) }) await FriendPlayer.RefusedAsync(ErrorCodes.NotFound, call);
        // The three who were paid for stay in the books, the fourth does not.
        await ann.FightAsync(players[5]);
        Assert.Equal((3, 4), (await CountAsync("AND paid"), await CountAsync("")));

        Task<long> CountAsync(string more) => ScalarAsync<long>(server.Database, $"SELECT count(*) FROM friend_met WHERE player_id = @me {more}", ("me", ann.Id));
    }

    private static string Gives(FirstBattleInfo info) => string.Join(", ", info.Gives.Select(gives => $"{gives.Item} {gives.Count}"));

    private static long Have(FirstBattleInfo info) => info.Balances!.Items.Single(item => item.Item == "ma_1").Count;

    private async Task<long> LedgerAsync(FriendPlayer player) =>
        (long)await ScalarAsync<decimal>(server.Database, "SELECT coalesce(sum(change), 0) FROM wallet_ledger WHERE player_id = @me AND item = 'ma_1'", ("me", player.Id));
}
