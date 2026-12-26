using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using MessagePack;
using MessagePack.Formatters;

namespace Game.Server.Tests.Data;

/// <summary>A change in two steps. What happens between them is said by the test: <see cref="Halfway"/>.</summary>
public interface IStepService : IService<IStepService>
{
    UnaryResult<StepReply> TwoSteps(StepRequest request);
}

[MessagePackObject]
public sealed class StepRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
}

[MessagePackObject]
public sealed class StepReply
{
    [Key(0)] public int Rank { get; set; }
    [Key(1)] public Watched Read { get; set; } = new([new() { Number = 1 }, new() { Number = 2 }]);
}

[MessagePackObject]
public sealed class Part
{
    [Key(0)] public int Number { get; set; }
}

/// <summary>Lets a test stop the server while it reads a stored answer. The rest is read by MessagePack's own code, which looks at
/// its token before each part.</summary>
[MessagePackFormatter(typeof(Formatter))]
public sealed record Watched(Part[] Parts)
{
    public static Action? Reading { get; set; }

    public sealed class Formatter : IMessagePackFormatter<Watched?>
    {
        public void Serialize(ref MessagePackWriter writer, Watched? value, MessagePackSerializerOptions options) =>
            options.Resolver.GetFormatterWithVerify<Part[]>().Serialize(ref writer, value!.Parts, options);

        public Watched? Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            Reading?.Invoke();
            return new(options.Resolver.GetFormatterWithVerify<Part[]>().Deserialize(ref reader, options));
        }
    }
}

/// <summary>The middle of one change. <see cref="Started"/> comes once the first step is in the transaction, then it waits for <see cref="GoOn"/>.</summary>
public sealed class Halfway
{
    private static readonly ConcurrentDictionary<Guid, Halfway> All = new();

    public TaskCompletionSource<Change> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource GoOn { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Done as soon as the call is in the server, and <see cref="HungUp"/> will tell.</summary>
    public TaskCompletionSource Arrived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Done as soon as the server knows that the phone is gone.</summary>
    public TaskCompletionSource HungUp { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<bool> HasStarted() => Task.FromResult(Started.Task.IsCompleted);

    /// <summary>Instead of waiting.</summary>
    public Func<Change, Task>? Do { get; init; }

    public int Runs;

    /// <summary>For the change with this request id. Without it nothing happens between the steps.</summary>
    public static Halfway Of(StepRequest request, Func<Change, Task>? instead = null) => All[request.RequestId] = new() { Do = instead };

    public static Halfway? Find(StepRequest request) => All.GetValueOrDefault(request.RequestId);
}

public sealed class StepService(ChangeHandler changes) : PlayerServiceBase<IStepService>(changes), IStepService
{
    public async UnaryResult<StepReply> TwoSteps(StepRequest request)
    {
        var halfway = Halfway.Find(request);
        await using var told = Cancel.Register(() => halfway?.HungUp.TrySetResult());
        halfway?.Arrived.TrySetResult();
        return await ChangeAsync("Test.TwoSteps", request, change => RunAsync(change, halfway));
    }

    /// <summary>The same for a job.</summary>
    public static async Task<StepReply> RunAsync(Change change, Halfway? halfway)
    {
        await AddAsync(change, 1);
        if (halfway is not null)
        {
            Interlocked.Increment(ref halfway.Runs);
            halfway.Started.TrySetResult(change);
            await (halfway.Do is { } instead ? instead(change) : halfway.GoOn.Task);
        }
        return new() { Rank = await AddAsync(change, 10) };
    }

    private static async Task<int> AddAsync(Change change, int rank)
    {
        await using var add = change.Command("UPDATE players SET rank = rank + @rank WHERE id = @me RETURNING rank");
        add.Parameters.AddWithValue("rank", rank);
        return (int)(await add.ExecuteScalarAsync(change.Cancel))!;
    }
}
