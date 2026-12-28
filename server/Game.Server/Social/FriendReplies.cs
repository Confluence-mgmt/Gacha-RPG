using System.Buffers.Binary;
using System.Security.Cryptography;
using Game.Contracts;

namespace Game.Server.Social;

/// <summary>
/// What goes out to a phone. No id of another player, nothing that is hidden. The answer of a change has no name yet: EntryNames puts it in
/// afterwards, because the stored answer must not have it.
/// </summary>
internal static class FriendReplies
{
    public static FriendInfo Friend(Guid id, Guid other, DateTimeOffset since, PeopleNow people, string name = "") =>
        new() { Id = id, Tag = Tag(other), Rank = people.Rank(other), Online = people.Online(other), SinceMs = since.ToUnixTimeMilliseconds(), Name = name };

    /// <summary>The tag only of somebody the asker has seen in a battle. By code it would tell that the code belongs to somebody.</summary>
    public static SentInfo Sent(Guid id, Guid? to, string? code, DateTimeOffset at, int requestDays, string name = "") => new()
    {
        Id = id,
        Code = code ?? "",
        Tag = code == null ? Tag(to!.Value) : 0,
        AtMs = at.ToUnixTimeMilliseconds(),
        EndsAtMs = at.AddDays(requestDays).ToUnixTimeMilliseconds(),
        Name = code == null ? name : "",
    };

    public static BlockedInfo Blocked(Guid id, Guid other, DateTimeOffset at, string name = "") => new() { Id = id, Tag = Tag(other), AtMs = at.ToUnixTimeMilliseconds(), Name = name };

    public static MetInfo Met(MetRow row, bool isFriend, string name = "") => new() { Id = row.Id, Tag = Tag(row.Other), AtMs = row.At.ToUnixTimeMilliseconds(), IsFriend = isFriend, Name = name };

    /// <summary>Six digits out of the hash of the id. Nothing leads back from it.</summary>
    internal static int Tag(Guid player) => 100_000 + (int)(BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData(player.ToByteArray(bigEndian: true))) % 900_000);
}
