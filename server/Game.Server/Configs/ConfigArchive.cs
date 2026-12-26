using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Game.Config;
using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Configs;

/// <summary>SHA-256 of the content of a config: its name for ever, on every server. As text the 64 letters that the app gets.</summary>
public readonly record struct ContentHash
{
    private readonly string _hex;

    public ContentHash(byte[] hash) => _hex = hash.Length == SHA256.HashSizeInBytes
        ? Convert.ToHexStringLower(hash)
        : throw new ArgumentException("SHA-256 has 32 bytes", nameof(hash));

    public byte[] ToArray() => Convert.FromHexString(_hex);

    public override string ToString() => _hex;
}

/// <summary>This version of the server cannot make anything of an old config, or cannot say what a win in it gives. End what needs it without a loss for the player.</summary>
[SuppressMessage("Design", "CA1032", Justification = "There is only one way to make it")]
public sealed class ConfigGoneException(ContentHash hash, Exception? why) : Exception($"The config {hash} cannot be read any more", why);

/// <summary>
/// Finds the config that a battle, a room or a fight of the Arena began with, by the hash it kept (ServerConfig.LiveHash).
/// Also after a restart, and when another server has a newer one. For everything that begins now, take the GameConfig.
/// </summary>
public sealed class ConfigArchive(ServerConfig server, NpgsqlDataSource database) : IDisposable
{
    private readonly SemaphoreSlim _turn = new(1);
    private readonly Dictionary<ContentHash, GameConfig> _loaded = [];

    /// <exception cref="ConfigGoneException">It is not there, or this version of the server cannot read it or pay by it.</exception>
    /// <exception cref="RefusedException">"try_again": it is newer than this server, so another one can read it.</exception>
    public async Task<GameConfig> GetAsync(ContentHash hash, CancellationToken cancel)
    {
        if (hash == server.LiveHash) return server.Live;
        await _turn.WaitAsync(cancel); // each is loaded once, however many ask after a restart
        try
        {
            if (_loaded.TryGetValue(hash, out var known)) return known;
            var (content, isNewer) = await ReadAsync(hash, cancel);
            try
            {
                if (content is null) throw new KeyNotFoundException("It was never stored");
                if (new ContentHash(SHA256.HashData(content)) != hash) throw new FormatException("The content is not the one that was stored");
                var config = server.Store.Restore(ServerConfig.FilesOf(content));
                // Readable, and still nobody could say what a win in it gives. Better said now than at the payout, again and again.
                if (config.Drops is null) throw new FormatException("It is from before drops.json had rules");
                return _loaded[hash] = config;
            }
            catch (Exception e) // whatever an old content does to today's code
            {
                throw isNewer ? new RefusedException(Grpc.Core.StatusCode.Unavailable, Contracts.ErrorCodes.TryAgain) : new ConfigGoneException(hash, e);
            }
        }
        finally
        {
            _turn.Release();
        }
    }

    public void Dispose() => _turn.Dispose();

    /// <returns>Newer: a server that started after this one published it.</returns>
    private async Task<(byte[]? Content, bool IsNewer)> ReadAsync(ContentHash hash, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT (SELECT content FROM config_contents WHERE content_hash = @hash),
                EXISTS (SELECT FROM config_versions WHERE content_hash = @hash AND version > @mine)
            """);
        read.Parameters.AddWithValue("hash", hash.ToArray());
        read.Parameters.AddWithValue("mine", server.Number);
        await using var row = await read.ExecuteReaderAsync(cancel);
        await row.ReadAsync(cancel);
        return (row.IsDBNull(0) ? null : row.GetFieldValue<byte[]>(0), row.GetBoolean(1));
    }
}
