namespace Game.Server.Rooms;

/// <summary>Spec sections 13.1 and 13.4 as /config will have them. Every number comes from there, none has a default here.</summary>
public sealed record RoomRules
{
    /// <summary>Units in every raid, and so the most players: combat.battle.unitsPerParty.</summary>
    public required int Units { get; init; }

    public required long CountdownMs { get; init; }

    /// <summary>How long a seat waits for a player whose connection is lost. Not during a fight: then it always waits.</summary>
    public required long HoldSeatMs { get; init; }

    /// <summary>A room in which nobody does anything for so long closes. Not during a fight.</summary>
    public required long IdleMs { get; init; }

    /// <summary>How often one player may leave the lobby of the same room. After that it is closed to them, as if removed.</summary>
    public required int LeavesPerRoom { get; init; }

    /// <summary>In a fight, how long after a lost connection the auto rules take over.</summary>
    public required int AutoAfterMs { get; init; }

    /// <summary>How old the picture may be that a player saw when tapping.</summary>
    public required int MostLagMs { get; init; }

    public required int InputsPerSecond { get; init; }

    /// <summary>So many may come at one moment, for example after a short hole in the network.</summary>
    public required int InputsAtOnce { get; init; }

    /// <summary>Stickers and quick phrases together. They travel as numbers from 0.</summary>
    public required int Phrases { get; init; }

    public required long PhraseEveryMs { get; init; }

    /// <summary>Wins of one day with full rewards for a player who did nothing in them.</summary>
    public required int IdleWinsInFull { get; init; }

    /// <summary>What such a player gets after that.</summary>
    public required int IdleShareBp { get; init; }

    /// <summary>
    /// Always four units: 4 players bring 1 each. 3: the host 2, the others 1. 2: 2 each. Alone: 4.
    /// </summary>
    public int UnitsOf(int players, bool isHost) => Units / players + (isHost ? Units % players : 0);

    /// <summary>What share of the rewards a player gets (13.4). A defeat gives nothing and costs nothing.</summary>
    /// <param name="left">Left the fight on purpose. A lost connection is not that.</param>
    /// <param name="acted">Gave at least one input that was let in.</param>
    /// <param name="idleWinsToday">Wins of this game day before this one in which this player did nothing.</param>
    public int RewardShareBp(bool won, bool left, bool acted, int idleWinsToday) =>
        !won || left ? 0 : acted || idleWinsToday < IdleWinsInFull ? FullBp : IdleShareBp;

    public const int FullBp = 10_000;
}
