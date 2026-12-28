using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Game.Config;
using Game.Config.Validator;
using Game.Server.Arena;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Matching;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Shops;
using Game.Server.Social;
using Game.Server.Summon;
using Game.Server.Wallet;
using Game.Server.WeeklyRaid;
using Game.Sim.FromConfig;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Game.Server.Configs;

/// <summary>
/// The config this server runs with, read and checked once at the start. Features do not use this class: they take a
/// GameConfig in their constructor and get the live version, one and the same for the whole call.
/// </summary>
public sealed class ServerConfig
{
    private readonly byte[] _content;

    private ServerConfig(ConfigStore store, byte[] content) => (Store, _content, LiveHash) = (store, content, new ContentHash(SHA256.HashData(content)));

    public ConfigStore Store { get; }

    public GameConfig Live => Store.Current!; // Load never returns one without

    /// <summary>Of the live one, without the news: they change no fight. What a battle or room keeps, to find its config again: ConfigArchive.</summary>
    public ContentHash LiveHash { get; }

    /// <summary>The number that Publish gave to the live one, also when there is a newer one by now. 0 before that.</summary>
    public int Number { get; private set; }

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
        return new ServerConfig(store, ContentOf(files.OfFights()));
    }

    /// <summary>
    /// Gives this config the next version number, unless the newest one has the same content, and keeps its content. Called at
    /// the start, with the connection of the migrations.
    /// </summary>
    public void Publish(NpgsqlDataSource database)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Servers that start together take turns. Readers are not held up.
        using (var takeTurn = new NpgsqlCommand("LOCK TABLE config_versions IN SHARE ROW EXCLUSIVE MODE", connection, transaction))
            takeTurn.ExecuteNonQuery();
        // Also when the number is there already: a server from before the table of contents may have given it.
        using (var keep = new NpgsqlCommand(
            "INSERT INTO config_contents (content_hash, content) VALUES (@hash, @content) ON CONFLICT DO NOTHING", connection, transaction))
        {
            keep.Parameters.AddWithValue("hash", LiveHash.ToArray());
            keep.Parameters.AddWithValue("content", _content);
            keep.ExecuteNonQuery();
        }
        using (var publish = new NpgsqlCommand(
            """
            INSERT INTO config_versions (version, content_hash)
            SELECT coalesce(max(version), 0) + 1, @hash FROM config_versions
            HAVING (SELECT content_hash FROM config_versions ORDER BY version DESC LIMIT 1) IS DISTINCT FROM @hash
            """, connection, transaction))
        {
            publish.Parameters.AddWithValue("hash", LiveHash.ToArray());
            publish.ExecuteNonQuery();
        }
        // Now the newest one has our content, whether it came just now or before.
        using var number = new NpgsqlCommand("SELECT max(version) FROM config_versions", connection, transaction);
        var newest = (int)number.ExecuteScalar()!;
        transaction.Commit();
        Number = newest;
    }

    internal static byte[] Hash(ConfigFiles files) => SHA256.HashData(ContentOf(files.OfFights()));

    /// <summary>The bytes whose SHA-256 ConfigFiles.Version is the first half of. A test holds the two together.</summary>
    internal static byte[] ContentOf(ConfigFiles files)
    {
        var all = new StringBuilder();
        foreach (var name in files.Present)
            all.Append(name).Append(' ').Append(files.Text(name)!.Length).Append('\n').Append(files.Text(name));
        return Encoding.UTF8.GetBytes(all.ToString());
    }

    /// <summary>The way back from ContentOf.</summary>
    /// <exception cref="FormatException">It is something else.</exception>
    internal static ConfigFiles FilesOf(byte[] content)
    {
        var (all, at, files) = (Encoding.UTF8.GetString(content), 0, new Dictionary<string, string>(StringComparer.Ordinal));
        while (at < all.Length)
        {
            var line = all.IndexOf('\n', at);
            var space = line < 0 ? -1 : all.LastIndexOf(' ', line, line - at);
            if (space < 0 || !int.TryParse(all.AsSpan(space + 1, line - space - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var length)
                || length > all.Length - line - 1 || !files.TryAdd(all[at..space], all.Substring(line + 1, length)))
                throw new FormatException("This is not the content of a config");
            at = line + 1 + length;
        }
        return new ConfigFiles(files);
    }

    /// <summary>The project's check, and what only matters to the server.</summary>
    private sealed class ServerCheck : IConfigCheck
    {
        public IReadOnlyList<ConfigProblem> Check(ConfigFiles files)
        {
            var problems = new ConfigValidator().Check(files);
            if (problems.Count > 0) return problems;
            var config = ConfigLoader.Load(files);
            problems = [.. WalletItems.Clashes(config).Select(id =>
                new ConfigProblem("shop", id, "the wallet has one row for each currency or material, and this name is already used"))];
            return problems.Count > 0 ? problems : [.. Usable(config)];
        }
    }

    /// <summary>Builds what the features build from it, so that a config they would refuse never goes live.</summary>
    internal static IEnumerable<ConfigProblem> Usable(GameConfig config)
    {
        foreach (var (file, build) in new (string, Action)[]
        {
            ("growth", () => BoxRules.From(config).Check(config)),
            ("growth", () => _ = GrowthBook.Of(config)),
            ("equipment", () => _ = EquipmentBook.Of(config)),
            ("shop", () => _ = new ShopsOfConfig(ShopContent.From(config), config, DateTimeOffset.UtcNow)),
            ("banners", () => new SummonBook(config, SummonTerms.From(config), NullLogger<SummonBook>.Instance).Check()),
            ("drops", () => new DropBook(new(DropTerms.From), new AlwaysOut(), NullLogger<DropBook>.Instance).Check(config)),
            ("stages", () => _ = new ProgressContent(config, ProgressTerms.From(config))),
            ("missions", () => new DailyBook(DailyRules.From(config), config).Check()),
            ("regions", () => _ = new PrivacyRules(PrivacyTerms.From(config, DailyRules.From(config)))),
            ("social", () => FriendTerms.From(config).Check(config)),
            ("social", () => GuildTerms.From(config).Check()),
            ("rooms", () => _ = RoomTerms.From(config)),
            // Without terms these three are closed, and the server starts all the same.
            ("matching", () => MatchTerms.From(config).Terms?.Check(config, RoomTerms.From(config).Rules)),
            ("arena", () => ArenaTerms.From(config).Terms?.Check(config)),
            ("raids", () => RaidTerms.From(config).Terms?.Check(config, DropTerms.From(config))),
        })
        {
            if (Refusal(build) is { } why) yield return new(file, "-", "the server cannot use it: " + why);
        }

        static string? Refusal(Action build)
        {
            try
            {
                build();
                return null;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or OverflowException or ConfigToSimException)
            {
                return e.Message;
            }
        }
    }

    /// <summary>The drops are checked without the times of the events, which the shops have proved.</summary>
    private sealed class AlwaysOut : IStageRelease
    {
        public DateTimeOffset? OutFrom(GameConfig config, Stage stage) => DateTimeOffset.MinValue;
    }
}
