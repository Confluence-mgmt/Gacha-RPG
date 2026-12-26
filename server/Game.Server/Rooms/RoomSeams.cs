using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Sim;
using Npgsql;

namespace Game.Server.Rooms;

/// <summary>Whether a player may play a stage in a room. Progress/ has the answer. The door of Battles/ says no to every raid: nobody fights one alone.</summary>
public interface IRoomGate
{
    /// <summary>In the change of the host that begins the fight. Throws a RefusedException when it is closed.</summary>
    Task EnterAsync(Change change, Stage stage);

    /// <summary>The same for a look, and for the guests, who have no change at the start. The code why not, or null.</summary>
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, Stage stage, CancellationToken cancel);
}

/// <summary>
/// For a feature with raids of its own, such as the weekly raid. It registers this with AddScoped, and the room asks it for every
/// raid that it claims. Any number of features may. A raid of the kind weekly_raid that nobody claims is closed.
/// </summary>
public interface IRoomRaids
{
    /// <summary>Whether it is one of this feature. Also for one that is closed now: it belongs to nobody else then.</summary>
    /// <param name="raid">The id in raids.json.</param>
    bool Has(string raid);

    /// <summary>
    /// When a room is opened or gets this raid, when somebody sits down, and for everybody once more before the start: hours can lie
    /// between. The player hears the code. Of a guest the others only hear that somebody has not unlocked it.
    /// </summary>
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    /// <returns>Null: come in.</returns>
    Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, string raid, CancellationToken cancel);

    /// <summary>The rules for this fight, before anybody has paid. A RefusedException goes to everybody in the room.</summary>
    Task<RoomRaidRules> RulesAsync(FightOrder order, CancellationToken cancel);

    /// <summary>In the change of the host that takes the energy, before it does. A RefusedException undoes all of it.</summary>
    /// <param name="rules">What <see cref="RulesAsync"/> said for this fight.</param>
    Task BeginAsync(Change change, FightOrder order, RoomRaidRules rules);

    /// <summary>
    /// In the change of each player who won and did not leave, once, together with "paid". The room gives the drops of the stage by
    /// itself. A win for the guild too: once, and only if the player did something.
    /// </summary>
    /// <returns>For the results. It is saved, also for a phone that was away.</returns>
    Task<RoomRaidReward?> WonAsync(Change change, IChangeRequest request, RoomRaidWin win);
}

/// <summary>
/// For a feature that keeps something about fights that were played, whoever won: AddSingleton. Asked in the transaction of the end, once
/// for each fight and never for a cancelled one. The logins of the players are held (server/README.md, lock order).
/// </summary>
/// <remarks>
/// It must be small. When it fails, only its own part is undone and logged: the end and the rewards do not wait for it. So what it
/// missed it has to find in the tables the next time.
/// </remarks>
public interface IRoomEnds
{
    /// <summary>For the log: what is missing when it fails.</summary>
    string What { get; }

    /// <param name="command">Makes a command in the transaction of the end. room_fights and room_fighters have it already.</param>
    Task EndedAsync(Func<string, NpgsqlCommand> command, Guid fight, CancellationToken cancel);
}

/// <param name="Names">For the phone, which must build the same fight: RoomFightInfo.Rules.</param>
/// <param name="Apply">Puts them into the setup. What it returns is what is fought and what the fingerprint is taken of.</param>
/// <param name="Mine">Whatever the feature wants to have again in BeginAsync.</param>
public sealed record RoomRaidRules(IReadOnlyList<string> Names, Func<BattleSetup, BattleSetup> Apply, object? Mine = null);

/// <param name="Config">The one that the fight began with.</param>
/// <param name="Acted">Gave one input at least.</param>
/// <param name="IdleWinsBefore">Wins of that game day before this one in which this player did nothing, in any room. 0 for one who acted.</param>
/// <param name="Halved">The room halves the drops of the stage for it (13.4, ruling R50).</param>
public sealed record RoomRaidWin(Guid Fight, string Raid, GameConfig Config, DateTimeOffset EndedAt, bool Acted, int IdleWinsBefore, bool Halved);
