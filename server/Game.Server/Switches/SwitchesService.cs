using Game.Contracts;
using MagicOnion;
using MagicOnion.Server;
using Npgsql;

namespace Game.Server.Switches;

public sealed class SwitchesService(NpgsqlDataSource database, TimeProvider clock) : ServiceBase<ISwitchesService>, ISwitchesService
{
    public async UnaryResult<GetSwitchesReply> GetSwitches()
    {
        var off = await SwitchStore.OffAsync(database.CreateCommand, Context.CallContext.CancellationToken);
        return new()
        {
            NowMs = clock.GetUtcNow().ToUnixTimeMilliseconds(),
            Maintenance = off.Find(one => one.Key == SwitchKey.All) is { } all ? Show(all) : null,
            Off = [.. off.Where(one => one.Key != SwitchKey.All).Select(Show)],
        };
    }

    internal static SwitchedOff Show(OffTime off) => new() { Kind = off.Key.Kind, Name = off.Key.Name, Text = off.Text, UntilMs = off.Until?.ToUnixTimeMilliseconds() };
}
