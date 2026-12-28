using Game.Contracts;
using Game.RoomScreens;
using Game.Server.Tests.Matching;
using Game.Server.Tests.Rooms;

namespace Game.Client.ServerTests;

/// <summary>What FakeStrangers only claims: the search of the app against the real line.</summary>
public sealed partial class RealRoomTests
{
    /// <summary>Two who do not know each other look for the same fight, are put together and sit in one room. A third goes before that, and pays nothing.</summary>
    [Fact]
    public async Task StrangersMeetThroughTheSearch()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var players = new[] { await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false) };
        await OneThread.RunAsync(async () =>
        {
            var apps = new List<App>();
            foreach (var player in players) apps.Add(await App.StartAsync(server, player));
            var searches = apps.Select((app, i) => new StrangerSearch(app.Connection, "r_rats", players[i].Units, ["eu"])).ToArray();
            await UntilAsync(searches, () => searches.All(one => one.State == SearchState.Waiting), "all wait");
            await searches[2].StopAsync();
            Assert.Equal(2, server.Line().WaitingCount);

            // Two are too few for a full group, so they are asked, and say yes: they start together, and the rest is borrowed or their own.
            await server.LookAsync();
            await server.LookAsync(20_000);
            await UntilAsync(searches, () => searches[..2].All(one => one.Offered), "the offer");
            foreach (var one in searches[..2])
            {
                await one.AnswerAsync(true);
                Assert.True(one.Fills);
            }
            await server.LookAsync(1_000);
            await UntilAsync(searches, () => searches[..2].All(one => one.State == SearchState.Found), "the group");
            Assert.All(searches[..2], one => Assert.Equal(2, one.Found!.Players));

            foreach (var app in apps[..2]) Assert.True(await app.Session.OpenAsync());
            await apps[0].UntilAsync(() => apps[0].Session.Room != null && apps[1].Session.Room != null, "the room", apps[1]);
            Assert.Equal((RoomKind.Public, true, apps[0].Session.Room!.Code), (apps[1].Session.Room!.Kind, apps[1].Session.Room!.Gathers, apps[1].Session.Room!.Code));
            await apps[0].UntilAsync(() => apps[0].Session.Reward != null && apps[1].Session.Reward != null, "the end", apps[1], playing: true);
            Assert.Equal(2, apps[0].Session.Reward!.Praises.Length);
            Assert.Equal(RoomServer.FullEnergy, await players[2].EnergyAsync());
            Assert.Equal((2 * RoomServer.FullEnergy) - RoomServer.Energy, await players[0].EnergyAsync() + await players[1].EnergyAsync());
            foreach (var app in apps) await app.DisposeAsync();
        });
    }

    /// <summary>He goes when the group is there already: the server has his seat back at once, and does not wait for him.</summary>
    [Fact]
    public async Task WhoGoesTooLateGivesTheSeatBack()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var player = await server.PlayerAsync(connected: false);
        await OneThread.RunAsync(async () =>
        {
            await using var app = await App.StartAsync(server, player);
            var search = new StrangerSearch(app.Connection, "r_rats", player.Units, ["eu"]);
            await UntilAsync([search], () => search.State == SearchState.Waiting, "he waits");
            await server.LookAsync();
            await server.LookAsync(20_000);
            await UntilAsync([search], () => search.Offered, "the offer");
            await search.AnswerAsync(true);
            await server.LookAsync(1_000);
            Assert.NotNull(server.Room(player));
            await search.StopAsync(); // it has not heard of the room yet
            await UntilAsync([], () => server.Room(player) == null && !Goodbye.IsOpen, "the seat is free, and the app knows it");
            Assert.Equal(RoomServer.FullEnergy, await player.EnergyAsync());
        });

        async Task UntilAsync(StrangerSearch[] searches, Func<bool> done, string what)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.True(i < 6_000, "It never came: " + what);
                foreach (var one in searches) one.Tick(5);
                server.Knobs.Loop.Tick();
                await Task.Delay(5);
            }
        }
    }

    private static async Task UntilAsync(StrangerSearch[] searches, Func<bool> done, string what)
    {
        for (var i = 0; !done(); i++)
        {
            Assert.True(i < 6_000, "It never came: " + what + ", " + string.Join(", ", searches.Select(one => $"{one.State} {one.Ended}")));
            foreach (var one in searches) one.Tick(5);
            await Task.Delay(5);
        }
    }
}
