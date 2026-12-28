using System.Buffers.Binary;
using System.Security.Cryptography;
using Npgsql;

namespace Game.Server.Arena;

/// <summary>The last line of a page: the next one goes on behind it.</summary>
/// <param name="Page">The page that it ends.</param>
/// <param name="Value">What the list is ordered by before the id: the rating, and in a kept table the place.</param>
public sealed record RankingMark(int Page, int Value, Guid Player);

/// <summary>
/// Marks for the phone to send back. The id of another player is in them, so they are closed with AES-GCM, with a new nonce each: nobody can
/// read one, make one, or see that two are about the same player.
/// </summary>
public sealed class RankingMarks
{
    private const int Nonce = 12, Tag = 16, Inside = sizeof(int) + sizeof(int) + 16, All = Nonce + Tag + Inside;

    private volatile byte[]? _key;

    /// <param name="command">Makes a command for the connection in use.</param>
    /// <param name="me">Only this player can send it back, and only for this season.</param>
    /// <param name="kept">In the kept table, where places are what in the running season is points.</param>
    public async Task<byte[]> CloseAsync(Func<string, NpgsqlCommand> command, RankingMark mark, Guid me, int season, bool kept, CancellationToken cancel)
    {
        var open = new byte[Inside];
        BinaryPrimitives.WriteInt32BigEndian(open, mark.Page);
        BinaryPrimitives.WriteInt32BigEndian(open.AsSpan(sizeof(int)), mark.Value);
        mark.Player.TryWriteBytes(open.AsSpan(2 * sizeof(int)), bigEndian: true, out _);
        var closed = new byte[All];
        RandomNumberGenerator.Fill(closed.AsSpan(0, Nonce));
        using var aes = new AesGcm(await KeyAsync(command, cancel), Tag);
        aes.Encrypt(closed.AsSpan(0, Nonce), open, closed.AsSpan(Nonce + Tag), closed.AsSpan(Nonce, Tag), For(me, season, kept));
        return closed;
    }

    /// <returns>Null: this server never gave it to this player for this season.</returns>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<RankingMark?> OpenAsync(Func<string, NpgsqlCommand> command, byte[] closed, Guid me, int season, bool kept, CancellationToken cancel)
    {
        if (closed.Length != All) return null;
        var open = new byte[Inside];
        using var aes = new AesGcm(await KeyAsync(command, cancel), Tag);
        try
        {
            aes.Decrypt(closed.AsSpan(0, Nonce), closed.AsSpan(Nonce + Tag), closed.AsSpan(Nonce, Tag), open, For(me, season, kept));
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
        return new(BinaryPrimitives.ReadInt32BigEndian(open), BinaryPrimitives.ReadInt32BigEndian(open.AsSpan(sizeof(int))), new Guid(open.AsSpan(2 * sizeof(int)), bigEndian: true));
    }

    private static byte[] For(Guid me, int season, bool kept)
    {
        var who = new byte[16 + sizeof(int) + 1];
        me.TryWriteBytes(who, bigEndian: true, out _);
        BinaryPrimitives.WriteInt32BigEndian(who.AsSpan(16), season);
        who[^1] = kept ? (byte)1 : (byte)0;
        return who;
    }

    private async Task<byte[]> KeyAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        if (_key is { } known) return known;
        await using var read = command("SELECT key FROM arena_ranking_key");
        return _key = (byte[])(await read.ExecuteScalarAsync(cancel) ?? throw new InvalidOperationException("arena_ranking_key is empty: migration 0045 fills it"));
    }
}
