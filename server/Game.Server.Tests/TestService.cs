using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using MessagePack;

namespace Game.Server.Tests;

/// <summary>Changing calls that exist only in the tests, written the way server/README.md says.</summary>
public interface ITestService : IService<ITestService>
{
    UnaryResult<RankReply> AddRank(AddRankRequest request);

    /// <summary>Changes a row that is named by its id, as later calls do with a unit or an item.</summary>
    UnaryResult<RankReply> TouchLogin(TouchLoginRequest request);
}

public enum Trouble { None, Slow, Refused, Bug, ConnectionLost }

[MessagePackObject]
public sealed class AddRankRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public int Amount { get; set; }
    [Key(2)] public Trouble Trouble { get; set; }
}

[MessagePackObject]
public sealed class TouchLoginRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public long LoginId { get; set; }
}

[MessagePackObject]
public sealed class RankReply
{
    [Key(0)] public int Rank { get; set; }
}

public sealed class TestService(ChangeHandler changes) : PlayerServiceBase<ITestService>(changes), ITestService
{
    private static int _runs;

    /// <summary>How often the inside of a change ran.</summary>
    public static int Runs => Volatile.Read(ref _runs);

    public async UnaryResult<RankReply> AddRank(AddRankRequest request) =>
        await ChangeAsync("Test.AddRank", request, async change =>
        {
            Interlocked.Increment(ref _runs);
            await using var add = change.Command("UPDATE players SET rank = rank + @amount WHERE id = @me RETURNING rank");
            add.Parameters.AddWithValue("amount", request.Amount);
            var reply = new RankReply { Rank = (int)(await add.ExecuteScalarAsync(change.Cancel))! };
            await StopHalfway(change, request.Trouble);
            return reply;
        });

    public async UnaryResult<RankReply> TouchLogin(TouchLoginRequest request) =>
        await ChangeAsync("Test.TouchLogin", request, async change =>
        {
            await using var touch = change.Command(
                "UPDATE logins SET created_at = '2000-01-01Z' WHERE id = @login AND player_id = @me");
            touch.Parameters.AddWithValue("login", request.LoginId);
            if (await touch.ExecuteNonQueryAsync(change.Cancel) == 0) throw RefusedException.NotFound();
            return new RankReply();
        });

    private static async Task StopHalfway(Change change, Trouble trouble)
    {
        switch (trouble)
        {
            case Trouble.Slow:
                await Task.Delay(300);
                break;
            case Trouble.Refused: throw RefusedException.NotFound();
            case Trouble.Bug: throw new InvalidOperationException("secret detail");
            case Trouble.ConnectionLost:
                // What the database sees when the server dies between the change and the answer.
                await using (var kill = change.Command("SELECT pg_terminate_backend(pg_backend_pid())"))
                    await kill.ExecuteNonQueryAsync(change.Cancel);
                break;
        }
    }
}
