using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin;

/// <summary>The "Admin" section of the settings. The secret comes from the environment variable Admin__Secret, never from a file.</summary>
public sealed class AdminSettings
{
    public const int FewestLetters = 32;
    public const int MostLetters = 256;
    private const int FewestDifferent = 10;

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

    /// <summary>For each address, good ones included. All addresses together get four times as many.</summary>
    [Range(1, 1_000)] public int LoginTries { get; set; } = 5;

    [Range(1, 1_440)] public int LoginWindowMinutes { get; set; } = 15;

    /// <summary>More gold, crystals and materials than this in one gift, for all its players together, need a second yes.</summary>
    [Range(0, long.MaxValue)] public long GiftLimitGoods { get; set; } = 10_000;

    /// <summary>The same for units and pieces of equipment.</summary>
    [Range(0, long.MaxValue)] public long GiftLimitThings { get; set; } = 10;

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
            if (settings.Secret.Trim().Length != settings.Secret.Length || settings.Secret.Length is < FewestLetters or > MostLetters || settings.Secret.Distinct().Count() < FewestDifferent)
                problems.Add($"Admin:Secret must be a random text of {FewestLetters} to {MostLetters} signs without spaces around it");
            if (!IPAddress.TryParse(settings.Address, out var address)) problems.Add("Admin:Address must be an IP address");
            else if (!IPAddress.IsLoopback(address) && !settings.BehindHttps)
                problems.Add("Admin:Address lets other machines in, and the secret would travel in the open. Put HTTPS in front and say Admin:BehindHttps, or stay with 127.0.0.1");
            if (settings.HostList.Length == 0 || settings.HostList.Any(host => host.Contains('*'))) problems.Add("Admin:Hosts must name each host");
            return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
        }
    }
}
