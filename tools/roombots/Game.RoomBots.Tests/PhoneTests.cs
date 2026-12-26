using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.RoomBots.Tests;

/// <summary>A phone without a server: the test says what a server would. So one wrong word can be put in at will.</summary>
public sealed class PhoneTests : IDisposable
{
    private const int Second = SimInfo.TicksPerSecond;

    private static readonly BattleInput Tap = BattleInput.SetAuto(4, 0, 0, AutoSlot.Skill, AutoMode.Off);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("T-051-phone-");
    private readonly PhoneFacts _facts = new(Plan.Of(1, 0, 100).Bots[0]);
    private readonly RoomFightInfo _info;
    private readonly Battle _server;
    private readonly Phone _phone;

    public PhoneTests()
    {
        var config = Path.Combine(_folder.FullName, "config");
        Content.Write(config, isShort: true);
        _info = new() { Fight = Guid.NewGuid(), Stage = Content.Easy.Stage, Seed = 5, ConfigHash = "same", ArtsChain = new() { Ticks = 90, StepBp = 1_000, MostBp = 3_000 }, Units = [.. Content.Party.Select((unit, slot) => Unit(unit.Unit, slot))] };
        var game = ConfigLoader.Load(ConfigFiles.FromFolder(config));
        var rules = RulesFromConfig.Make(game);
        rules = rules with { Flow = rules.Flow with { ArtsChainTicks = 90, ArtsChainStepBp = 1_000, ArtsChainMaxBp = 3_000 } };
        var setup = SetupFromConfig.Make(game, _info.Stage, [.. _info.Units.Select(Fighters.ToSim)]);
        _info.StartHash = BattleFingerprint.Of(rules, setup, _info.Seed);
        _server = Battle.Create(rules, setup, _info.Seed);
        _phone = new(new(config, "same"), _facts);
    }

    private IRoomHubReceiver Screen => _phone;

    [Fact]
    public void TheSameHashIsCounted()
    {
        Screen.OnFight(_info);
        Say(Second, _server);
        Assert.Empty(_facts.Wrong);
        Assert.Equal((1, 1, Second), (_facts.Hashes, _facts.HashesDue, _facts.Played!.Tick));
        Assert.Equal(Tap, Assert.Single(_facts.Played.Inputs));
    }

    [Fact]
    public void OneWrongHashIsATruthFault()
    {
        Screen.OnFight(_info);
        Say(Second, _server, wrong: 1);
        Assert.Contains("another state after tick 30", Assert.Single(_facts.Wrong));
        Assert.Equal(0, _facts.Hashes);
    }

    [Fact]
    public void AnInputThatIsNotToldIsATruthFault()
    {
        Screen.OnFight(_info);
        Play(Second);
        Screen.OnSteps(new() { Tick = Second, Hash = _server.StateHash() });
        Assert.Single(_facts.Wrong);
    }

    [Fact]
    public void AMissingHashAndAnotherBeginningAreFaults()
    {
        Screen.OnFight(_info);
        Play(Second);
        Screen.OnSteps(new() { Tick = Second, Inputs = [Told] });
        Assert.Contains("no hash", Assert.Single(_facts.Wrong));
        _info.Seed++;
        Screen.OnFight(_info);
        Assert.Contains("another beginning", _facts.Wrong.Last());
    }

    /// <summary>A phone that has gone another way can be at the end before the server. It says so, and does not wait for a tick that never comes.</summary>
    [Fact]
    public void StepsAfterTheEndAreATruthFault()
    {
        Screen.OnFight(_info);
        while (_server.State.Outcome == BattleOutcome.Running) Say(_server.State.Tick + 3, _server);
        Screen.OnSteps(new() { Tick = _server.State.Tick + 3 });
        Assert.Contains(_facts.Wrong, what => what.Contains("over at tick", StringComparison.Ordinal));
    }

    /// <summary>What the phone saw itself, not what the server says.</summary>
    [Fact]
    public void TheEndIsThatOfItsOwnFight()
    {
        Screen.OnFight(_info);
        while (_server.State.Outcome == BattleOutcome.Running) Say(_server.State.Tick + 3, _server);
        Screen.OnResult(new() { Fight = _info.Fight, Outcome = RoomOutcome.Lost });
        Assert.Empty(_facts.Wrong);
        Assert.Equal((_server.State.Tick, _server.StateHash(), BattleOutcome.Victory), _facts.End);
        Assert.True(_facts.Played!.IsWhole);
    }

    public void Dispose()
    {
        _phone.DisposeAsync().AsTask().Wait();
        _folder.Delete(recursive: true);
    }

    private static RoomInput Told => new() { Tick = Tap.Tick, PlayerSlot = Tap.PlayerSlot, UnitSlot = Tap.UnitSlot, Action = (int)Tap.Action, Target = Tap.TargetSlot };

    private void Say(int tick, Battle server, ulong wrong = 0)
    {
        var from = server.State.Tick;
        Play(tick);
        var isDue = server.State.Outcome != BattleOutcome.Running || server.State.Tick / Second > from / Second;
        Screen.OnSteps(new() { Tick = server.State.Tick, Inputs = from < Tap.Tick && server.State.Tick >= Tap.Tick ? [Told] : [], Hash = isDue ? server.StateHash() + wrong : null });
    }

    private void Play(int tick)
    {
        while (_server.State.Tick < tick && _server.State.Outcome == BattleOutcome.Running) _server.Step(_server.State.Tick + 1 == Tap.Tick ? [Tap] : []);
    }

    private static BattleUnit Unit(string id, int slot) => new() { Id = slot, Unit = id, Tier = 2, MaxHealth = 100_000, Attack = 20_000, Defense = 5_000, Items = [null, null, null], Worn = [null, null, null], PlayerSlot = 0, UnitSlot = slot };
}
