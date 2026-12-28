using System.Reflection;
using Game.Playtest;
using Game.Server.Tests;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

[CollectionDefinition(Name)]
public sealed class RobotDays : ICollectionFixture<PostgresFixture>
{
    public const string Name = "robot";
}

[Collection(RobotDays.Name)]
public sealed class FirstDaysTests(PostgresFixture postgres, ITestOutputHelper output)
{
    [Fact]
    public async Task EveryButtonOnce()
    {
        var file = Environment.GetEnvironmentVariable("ROBOT_LOG") is { } path ? new StreamWriter(path) { AutoFlush = true } : null;
        void Log(string line) { output.WriteLine(line); file?.WriteLine(line); }
        await using var world = await World.StartAsync(postgres);
        await OneThread.RunAsync(() =>
        {
            using var box = new PhoneCase();
            using var phone = new Phone(world, box);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            phone.Start();
            phone.FirstSession();
            Log($"first session {watch.Elapsed.TotalSeconds:0.0} s real, {phone.Seconds / 60:0.0} min");
            var walker = new Walker(phone, Log);
            walker.Walk(3000, TimeSpan.FromSeconds(60));
            Log($"{walker.Presses} presses, {walker.Pages.Count} pages, {watch.Elapsed.TotalSeconds:0.0} s, {phone.Seconds / 60:0.0} min played");
            foreach (var p in phone.Problems) Log("problem " + p);
            foreach (var p in world.Wrong.Said) Log("server " + p);
            foreach (var f in walker.Finds) Log("FIND " + f);
        });
    }
}
