using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.Battles;

/// <summary>
/// One check for each player at a time, and one for the same finish however often it is sent. A check goes on when the line
/// breaks, because the app sends the same again: that one waits for the check, or finds its verdict here for a minute.
/// Only for calls that hold ReplayRoom.ForPlayerAsync, so no two of one player are in here together.
/// </summary>
public sealed class ChecksUnderWay(IOptions<BattleSettings> settings)
{
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<Guid, Check> _ofPlayer = new();

    /// <param name="finish">What was sent, without the request id.</param>
    /// <param name="check">Runs without the call: nothing in it may belong to the call.</param>
    public async Task<Verdict> JoinOrBeginAsync(Guid player, string finish, Func<Task<Verdict>> check, CancellationToken cancel)
    {
        if (_ofPlayer.TryGetValue(player, out var other))
        {
            if (other.Finish == finish && !other.Verdict.IsFaulted) return await other.Verdict.WaitAsync(cancel);
            try
            {
                await other.Verdict.WaitAsync(TimeSpan.FromSeconds(settings.Value.ReplayWaitSeconds), cancel);
            }
            catch (TimeoutException)
            {
                throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
            }
            catch (Exception) when (other.Verdict.IsFaulted)
            {
                // It is over, and whoever sent it was told.
            }
        }
        var mine = new Check(finish, Task.Run(check, CancellationToken.None));
        _ofPlayer[player] = mine;
        _ = ForgetAsync(player, mine);
        return await mine.Verdict.WaitAsync(cancel);
    }

    private async Task ForgetAsync(Guid player, Check check)
    {
        await ((Task)check.Verdict).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); // an error that nobody waits for is seen here
        if (check.Verdict.IsCompletedSuccessfully) await Task.Delay(Kept);
        _ofPlayer.TryRemove(new(player, check));
    }

    private sealed class Check(string finish, Task<Verdict> verdict)
    {
        public string Finish { get; } = finish;

        public Task<Verdict> Verdict { get; } = verdict;
    }
}
