namespace Game.Server.Hosting;

/// <summary>
/// Lets a background job tidy up without a request id, through BeginWriteAsync. Only for work that may happen twice without
/// harm, never to give a player something: that is ChangeHandler.RunForJobAsync. A test allows it to a BackgroundService in a file of its own name, nowhere else.
/// </summary>
/// <param name="why">Why no request id is needed. For the reviewer.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class WritingJobAttribute(string why) : Attribute
{
    public string Why { get; } = why;
}
