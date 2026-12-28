using System.Security.Cryptography;
using Game.Config;
using Game.Contracts;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion;
using MagicOnion.Client;

namespace Game.Playtest.Robot;

/// <summary>What the server says a player has, in a few numbers.</summary>
public sealed record Note(string Secret, Guid Player, string Won, int Units, int Items, long Crystals, int Pulls, int Energy);

/// <summary>One phone. It asks what the app asks and plays the fight itself with the sim, as the app does. It knows nothing but what the server tells it.</summary>
public sealed class Player : IDisposable
{
    private readonly GrpcChannel _channel;
    private readonly GameConfig _config;
    private readonly byte[] _secret;
    private CallOptions? _session;

    /// <param name="secret">Null: a new phone.</param>
    public Player(string address, GameConfig config, string? secret = null)
    {
        _channel = GrpcChannel.ForAddress(address, new() { DisposeHttpClient = true, HttpHandler = new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(5) } });
        (_config, _secret) = (config, secret == null ? RandomNumberGenerator.GetBytes(32) : Convert.FromBase64String(secret));
    }

    public Guid Id { get; private set; }

    public void Dispose() => _channel.Dispose();

    public async Task<T> ServiceAsync<T>() where T : IService<T>
    {
        if (_session is not { } session)
        {
            var login = await MagicOnionClient.Create<IAccountService>(_channel).Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = _secret });
            Id = login.PlayerId;
            _session = session = new(new() { { "authorization", "Bearer " + login.SessionToken } });
        }
        return MagicOnionClient.Create<T>(_channel).WithOptions(session.WithDeadline(DateTime.UtcNow.AddSeconds(30)));
    }

    /// <summary>The first session up to a won fight of the story, with every step that the app makes.</summary>
    public async Task PlayAsync()
    {
        await (await ServiceAsync<IPrivacyService>()).AnswerAge(new() { RequestId = Guid.NewGuid(), Year = 1990, Month = 6, Salt = RandomNumberGenerator.GetBytes(32) });
        await (await ServiceAsync<IDailyService>()).Open(new() { RequestId = Guid.NewGuid() });
        var now = (await (await ServiceAsync<IProgressService>()).Open(new() { RequestId = Guid.NewGuid() })).Progress;
        while (now.Session.Step != SessionStep.Grow)
        {
            var progress = await ServiceAsync<IProgressService>();
            switch (now.Session.Step)
            {
                case SessionStep.Starter:
                    now = (await progress.ChooseStarter(new() { RequestId = Guid.NewGuid(), Seen = now.Session.Seen, Unit = now.Session.Starters[0] })).Progress;
                    break;
                case SessionStep.FreeSummon:
                    var free = now.Session.Free!;
                    var isTeam = free.Drawn.Select(one => one.Id).Append(now.Session.Starter!).Distinct().Count() >= 4;
                    now = free.Drawn.Length > 0 && !free.Lost && (isTeam || free.RedrawsLeft == 0)
                        ? (await progress.KeepFree(new() { RequestId = Guid.NewGuid(), Seen = now.Session.Seen })).Progress
                        : (await progress.DrawFree(new() { RequestId = Guid.NewGuid(), Seen = now.Session.Seen })).Progress;
                    break;
                case SessionStep.FirstStages:
                    await WinAsync(now.Next.Stage!);
                    now = await (await ServiceAsync<IProgressService>()).GetProgress();
                    break;
                default:
                    now = (await progress.PassStep(new() { RequestId = Guid.NewGuid(), Seen = now.Session.Seen, Step = now.Session.Step })).Progress;
                    break;
            }
        }
    }

    /// <summary>Nobody touches the screen: auto does what it does on a new unit. It takes as long as on a phone, because the server believes nothing faster.</summary>
    private async Task WinAsync(string stage)
    {
        var box = await (await ServiceAsync<IBoxService>()).GetBox();
        var team = box.Units.DistinctBy(unit => unit.Unit).Take(4).Select(unit => unit.Id).ToArray();
        var hash = (await (await ServiceAsync<IPlayerService>()).GetConfigVersion()).ContentHash;
        var info = await (await ServiceAsync<IBattleService>()).StartBattle(new() { RequestId = Guid.NewGuid(), Stage = stage, Units = team, ConfigHash = hash, SimVersion = SimInfo.Version });
        var began = DateTime.UtcNow;
        var battle = Battle.Create(RulesFromConfig.Make(_config), SetupFromConfig.Make(_config, info.Stage, [.. info.Units.Select(Fighter)]), info.Seed);
        while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
        if (battle.State.Outcome != BattleOutcome.Victory) throw new InvalidOperationException($"{stage} was lost");
        var end = began.AddSeconds((battle.State.Tick / 30.0) + 2);
        if (end > DateTime.UtcNow) await Task.Delay(end - DateTime.UtcNow);
        var reply = await (await ServiceAsync<IBattleService>()).FinishBattle(new()
        {
            RequestId = Guid.NewGuid(),
            Token = info.Token,
            Won = true,
            Ticks = battle.State.Tick,
            EndHash = battle.StateHash(),
            AppVersion = "robot",
        });
        if (reply.Result != BattleResult.Won) throw new InvalidOperationException($"{stage}: the server says {reply.Result}");
    }

    /// <summary>As the app does it: Quests/Logic.</summary>
    private static PlayerUnit Fighter(BattleUnit unit) => new()
    {
        UnitId = unit.Unit,
        Tier = (Tier)unit.Tier,
        MaxHealth = unit.MaxHealth,
        Attack = unit.Attack,
        Defense = unit.Defense,
        Equipment = unit.Items,
        Worn = [.. unit.Worn.Select(item => item is null ? null : new ItemPower(item.StrengthBp, item.PowerBp, item.CooldownMs))],
        PlayerSlot = unit.PlayerSlot,
        UnitSlot = unit.UnitSlot,
        Auto = unit.Auto is not { } auto ? new() : new()
        {
            Modes = [.. auto.Modes.Select(mode => (AutoMode)mode)],
            Arts = (Sim.AutoArts?)auto.Arts,
            Rules = [.. auto.Rules.Select(rule => new AutoRule { Condition = (Sim.AutoCondition)rule.Condition, Value = rule.Value, Action = (ActionSlot)rule.Action })],
        },
    };

    /// <summary>Everything that lies in the mail.</summary>
    /// <returns>How many mails.</returns>
    public async Task<int> TakeGiftsAsync()
    {
        for (var taken = 0; ;)
        {
            var mail = (await (await ServiceAsync<IBoxService>()).GetMail(new())).Mail;
            if (mail.Length == 0) return taken;
            var reply = await (await ServiceAsync<IBoxService>()).ClaimMail(new() { RequestId = Guid.NewGuid(), MailIds = [.. mail.Select(one => one.Id).Take(ClaimMailRequest.Most)] });
            if (reply.Left.Length > 0) throw new InvalidOperationException($"mail stays: {reply.Left[0].Why}");
            taken += mail.Length;
        }
    }

    public async Task PullAsync()
    {
        var banner = (await (await ServiceAsync<ISummonService>()).GetBanners()).Banners.FirstOrDefault() ?? throw new InvalidOperationException("no banner is open");
        var pulled = await (await ServiceAsync<ISummonService>()).Pull(new() { RequestId = Guid.NewGuid(), BannerId = banner.Id, Version = banner.Version, SeenPulls = banner.Counters.Pulls });
        if (pulled.Pulls.Length != 1) throw new InvalidOperationException($"{pulled.Pulls.Length} came out of one pull");
    }

    public async Task<Note> LookAsync()
    {
        var box = await (await ServiceAsync<IBoxService>()).GetBox();
        var progress = await (await ServiceAsync<IProgressService>()).GetProgress();
        var wallet = await (await ServiceAsync<IWalletService>()).GetWallet();
        var banners = (await (await ServiceAsync<ISummonService>()).GetBanners()).Banners;
        var energy = (await (await ServiceAsync<IDailyService>()).GetDaily()).Energy;
        return new(Convert.ToBase64String(_secret), Id, string.Join(' ', progress.Stages.Where(stage => stage.Won).Select(stage => stage.Id)), box.Units.Length, box.Items.Length,
            wallet.CrystalsPaid + wallet.CrystalsFree, banners.Sum(banner => banner.Counters.Pulls), energy.Points);
    }
}
