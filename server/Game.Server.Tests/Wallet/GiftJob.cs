using Game.Config;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Game.Server.Tests;

/// <summary>A nightly job that rewards players, the way server/README.md says. Every server runs it.</summary>
public sealed class GiftJob(IServiceScopeFactory scopes, ChangeHandler changes) : BackgroundService
{
    public async Task RunOnceAsync(string job, DateOnly day, IEnumerable<Guid> players, CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var wallet = scope.ServiceProvider.GetRequiredService<PlayerWallet>();
        foreach (var player in players)
            await changes.RunForJobAsync(job, day, player, (change, request) =>
                wallet.GiveAsync(change, request, job, new Amount(WalletItems.Crystals, 100)), cancel);
    }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.CompletedTask;
}
