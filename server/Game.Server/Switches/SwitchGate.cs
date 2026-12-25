using System.Collections.Concurrent;
using System.Reflection;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Shops;
using Grpc.Core;
using MessagePack;

namespace Game.Server.Switches;

/// <summary>
/// Refuses a change that is switched off. It asks the database in the change's own transaction. If that fails, the change fails
/// as something that passes: nothing is guessed, neither open nor closed. A switch only ever closes. It opens nothing that a
/// law, an age or a time in the config keeps closed, because all of that is still asked afterwards.
/// </summary>
internal sealed class SwitchGate(ShopsOfConfig shops, TimeProvider clock, ILogger<SwitchGate> log) : ICallGate
{
    private static readonly ConcurrentDictionary<(Type, string), PropertyInfo> Properties = new();

    public async Task CheckAsync(CallAtTheGate call, Change change)
    {
        if (call.Switch?.StaysOpen is not null) return;
        OffTime? off;
        try
        {
            off = await SwitchStore.FirstAsync(change.Command, KeysOf(call), change.Cancel);
        }
        catch (Exception e)
        {
            log.LogError(e, "The switches could not be read, so {Call} is refused for now", call.Name);
            throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        }
        if (off == null) return;
        call.Trailers.Add(SwitchedOff.Trailer, MessagePackSerializer.Serialize(SwitchesService.Show(off), Wire.Options, CancellationToken.None));
        throw new RefusedException(StatusCode.FailedPrecondition, off.Key.Kind == SwitchKinds.All ? SwitchesErrorCodes.Maintenance : SwitchesErrorCodes.Off);
    }

    /// <summary>Everything that closes this call, the largest first: the player reads the text of the first that is off.</summary>
    private List<SwitchKey> KeysOf(CallAtTheGate call)
    {
        List<SwitchKey> keys = [SwitchKey.All, new(SwitchKinds.Feature, call.Switch?.Feature ?? FeatureOf(call.Name))];
        var now = clock.GetUtcNow();
        if (Value(call.Switch?.Stage) is { } stage)
            keys.AddRange(shops.Events.Plans.Where(plan => plan.Start <= now && now < plan.End && plan.Stages.Any(own => own.Stage == stage)).Select(EventOf));
        if (Value(call.Switch?.Shop) is { } shop)
        {
            keys.AddRange(shops.Events.Plans.Where(plan => plan.Shop == shop).Select(EventOf));
            keys.Add(new(SwitchKinds.Shop, shop));
        }
        if (Value(call.Switch?.Banner) is { } banner) keys.Add(new(SwitchKinds.Banner, banner));
        return keys;

        static SwitchKey EventOf(EventPlan plan) => new(SwitchKinds.Event, plan.Id);

        // Typed by a stranger. One with a zero byte is no id of ours, and Postgres would refuse it as a fault.
        string? Value(string? property) => property != null && Property(call.Request.GetType(), property).GetValue(call.Request) is string id && !id.Contains('\0', StringComparison.Ordinal) ? id : null;
    }

    internal static PropertyInfo Property(Type request, string name) => Properties.GetOrAdd((request, name), static key =>
        key.Item1.GetProperty(key.Item2) is { } found && found.PropertyType == typeof(string) ? found
        : throw new InvalidOperationException($"[Switch] names {key.Item2}, which is no text in {key.Item1.Name}"));

    /// <summary>"Summon.Pull": Summon.</summary>
    internal static string FeatureOf(string call) => call.Split('.')[0];
}
