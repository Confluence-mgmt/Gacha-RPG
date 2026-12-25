using Game.Server.Hosting;

namespace Game.Server.Wallet;

internal sealed class WalletFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<PlayerWallet>();
        services.AddHostedService<LedgerProof>();
    }
}
