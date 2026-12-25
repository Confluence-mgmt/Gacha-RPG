using MagicOnion;
using MagicOnion.Server.Hubs;

namespace Game.Server.Tests;

/// <summary>A live connection, as the co-op rooms will use.</summary>
public interface ITestHub : IStreamingHub<ITestHub, ITestHubReceiver>
{
    Task<int> Echo(int number);
}

public interface ITestHubReceiver;

public sealed class TestHubReceiver : ITestHubReceiver;

public sealed class TestHub : StreamingHubBase<ITestHub, ITestHubReceiver>, ITestHub
{
    public Task<int> Echo(int number) => Task.FromResult(number);
}
