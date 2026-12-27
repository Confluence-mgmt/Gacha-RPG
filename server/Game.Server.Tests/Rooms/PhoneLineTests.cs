using Game.Server.Rooms;
using Grpc.Core;
using Microsoft.Extensions.Time.Testing;

namespace Game.Server.Tests.Rooms;

/// <summary>One line without a network: when its time runs, and when it does not.</summary>
public sealed class PhoneLineTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly Messages _messages = new();

    /// <summary>What the server needs for a message is no silence of the phone, however long it takes.</summary>
    [Fact]
    public async Task TheTimeRunsOnlyWhileWeListen()
    {
        using var line = new PhoneLine(TimeSpan.FromSeconds(10), _time);
        using var reader = new PhoneLine.Reader<string>(line, _messages);
        var heard = new List<bool>();
        line.Watch(heard.Add);
        for (var i = 0; i < 3; i++)
        {
            var read = reader.MoveNext(default);
            _time.Advance(TimeSpan.FromMilliseconds(9_999));
            Assert.False(read.IsCompleted);
            _messages.Next.SetResult(true);
            Assert.True(await read);
            _time.Advance(TimeSpan.FromSeconds(60)); // the server is busy with it
            Assert.False(line.FellSilent);
        }
        Assert.Equal([true, true, true], heard);

        var last = reader.MoveNext(default);
        _time.Advance(TimeSpan.FromSeconds(10));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => last);
        Assert.True(line.FellSilent);
    }

    [Fact]
    public async Task AHubThatDoesNotWatchIsLeftAlone()
    {
        using var line = new PhoneLine(TimeSpan.FromSeconds(10), _time);
        using var reader = new PhoneLine.Reader<string>(line, _messages);
        var read = reader.MoveNext(default);
        _time.Advance(TimeSpan.FromHours(1));
        Assert.False(line.FellSilent);
        _messages.Next.SetResult(false);
        Assert.False(await read);
    }

    private sealed class Messages : IAsyncStreamReader<string>
    {
        public TaskCompletionSource<bool> Next { get; private set; } = new();

        public string Current => "";

        public async Task<bool> MoveNext(CancellationToken cancellationToken)
        {
            Next = new();
            return await Next.Task.WaitAsync(cancellationToken);
        }
    }
}
