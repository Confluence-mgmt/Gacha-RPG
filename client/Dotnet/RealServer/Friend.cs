using System.Security.Cryptography;
using Game.Contracts;
using Game.Net;
using Game.RoomScreens;
using Game.Server.Tests;
using Grpc.Net.Client;

namespace Game.Client.RealServer;

/// <summary>A second player in a room, with the net code and the rooms of the app, and without pages.</summary>
public sealed class Friend : IDisposable
{
    private readonly GrpcChannel _channel;
    private readonly PhoneCase _case = new();

    private Friend(World world)
    {
        _channel = GrpcChannel.ForAddress(world.Address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        long NowMs() => world.Now.ToUnixTimeMilliseconds();
        Net = new(_channel.CreateCallInvoker(), new(Path.Combine(_case.Folder, "waiting"), "1.0", NowMs, _ => { }), NowMs, (_, _) => Task.CompletedTask);
        Session = new(Net);
    }

    public GameConnection Net { get; }
    public RoomSession Session { get; }
    public long[] Units { get; private set; } = [];

    /// <summary>The fight as his own phone plays it after the server. Null: none has begun.</summary>
    public BattleView.Fight? Fight { get; private set; }

    /// <summary>What his app would have written down as an error.</summary>
    public List<Exception> Faults { get; } = [];

    /// <summary>One picture on his phone: the room, or the fight, which keeps the line alive itself.</summary>
    public void Tick(float seconds, Config.GameConfig config)
    {
        if (Fight == null && Session.Fight != null)
        {
            var (order, _) = RoomFights.Order(Session, config, Faults.Add) ?? throw new InvalidOperationException("the friend's phone cannot show the fight: " + string.Join("\n", Faults));
            Fight = order.Start(config);
        }
        if (Fight is { IsOver: false } fight) fight.Pass(seconds);
        else Session.Tick(seconds * 1000);
    }

    /// <summary>He has won the story too, and has the heroes of the gifts.</summary>
    public static async Task<Friend> ComesAsync(World world)
    {
        var friend = new Friend(world);
        await friend.Net.LoginAsync(RandomNumberGenerator.GetBytes(32));
        await friend.Net.Service<IPrivacyService>().AnswerAge(new() { RequestId = Guid.NewGuid(), Year = 1990, Month = 6, Salt = RandomNumberGenerator.GetBytes(32) });
        await PostgresFixture.ExecuteAsync(world.Database,
            """
            INSERT INTO progress (player_id, step, starter, draws, rolls, drawn, drawn_with, kept, leveled_up, equipped)
            VALUES (@me, 'Finished', 'u01', 1, 1, '[{ "Id": "u01", "Tier": "Star5" }]', 0, true, true, true)
            """, ("me", friend.Net.Player));
        await world.WinTheStoryAsync(friend.Net.Player);
        await world.GiveGiftsAsync();
        var box = friend.Net.Service<IBoxService>();
        var mail = (await box.GetMail(new())).Mail;
        await box.ClaimMail(new() { RequestId = Guid.NewGuid(), MailIds = [.. mail.Select(one => one.Id)] });
        // As grown as the other one, or the fight takes as long as the giant lives.
        await PostgresFixture.ExecuteAsync(world.Database, "UPDATE units SET level = 70 WHERE player_id = @me", ("me", friend.Net.Player));
        friend.Units = [.. (await box.GetBox()).Units.DistinctBy(unit => unit.Unit).Take(4).Select(unit => unit.Id)];
        Assert.False(await friend.Session.OpenAsync());
        return friend;
    }

    public void Dispose()
    {
        _ = Session.LeaveAsync(gives: false);
        _channel.Dispose();
        _case.Dispose();
    }
}
