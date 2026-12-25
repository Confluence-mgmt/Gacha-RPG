using Game.Config;
using Game.Server.Battles;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Hosting;
using Game.Server.Social;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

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
        services.TryAddScoped<IAgeAnswer, NoAgeQuestion>();
        services.AddHostedService<CheckAtStart>();
    }

    /// <summary>Until T-062 keeps the answer.</summary>
    private sealed class NoAgeQuestion : IAgeAnswer
    {
        public Task<bool> IsGivenAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => Task.FromResult(true);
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
            if (scope.ServiceProvider.GetRequiredService<IAgeAnswer>() is NoAgeQuestion) log.LogWarning("Nothing keeps the answer to the age question yet. Its step is passed without one");
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
