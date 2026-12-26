using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Data;

/// <summary>What anybody can work out: this repository is public, and a phone knows its player, the day and often the job.</summary>
internal static class JobIds
{
    public static Guid Of(string job, DateOnly day, Guid player)
    {
        var id = SHA256.HashData(Encoding.UTF8.GetBytes($"{job}\n{day:yyyy-MM-dd}\n{player}")).AsSpan(0, 16);
        id[6] = (byte)((id[6] & 0x0F) | 0x80);
        id[8] = (byte)((id[8] & 0x3F) | 0x80);
        return new(id, bigEndian: true);
    }

    /// <summary>The attack of a phone that wants to use up the id of a job beforehand. It is turned away.</summary>
    /// <param name="use">Any call that changes something, with this request id.</param>
    /// <returns>The id.</returns>
    public static async Task<Guid> TurnedAwayAsync(string job, DateOnly day, Guid player, Func<Guid, Task> use)
    {
        var id = Of(job, day, player);
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => use(id));
        return id;
    }

    /// <summary>As if the id were used up all the same, whoever did it: another answer stands there.</summary>
    public static Task UseUpAsync(string database, Guid player, params Guid[] ids) => ExecuteAsync(
        database, "INSERT INTO requests (player_id, request_id, call, fingerprint, answer) SELECT @me, id, 'Test', sha256('x'), '' FROM unnest(@ids) id", ("me", player), ("ids", ids));
}
