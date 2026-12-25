using System.Security.Cryptography;
using System.Text;
using Game.Config;
using Game.Config.Validator;
using Game.Server.Wallet;
using Npgsql;

namespace Game.Server.Configs;

/// <summary>
/// The config this server runs with, read and checked once at the start. Features do not use this class: they take a
/// GameConfig in their constructor and get the live version, one and the same for the whole call.
/// </summary>
public sealed class ServerConfig
{
    private readonly byte[] _contentHash;

    private ServerConfig(ConfigStore store, byte[] contentHash) => (Store, _contentHash) = (store, contentHash);

    public ConfigStore Store { get; }

    public GameConfig Live => Store.Current!; // Load never returns one without

    /// <summary>Throws with every problem in the message when the config is not good.</summary>
    /// <param name="folder">Seen from the folder of the program, unless it is a whole path.</param>
    public static ServerConfig Load(string folder)
    {
        folder = Path.GetFullPath(folder, AppContext.BaseDirectory);
        if (!Directory.Exists(folder)) throw new InvalidOperationException($"The config folder {folder} does not exist.");
        var files = ConfigFiles.FromFolder(folder);
        var store = new ConfigStore(new ServerCheck());
        var problems = store.Upload(files);
        if (problems.Count > 0)
            throw new InvalidOperationException($"The config in {folder} is not good:\n  {string.Join("\n  ", problems)}");
        return new ServerConfig(store, Hash(files));
    }

    /// <summary>
    /// Gives this config the next version number, unless the newest one has the same content. Called at the start, with the
    /// connection of the migrations.
    /// </summary>
    public void Publish(NpgsqlDataSource database)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Servers that start together take turns. Readers are not held up.
        using (var takeTurn = new NpgsqlCommand("LOCK TABLE config_versions IN SHARE ROW EXCLUSIVE MODE", connection, transaction))
            takeTurn.ExecuteNonQuery();
        using (var publish = new NpgsqlCommand(
            """
            INSERT INTO config_versions (version, content_hash)
            SELECT coalesce(max(version), 0) + 1, @hash FROM config_versions
            HAVING (SELECT content_hash FROM config_versions ORDER BY version DESC LIMIT 1) IS DISTINCT FROM @hash
            """, connection, transaction))
        {
            publish.Parameters.AddWithValue("hash", _contentHash);
            publish.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>The whole SHA-256 that ConfigFiles.Version is the first half of. A test holds the two together.</summary>
    internal static byte[] Hash(ConfigFiles files)
    {
        var all = new StringBuilder();
        foreach (var name in files.Present)
            all.Append(name).Append(' ').Append(files.Text(name)!.Length).Append('\n').Append(files.Text(name));
        return SHA256.HashData(Encoding.UTF8.GetBytes(all.ToString()));
    }

    /// <summary>The project's check, and what only matters to the server.</summary>
    private sealed class ServerCheck : IConfigCheck
    {
        public IReadOnlyList<ConfigProblem> Check(ConfigFiles files)
        {
            var problems = new ConfigValidator().Check(files);
            return problems.Count > 0 ? problems :
                [.. WalletItems.Clashes(ConfigLoader.Load(files)).Select(id =>
                    new ConfigProblem("shop", id, "the wallet has one row for each currency or material, and this name is already used"))];
        }
    }
}
