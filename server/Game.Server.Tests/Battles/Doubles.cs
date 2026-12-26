using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Tests.Equipment;
using Game.Server.Tests.Growth;
using Game.Server.Wallet;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests.Battles;

/// <summary>What the seams do for one player. Nobody else sees it, so tests do not disturb each other.</summary>
internal sealed class Knobs
{
    private static readonly ConcurrentDictionary<Guid, Knobs> All = new();

    public static Knobs Of(Guid player) => All.GetOrAdd(player, _ => new());

    public string Closed { get; set; } = "";
    /// <summary>Points of energy, as a real server takes them, and not gold.</summary>
    public bool RealEnergy { get; set; }
    public bool ReportFails { get; set; }
    public IReadOnlyList<Gift> Drops { get; set; } = [Gift.Goods("ma_tooth", 3)];
    /// <summary>What a goal gives with the win.</summary>
    public IReadOnlyList<Gift> Rewards { get; set; } = [Gift.Goods("crystals", 5)];
    public int UnitXp { get; set; } = 130;

    /// <summary>With the runs that were taken back.</summary>
    public ConcurrentQueue<WonBattle> Wins { get; } = new();
}

internal sealed class DoublesFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<IStageCost, GoldCost>();
        services.AddScoped<IStageGate, TestGate>();
        services.AddScoped<IStageDrops, TestDrops>();
        services.AddScoped<IWinReport, TestReport>();
        services.AddScoped<IUnitNumbers, TestNumbers>();
        services.AddScoped<IItemNumbers, TestNumbers>();
    }
}

/// <summary>A stage that costs nothing. For Progress/, whose tests are about the door and not about energy.</summary>
internal sealed class StandIns : IStageCost
{
    public Task<EnergyMove> TakeAsync(Change change, Guid token, Stage stage) => Task.FromResult(EnergyMove.None);

    public Task<EnergyMove> GiveBackAsync(Change change, Guid token) => Task.FromResult(EnergyMove.None);
}

/// <summary>Takes gold for energy: that is really in the database, and goes back with a change that fails.</summary>
internal sealed class GoldCost(PlayerWallet wallet, IPlayerEnergy energy) : IStageCost
{
    private sealed record Paying(Guid RequestId) : IChangeRequest;

    public async Task<EnergyMove> TakeAsync(Change change, Guid token, Stage stage)
    {
        if (Knobs.Of(change.PlayerId).RealEnergy) return Moved(await energy.SpendAsync(change, token, EnergyUse.Battle, stage.Energy));
        await wallet.TakeAsync(change, new Paying(token), "Test.Energy", new Amount("gold", stage.Energy));
        return new(stage.Energy, null);
    }

    public async Task<EnergyMove> GiveBackAsync(Change change, Guid token)
    {
        if (Knobs.Of(change.PlayerId).RealEnergy) return Moved(await energy.GiveBackAsync(change, token));
        // What was paid, and not what the stage costs today: it may be gone.
        await using var read = change.Command("SELECT -change FROM wallet_ledger WHERE player_id = @me AND request_id = @id AND reason = 'Test.Energy'");
        read.Parameters.AddWithValue("id", token);
        if (await read.ExecuteScalarAsync(change.Cancel) is not long back) return EnergyMove.None;
        await wallet.GiveAsync(change, new Paying(token), "Test.EnergyBack", new Amount("gold", back));
        return new((int)back, null);
    }

    private static EnergyMove Moved(EnergyMoved moved) => new(moved.Points, moved.Now);
}

internal sealed class TestGate : IStageGate
{
    public Task EnterAsync(Change change, Stage stage) => Knobs.Of(change.PlayerId).Closed == stage.Id
        ? throw new RefusedException(StatusCode.FailedPrecondition, "test_closed")
        : Task.CompletedTask;
}

internal sealed class TestDrops : IStageDrops
{
    public void NeedOdds(GameConfig config, Stage stage)
    {
    }

    public Task<StageWin> RollAsync(Change change, WonBattle won)
    {
        var knobs = Knobs.Of(change.PlayerId);
        return Task.FromResult(new StageWin(knobs.Drops, knobs.UnitXp));
    }
}

internal sealed class TestReport : IWinReport
{
    public Task<IReadOnlyList<Gift>> WonAsync(Change change, WonBattle won)
    {
        var knobs = Knobs.Of(change.PlayerId);
        knobs.Wins.Enqueue(won);
        return knobs.ReportFails ? throw new InvalidOperationException("test: the report fails") : Task.FromResult(knobs.Rewards);
    }
}

internal sealed class TestNumbers : IUnitNumbers, IItemNumbers
{
    private static readonly ItemWorkshop Workshop = new(EquipSamples.Rules,
    [
        new("eq_shield", 5, EquipType.Heal, new(700, 11, 23), 30_000, 0), new("eq_sword", 5, EquipType.Physical, new(13, 170, 3), 30_000, 0),
        .. EquipSamples.Kinds,
    ]);

    private static readonly Dictionary<string, UnitStats> Stats = new() { ["u_ace"] = new(60_000, 20_000, 3_000), ["u_mate"] = new(50_000, 16_000, 2_000) };

    public (UnitGrowth Rules, OwnedUnit Unit) Of(GameConfig config, BoxUnit unit) =>
        (GrowthSamples.Spec, new(unit.Id, new(unit.Unit, Game.Server.Growth.UnitTier.Awakened, UnitElement.Fire, Stats.GetValueOrDefault(unit.Unit) ?? new(1_000, 1_000, 100), "none", false), unit.State));

    public ItemWorkshop Of(GameConfig config) => Workshop;
}
