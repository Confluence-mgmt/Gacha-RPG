using Game.Contracts;
using Game.Server.Data;
using Grpc.Core;

namespace Game.Server.Hosting;

/// <summary>
/// Asked by PlayerServiceBase before every change that a player begins: under the player's lock, in the change's transaction,
/// and after the look for a first answer, so a repeat of something that was done still gets its answer. Reads, logins and jobs
/// never come here.
/// </summary>
public interface ICallGate
{
    /// <summary>Comes back when the change may go on, else throws a refusal.</summary>
    Task CheckAsync(CallAtTheGate call, Change change);
}

/// <param name="Name">The name that is stored with the answer, such as "Summon.Pull". Its first word is the feature.</param>
/// <param name="Switch">What the call says about itself. Null: nothing, then only maintenance and its feature close it.</param>
/// <param name="Trailers">Go out with the refusal.</param>
public sealed record CallAtTheGate(string Name, SwitchAttribute? Switch, IChangeRequest Request, Metadata Trailers);

/// <summary>
/// On every call that changes something, beside its ChangeAsync: which switches of the admin page close it. Maintenance and
/// the switch of its feature, which is the first word of its name, always do, unless it says StaysOpen. SwitchCallTests is red
/// for a new call that says nothing.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class SwitchAttribute : Attribute
{
    /// <summary>Why nothing may ever close it: it ends something that has begun, or a law or a store wants it.</summary>
    public string? StaysOpen { get; init; }

    /// <summary>A switch of its own in the place of the first word of the name: guilds are a part of "Social", and close alone.</summary>
    public string? Feature { get; init; }

    /// <summary>The property of the request with the id of a stage. The event of the stage closes the call too.</summary>
    public string? Stage { get; init; }

    /// <summary>The property of the request with the id of a shop. It closes the call too, and so does its event.</summary>
    public string? Shop { get; init; }

    /// <summary>The property of the request with the id of a banner. It closes the call too.</summary>
    public string? Banner { get; init; }
}
