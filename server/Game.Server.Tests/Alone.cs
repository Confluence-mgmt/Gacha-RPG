namespace Game.Server.Tests;

/// <summary>
/// For tests that keep all cores or the thread pool busy. xunit runs them one by one, with nothing beside them. Beside others they
/// starve the pool for many seconds, and a test that opens a connection to the database then runs into its time limit.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class Alone
{
    public const string Name = "alone";
}
