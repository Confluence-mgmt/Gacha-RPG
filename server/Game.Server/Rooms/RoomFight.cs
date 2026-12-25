using Game.Contracts;
using Game.Server.Battles;

namespace Game.Server.Rooms;

/// <summary>How a fight in a room can end. The names stand in the database.</summary>
internal static class RoomEnds
{
    public const string Won = "won", Lost = "lost",
        /// <summary>By a fault of ours, or because the server stopped. As if it had never been.</summary>
        Cancelled = "cancelled";

    public static RoomOutcome ToOutcome(string? result) => result switch
    {
        null => RoomOutcome.Running,
        Won => RoomOutcome.Won,
        Lost => RoomOutcome.Lost,
        Cancelled => RoomOutcome.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, "a new end"),
    };
}

/// <summary>A fight that is paid and written down, and has not played a tick yet.</summary>
/// <param name="Units">Of all players, with ids and Luck: only for the server.</param>
internal sealed record PaidFight(FightOrder Order, string Stage, string ConfigHash, Beginning Beginning, IReadOnlyList<BattleUnit> Units, RaidFight Fight)
{
    /// <summary>For the phone of this seat, as the fight is now.</summary>
    public RoomFightInfo ToInfo(int seat) => new()
    {
        Fight = Order.FightId,
        Stage = Stage,
        Seed = Beginning.Seed,
        ConfigHash = ConfigHash,
        Units = [.. Units.Select(unit => unit.PlayerSlot == seat ? unit : WithoutSecrets(unit))],
        ArtsChain = new()
        {
            Ticks = Beginning.Rules.Flow.ArtsChainTicks,
            StepBp = Beginning.Rules.Flow.ArtsChainStepBp,
            MostBp = Beginning.Rules.Flow.ArtsChainMaxBp,
        },
        StartHash = Beginning.Fingerprint,
        Tick = Fight.Tick,
        Inputs = Inputs(0),
    };

    /// <summary>From this place in the log on.</summary>
    public RoomInput[] Inputs(int from)
    {
        var inputs = new RoomInput[Fight.Log.Count - from];
        for (var i = 0; i < inputs.Length; i++)
        {
            var input = Fight.Log[from + i];
            inputs[i] = new() { Tick = input.Tick, PlayerSlot = input.PlayerSlot, UnitSlot = input.UnitSlot, Action = (int)input.Action, Target = input.TargetSlot };
        }
        return inputs;
    }

    /// <summary>What the battle needs, and no more: the id in the box and the Luck are nobody else's business.</summary>
    private static BattleUnit WithoutSecrets(BattleUnit unit) => new()
    {
        Unit = unit.Unit,
        Tier = unit.Tier,
        MaxHealth = unit.MaxHealth,
        Attack = unit.Attack,
        Defense = unit.Defense,
        Items = unit.Items,
        PlayerSlot = unit.PlayerSlot,
        UnitSlot = unit.UnitSlot,
        Auto = unit.Auto,
        Worn = unit.Worn,
    };
}

/// <summary>What there is to save about the end of a fight.</summary>
/// <param name="Result">One of <see cref="RoomEnds"/>.</param>
/// <param name="Players">Everybody who began it. Empty when nobody knows any more what they did: only for a cancelled one.</param>
internal sealed record FightReport(Guid Fight, Guid Payer, string Result, int? Ticks, ulong? Hash, IReadOnlyList<FighterReport> Players)
{
    public static FightReport Cancelled(Guid fight, Guid payer) => new(fight, payer, RoomEnds.Cancelled, null, null, []);
}

/// <param name="Left">On purpose, and that before the last tick.</param>
/// <param name="Acted">One tap counted, at least.</param>
internal sealed record FighterReport(Guid Player, bool Left, bool Acted);

/// <summary>What a player has chosen for a room: how the units look to the others, and their auto settings.</summary>
internal sealed record RoomChoice(IReadOnlyList<RoomUnit> Shown, IReadOnlyDictionary<long, BattleAuto?> Auto)
{
    public static readonly RoomChoice None = new([], new Dictionary<long, BattleAuto?>());
}

/// <summary>Work for the database that a room asks for. It is done elsewhere: a tick waits for nothing.</summary>
internal abstract record RoomWork
{
    /// <summary>Load the units, take the energy, make the fight. Then LiveRoom.Begin.</summary>
    public sealed record Start(FightOrder Order, IReadOnlyDictionary<long, BattleAuto?> Auto) : RoomWork;

    /// <summary>Save the end. Then LiveRoom.Settled.</summary>
    public sealed record End(FightReport Report) : RoomWork;
}
