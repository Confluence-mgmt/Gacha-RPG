namespace Game.Server.Privacy;

/// <summary>
/// On a call of a service that is closed to some players: which question it asks PlayerAccess (or AccessTable) before it does
/// anything. AccessCallTests goes over all calls of the server. One without this and without <see cref="AsksNobodyAttribute"/>
/// is red.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class AsksAttribute(params Feature[] features) : Attribute
{
    public IReadOnlyList<Feature> Features { get; } = features;
}

/// <summary>On a service: these calls are open to every player, whatever the age and country, and why.</summary>
/// <param name="calls">Each by its name, so that a new call has to be thought about.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
public sealed class AsksNobodyAttribute(string because, params string[] calls) : Attribute
{
    public string Because { get; } = because;

    public IReadOnlyList<string> Calls { get; } = calls;
}
