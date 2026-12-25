using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin;

/// <summary>The "Admin" section of the settings. The secret comes from the environment variable Admin__Secret, never from a file.</summary>
public sealed class AdminSettings
{
    public const int FewestBytes = 32;
    public const int MostLetters = 256;
    private const int FewestDifferent = 10; // 32 random bytes have fewer about once in 10^30 times

    /// <summary>Empty: there is no admin page and nothing listens. How to make one: README.md in this folder.</summary>
    public string Secret { get; set; } = "";

    /// <summary>Where the page listens. This machine only, unless somebody says otherwise.</summary>
    public string Address { get; set; } = "127.0.0.1";

    /// <summary>Its own, never that of the game. 0: any free one, which the log then names.</summary>
    [Range(0, 65535)] public int Port { get; set; } = 5900;

    /// <summary>
    /// Something in front speaks HTTPS for this page. Needed before it may listen to other machines, because the secret would
    /// travel in the open.
    /// </summary>
    public bool BehindHttps { get; set; }

    /// <summary>The names under which the page may be opened, with ; between them. Any other is refused (DNS rebinding).</summary>
    public string Hosts { get; set; } = "localhost;127.0.0.1;[::1]";

    /// <summary>A session ends after so long without a click.</summary>
    [Range(1, 60)] public int IdleMinutes { get; set; } = 15;

    /// <summary>And after so long in any case.</summary>
    [Range(1, 12)] public int SessionHours { get; set; } = 4;

    /// <summary>Wrong ones, for each address. All addresses together get four times as many. The right secret always gets in.</summary>
    [Range(1, 1_000)] public int LoginTries { get; set; } = 5;

    [Range(1, 1_440)] public int LoginWindowMinutes { get; set; } = 15;

    /// <summary>
    /// More than this needs a second yes: what one gift gives to all its players together, with what was given in the last 24
    /// hours to the same player, or to all.
    /// </summary>
    [Range(0, long.MaxValue)] public long GiftLimitCrystals { get; set; } = 3_000;

    [Range(0, long.MaxValue)] public long GiftLimitGold { get; set; } = 1_000_000;

    /// <summary>Of all materials and tokens together.</summary>
    [Range(0, long.MaxValue)] public long GiftLimitMaterials { get; set; } = 1_000;

    [Range(0, long.MaxValue)] public long GiftLimitUnits { get; set; } = 3;

    [Range(0, long.MaxValue)] public long GiftLimitEquipment { get; set; } = 10;

    /// <summary>
    /// Many small gifts to one player after the other: all that single players were given in the last 24 hours may come to so many
    /// times the limits above. More needs a second yes.
    /// </summary>
    [Range(1, 1_000_000)] public int GiftLimitTimesForSingles { get; set; } = 10;

    /// <summary>
    /// Maintenance or a whole feature that was off for less than this: the page only says so, and asks for no end to move. One
    /// event, shop or banner that was off always counts.
    /// </summary>
    [Range(0, 1_440)] public int ShortStopMinutes { get; set; } = 15;

    /// <summary>In the mail that tells a player that their name was taken away. The mailbox carries none without a thing in it.</summary>
    [Range(1, 1_000)] public int NameMailGold { get; set; } = 1;

    /// <summary>How long the log keeps the address that a call came from. The line itself stays.</summary>
    [Range(1, 3_650)] public int AddressDays { get; set; } = 90;

    /// <summary>
    /// A gift to all goes to the accounts that were made before this many seconds ago. A login that is still being saved is
    /// younger than that, so the number of players that was shown stays true.
    /// </summary>
    [Range(0, 3_600)] public int SettleSeconds { get; set; } = 120;

    internal bool IsOn => Secret.Length > 0;

    internal string[] HostList => Hosts.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>The server does not start with one of these. None of them repeats the secret.</summary>
    internal sealed class Check : IValidateOptions<AdminSettings>
    {
        public ValidateOptionsResult Validate(string? name, AdminSettings settings)
        {
            if (!settings.IsOn) return ValidateOptionsResult.Success;
            var problems = new List<string>();
            if (!IsRandom(settings.Secret))
                problems.Add($"Admin:Secret must be at least {FewestBytes} random bytes in base64. Make one with: openssl rand -base64 {FewestBytes}");
            if (!IPAddress.TryParse(settings.Address, out var address)) problems.Add("Admin:Address must be an IP address");
            else if (!IPAddress.IsLoopback(address) && !settings.BehindHttps)
                problems.Add("Admin:Address lets other machines in, and the secret would travel in the open. Put HTTPS in front and say Admin:BehindHttps, or stay with 127.0.0.1");
            if (settings.HostList.Length == 0 || settings.HostList.Any(host => host.Contains('*'))) problems.Add("Admin:Hosts must name each host");
            return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
        }

        /// <summary>Then nobody can guess it, and the right one can be let in however many wrong ones came before.</summary>
        private static bool IsRandom(string secret)
        {
            var bytes = new byte[MostLetters];
            return secret.Length <= MostLetters && !secret.Any(char.IsWhiteSpace) && Convert.TryFromBase64String(secret, bytes, out var count)
                && count >= FewestBytes && bytes.Take(count).Distinct().Count() >= FewestDifferent;
        }
    }
}
