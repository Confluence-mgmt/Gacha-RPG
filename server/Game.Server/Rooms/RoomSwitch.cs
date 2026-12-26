using Game.Config;
using Game.Contracts;
using Game.Server.Shops;
using Game.Server.Switches;
using Npgsql;

namespace Game.Server.Rooms;

/// <summary>
/// The switches of the admin page for rooms: maintenance, the rooms, the Weekly Raid for its raids, the event of the stage. SwitchGate asks the same before a call
/// of a phone, but a hub is no such call, and a fight begins in a change of the server. Asked when a room is opened, when it gets
/// another raid, and in the change that takes the energy. Never at an end: what has begun is played, paid and told.
/// </summary>
public sealed class RoomSwitch(GameConfig config, ShopsOfConfig shops, TimeProvider clock)
{
    /// <summary>In SwitchBoard.Features.</summary>
    public const string Feature = "Rooms", WeeklyRaid = "WeeklyRaid";

    /// <param name="command">Says in which connection and transaction.</param>
    /// <exception cref="RoomIsOffException">It is off.</exception>
    public async Task CheckAsync(Func<string, NpgsqlCommand> command, Stage stage, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        SwitchKey[] keys =
        [
            SwitchKey.All, new(SwitchKinds.Feature, Feature),
            .. RoomDoor.IsWeekly(config, stage) ? [new SwitchKey(SwitchKinds.Feature, WeeklyRaid)] : Array.Empty<SwitchKey>(),
            .. shops.Events.Plans.Where(plan => plan.Start <= now && now < plan.End && plan.Stages.Any(own => own.Stage == stage.Id)).Select(plan => new SwitchKey(SwitchKinds.Event, plan.Id)),
        ];
        if (await SwitchStore.FirstAsync(command, keys, cancel) is { } off) throw new RoomIsOffException(SwitchesService.Show(off));
    }
}

/// <summary>A refusal with the text that the operator wrote for the players. The message is one of SwitchesErrorCodes.</summary>
public sealed class RoomIsOffException(SwitchedOff off) : Exception(off.Kind == SwitchKinds.All ? SwitchesErrorCodes.Maintenance : SwitchesErrorCodes.Off)
{
    public SwitchedOff Off { get; } = off;
}
