namespace Game.Server.Hosting;

/// <summary>
/// Lets a background job write without a player's request id, through BeginWriteAsync. Only for work that no player asked for
/// and that may happen twice without harm. A test allows it to a BackgroundService in a file of its own name, nowhere else.
/// </summary>
/// <param name="why">Why no request id is needed. For the reviewer.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class WritingJobAttribute(string why) : Attribute
{
    public string Why { get; } = why;
}
