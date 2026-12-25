using Game.Config;
using Game.Server.Battles;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Social;

namespace Game.Server.Progress;

internal sealed class ProgressFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(new ProgressTermsOf(ProgressTerms.From));
        services.AddSingleton<ProgressContents>();
        services.AddScoped<ProgressStore>();
        services.AddScoped<PlayerProgress>();
        services.AddScoped<IPlayerUnlocks>(s => s.GetRequiredService<PlayerProgress>());
        services.AddScoped<StageEntry>();
        services.AddScoped<IStageGate>(s => s.GetRequiredService<StageEntry>());
        services.AddSingleton<EventRelease>();
        services.AddSingleton<IStageRelease>(s => s.GetRequiredService<EventRelease>());
        services.AddScoped<IWinReport, StageWins>();
        services.AddScoped<IChaptersWon, StoryChapters>();
        services.AddScoped<IStageWinners, StageWinners>();
        services.AddScoped<SavedAge>();
        services.AddScoped<IAgeAnswer>(s => s.GetRequiredService<SavedAge>());
        services.AddPlayerTables(ProgressTables.All);
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>What is not in the config yet keeps the story closed. What is there and wrong keeps the server from starting.</summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, ProgressContents contents, ILogger<ProgressFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var content = contents.Of(scope.ServiceProvider.GetRequiredService<GameConfig>());
            if (content.Problem is { } problem) throw new InvalidOperationException($"The config of the story does not fit together: {problem.Message}", problem);
            if (content.Missing.Count > 0) log.LogError("The story is closed and no battle begins, because the config does not have: {Missing}", string.Join("; ", content.Missing));
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
