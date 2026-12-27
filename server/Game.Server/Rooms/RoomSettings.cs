using System.ComponentModel.DataAnnotations;

namespace Game.Server.Rooms;

/// <summary>The "Rooms" section of the settings. What this server can bear, not game balance. Measured: README.md.</summary>
public sealed class RoomSettings
{
    /// <summary>Threads that do nothing but play rooms. 0: half of the cores, one at least.</summary>
    [Range(0, 256)] public int Loops { get; set; }

    /// <summary>
    /// Open rooms for each of them. Past it nobody can open another: "rooms_server_full". So many of the dearest fight that we know,
    /// all in their dearest seconds, take 25 of the 33 ms of a round.
    /// </summary>
    [Range(1, 10_000)] public int RoomsPerLoop { get; set; } = 150;

    /// <summary>
    /// No new room either while the loops need longer than this for one round. A round is 33 ms long, so half of it is still free.
    /// </summary>
    [Range(1, 33)] public int BusyFromMs { get; set; } = 16;

    /// <summary>
    /// A fight whose ticks take longer than this on average is ended, and nobody loses anything. The dearest that we know takes 0.2 ms. It
    /// protects the other rooms of its loop, which wait for it.
    /// </summary>
    [Range(0.0001, 33.0)] public double MostTickMs { get; set; } = 5;

    /// <summary>Live connections, in a room or not.</summary>
    [Range(1, 1_000_000)] public int MostPhones { get; set; } = 5_000;

    /// <summary>A connection that has been in no room for so long is ended.</summary>
    [Range(1, 86_400)] public int IdlePhoneSeconds { get; set; } = 300;

    /// <summary>
    /// How often a phone is asked whether it is there. The 3 seconds until auto takes over count from its last sign of life, so three of
    /// these must fit into them. How long an answer is on its way does not matter: an older answer is as good.
    /// </summary>
    [Range(100, 600_000)] public int HeartbeatMs { get; set; } = 1_000;

    /// <summary>
    /// A connection over which nothing came for so long, not even a beat of MagicOnion's client, is ended. Much longer than the time until auto takes over: a new connection costs
    /// the whole log of the fight again, and a tunnel is often shorter. Where the number is from: README.md.
    /// </summary>
    [Range(300, 6_000_000)] public int PhoneSilentMs { get; set; } = 10_000;

    /// <summary>Messages of one phone. Twice as many may come at once.</summary>
    [Range(1, 1_000)] public int MessagesPerSecond { get; set; } = 20;

    /// <summary>Codes without a room that one player may try. After that no code works for them, not even a real one.</summary>
    [Range(1, 1_000)] public int WrongCodes { get; set; } = 10;

    /// <summary>In this time.</summary>
    [Range(1, 86_400)] public int WrongCodesSeconds { get; set; } = 60;

    /// <summary>How often the server says that its fights are alive, and looks for what others have left behind.</summary>
    [Range(1, 60)] public int JobSeconds { get; set; } = 10;

    /// <summary>A fight whose server has been silent for so long is ended by another one. Four times JobSeconds at least: after an outage every server needs a few tries until it can speak again.</summary>
    [Range(5, 3_600)] public int SilentSeconds { get; set; } = 60;

    /// <summary>How long a server that stops waits for what is still being saved. Less than the time limit of the host, which is 30.</summary>
    [Range(1, 600)] public int StopSeconds { get; set; } = 20;

    /// <summary>How long a fight that is over is kept. More than the seven days in which the database refuses to delete it.</summary>
    [Range(8, 3_650)] public int KeepDays { get; set; } = 30;

    public int LoopCount => Loops > 0 ? Loops : Math.Max(1, Environment.ProcessorCount / 2);
}
