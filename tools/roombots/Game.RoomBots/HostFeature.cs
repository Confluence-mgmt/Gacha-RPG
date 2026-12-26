using Game.Config;
using Game.RoomBots;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Game.ServerForBots;

/// <summary>
/// Found by the server like its own features. It opens two doors that /config had no keys for when the bots were written (T-055 brought them): from which age on people play together, and what unlocks when. The bots have both by their rows in
/// the database, so each door still asks it. Nobody has tried the bots without them yet.
/// The features are asked in the order of their full names, and the last one wins. So the namespace has to come after Game.Server and a dot.
/// </summary>
public sealed class HostFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new RoomTermsOf(config =>
            RoomTerms.From(config) is var terms && s.GetService<HoldSeats>() is { } hold ? terms with { Rules = terms.Rules with { HoldSeatMs = hold.Ms } } : terms));
        services.AddScoped(s => PrivacyTerms.From(s.GetRequiredService<GameConfig>(), s.GetRequiredService<DailyRules>()) with
        {
            Rows = [new(Feature.CoopWithStrangers, AgeBand.YoungTeen), new(Feature.ChatSigns, AgeBand.YoungTeen)],
        });
        services.AddScoped<IRoomGate, Gate>();
    }

    private sealed class Gate : IRoomGate
    {
        public async Task EnterAsync(Change change, Stage stage)
        {
            if (await WhyClosedAsync(change.Command, stage, change.Cancel) is { } why) throw new InvalidOperationException(why);
        }

        public async Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, Stage stage, CancellationToken cancel)
        {
            await using var ask = command("SELECT count(*) FROM progress_features WHERE player_id = @me AND feature IN ('Coop', 'GiantBosses')");
            return (long)(await ask.ExecuteScalarAsync(cancel))! == 2 ? null : "bots_locked";
        }
    }
}
