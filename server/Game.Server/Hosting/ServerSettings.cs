using System.ComponentModel.DataAnnotations;

namespace Game.Server.Hosting;

/// <summary>The "Game" section of the settings. Limits of the machine room, not game balance: that lives in /config.</summary>
public sealed class ServerSettings
{
    [Range(1, 24 * 30)] public int SessionHours { get; set; } = 24;

    /// <summary>How long a request id and its answer are kept (spec 17.2).</summary>
    [Range(1, 365)] public int RequestDays { get; set; } = 7;

    /// <summary>Generous, because phones on one mobile network can share an address.</summary>
    [Range(1, 1_000_000)] public int LoginsPerMinutePerAddress { get; set; } = 60;

    /// <summary>Logins that may use the database at once, so a flood leaves connections for people who are playing.</summary>
    [Range(1, 10_000)] public int LoginsAtOnce { get; set; } = 16;

    /// <summary>The same for finding out whose session a token is.</summary>
    [Range(1, 10_000)] public int SessionLookupsAtOnce { get; set; } = 16;

    /// <summary>Changes of one player that run at once. A few more wait in line, the rest are refused.</summary>
    [Range(1, 10_000)] public int ChangesAtOncePerPlayer { get; set; } = 8;

    /// <summary>
    /// The same for calls that only read. Few, because one can ask for a thousand rows, and because the connections must be
    /// enough for many such players. A long line, because a screen opens with several of them.
    /// </summary>
    [Range(1, 10_000)] public int ReadsAtOncePerPlayer { get; set; } = 2;

    /// <summary>Twice as many may come at one moment, for example when the app starts.</summary>
    [Range(1, 1_000_000)] public int CallsPerSecondPerPlayer { get; set; } = 20;

    /// <summary>Seen from the folder of the program, where the build puts a copy of /config.</summary>
    [Required] public string ConfigFolder { get; set; } = "config";

    /// <summary>When the nightly proof of the ledger runs.</summary>
    [Range(0, 23)] public int LedgerProofHourUtc { get; set; } = 3;

    /// <summary>How long it may take for a few hundred players at once. After that it goes player by player.</summary>
    [Range(1, 3600)] public int LedgerProofBiteSeconds { get; set; } = 30;

    /// <summary>How long it may then take for one player, who may have very many ledger rows.</summary>
    [Range(1, 3600)] public int LedgerProofPlayerSeconds { get; set; } = 600;
}
