using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Summon;

public sealed class SummonService(
    NpgsqlDataSource database, ChangeHandler changes, SummonBook book, SummonDice dice, PlayerBox box, IMissionReports missions, PlayerAccess access, TimeProvider clock)
    : PlayerServiceBase<ISummonService>(changes), ISummonService
{
    private const int PullsOnAPage = 50;

    public async UnaryResult<GetBannersReply> GetBanners()
    {
        var now = clock.GetUtcNow();
        var state = await StateAsync();
        return new() { NowMs = now.ToUnixTimeMilliseconds(), Banners = [.. book.Open(now).Select(banner => SummonReplies.Info(banner, state))] };
    }

    public async UnaryResult<BannerPage> GetBanner(GetBannerRequest request)
    {
        var now = clock.GetUtcNow();
        var banner = book.Find(request.BannerId, now);
        return new() { NowMs = now.ToUnixTimeMilliseconds(), Info = SummonReplies.Info(banner, await StateAsync()), Rows = SummonReplies.Rows(banner) };
    }

    [Switch(Banner = nameof(PullRequest.BannerId)), Asks(Feature.PaidPull)]
    public async UnaryResult<PullReply> Pull(PullRequest request) => await ChangeAsync("Summon.Pull", request, async change =>
    {
        // Looked at only now: a request may have waited for the player's lock while the banner ended.
        var now = clock.GetUtcNow();
        var banner = book.Find(request.BannerId, now);
        if (request.Version != banner.Version) throw Refused(SummonErrorCodes.BannerChanged);

        var counters = (await StateAsync(change)).Of(banner);
        // Else somebody pays for a guarantee that their other phone has just used up.
        if (request.SeenPulls != counters.Pulls) throw Refused(SummonErrorCodes.CountersMoved);
        var price = request.Multi ? banner.Row.CrystalsMulti : banner.Row.CrystalsSingle;
        await access.NeedPullAsync(change, price); // age and country, when bought crystals would be spent
        var result = banner.Rules.Pull(counters, request.Multi ? banner.Row.MultiCount : 1, dice.Below);
        await missions.ReportAsync(change, MissionKinds.Summoned, result.Results.Count);
        var received = await box.ExchangeAsync(change, request, "Summon.Pull",
            [new(WalletItems.Crystals, price)],
            [.. result.Results.Select(pulled => book.GiftOf(banner, pulled.Id, dice))]);
        await SummonStore.SaveAsync(change, request, banner, result, now);
        return new PullReply { Pulls = [.. result.Results.Select(SummonReplies.One)], Received = received, Counters = SummonReplies.Counters(result.After) };
    });

    [Switch(Banner = nameof(ChooseRequest.BannerId))]
    public async UnaryResult<ChooseReply> Choose(ChooseRequest request) => await ChangeAsync("Summon.Choose", request, async change =>
    {
        var now = clock.GetUtcNow();
        var banner = book.Find(request.BannerId, now);
        if (banner.Terms.ChoiceAfter is null) throw Refused(SummonErrorCodes.NoChoice);

        var state = await StateAsync(change);
        var counters = state.Of(banner);
        if (state.ChoiceTaken) throw Refused(SummonErrorCodes.ChoiceTaken);
        if (!banner.Rules.CanChoose(counters, alreadyChosen: false)) throw Refused(SummonErrorCodes.ChoiceTooEarly);
        if (!banner.Row.Pool.Contains(request.Id, StringComparer.Ordinal)) throw Refused(SummonErrorCodes.NotInPool);

        banner.Rules.Choose(counters, state.ChoiceTaken, request.Id);
        await SummonStore.SaveChoiceAsync(change, request, banner, counters, request.Id, now);
        return new ChooseReply { Received = await box.GiveAsync(change, request, "Summon.Choose", [book.GiftOf(banner, request.Id, dice)]) };
    });

    public async UnaryResult<GetPullsReply> GetPulls(GetPullsRequest request) => request.Before < 0
        ? throw RefusedException.BadRequest()
        : await SummonStore.PageAsync(database, PlayerId, request.Before, PullsOnAPage, Cancel);

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private static async Task<SummonState> StateAsync(Change change)
    {
        await using var read = change.Command(SummonStore.ReadState);
        return await SummonStore.StateAsync(read, change.Cancel);
    }

    /// <summary>For the pages, without a lock.</summary>
    private async Task<SummonState> StateAsync()
    {
        await using var read = database.CreateCommand(SummonStore.ReadState);
        read.Parameters.AddWithValue("me", PlayerId);
        return await SummonStore.StateAsync(read, Cancel);
    }
}
