using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Client;

namespace Game.Net
{
    /// <summary>The live connections: rooms and the search for people. They go through the same GameConnection, which gives them the session.</summary>
    public static class Hubs
    {
        /// <summary>
        /// On the phone a line that is dead without a word is found out by its connection, after about 7 seconds (GameNet: NetTimes.Ping and PingAnswer).
        /// That is sooner than the server gives it up (10 seconds, PhoneSilentMs), and meant so: after 3 seconds auto plays for him, and a new
        /// line brings him back. These two times are the second net, for a connection that still answers while MagicOnion at the other end does not. The third is InTimeAsync: both answer, and the room does not. A scene that loads for long is silence too, so they have patience. And not many
        /// questions at once: MagicOnion takes only the answer to the newest one (StreamingHubClientHeartbeatManager.cs, 7.12.0), so
        /// a line whose answers need longer than the interval would be cut although it is well. The server asks by itself, often enough for a sign of life.
        /// </summary>
        public static StreamingHubClientOptions Patience { get; } =
            StreamingHubClientOptions.CreateWithDefault().WithClientHeartbeatInterval(TimeSpan.FromSeconds(4)).WithClientHeartbeatTimeout(TimeSpan.FromSeconds(10));

        /// <summary>
        /// Connects, once. A live connection cannot renew a session that is over, so an ordinary question goes first: that one can.
        /// What comes out as RpcException: ServerFaults. In Unity, called from the main thread, the receiver hears everything there.
        /// </summary>
        public static async Task<Live<THub>> ConnectAsync<THub, TReceiver>(this GameConnection server, TReceiver receiver, CancellationToken stop = default)
            where THub : class, IStreamingHub<THub, TReceiver>
        {
            await server.Service<IPlayerService>().WithCancellationToken(stop).GetState();
            // Not disposed: the connection may still look at it.
            var given = CancellationTokenSource.CreateLinkedTokenSource(stop);
            try
            {
                return Live.Over<THub, TReceiver>(await InTimeAsync(StreamingHubClient.ConnectAsync<THub, TReceiver>(server, receiver, Patience, MagicOnionClients.StreamingHubClientFactoryProvider, given.Token), late => late.DisposeAsync()));
            }
            catch (RpcException e) when (e.StatusCode == StatusCode.DeadlineExceeded)
            {
                given.Cancel(); // or it would stay open, and the player has only one
                throw;
            }
        }

        /// <summary>Time passes. A test has its own.</summary>
        public static Func<TimeSpan, Task> Pause { get; set; } = time => Task.Delay(time);

        /// <summary>
        /// Whatever is asked over a live connection is asked through this: Live.AskAsync. An ordinary call has its time limit from GameConnection, here nobody else gives one: the beats of
        /// Patience only show that the line is alive, and they go on when the server never answers the question. Then this ends like a call without an answer
        /// (ServerFault.NoAnswer), after as long as one try of those. Whether it happened nobody knows: the way back shows it.
        /// </summary>
        /// <param name="late">What becomes of an answer that comes all the same.</param>
        public static Task<T> InTimeAsync<T>(Task<T> asked, Func<T, Task>? late = null)
        {
            if (asked.IsCompleted) return asked;
            // Whoever is first decides, and at once where it happens: each way over the main thread costs a picture, and a tap in a fight waits for this.
            var ends = new TaskCompletionSource<T>();
            asked.ContinueWith(it =>
            {
                if (it.Status == TaskStatus.RanToCompletion)
                {
                    if (!ends.TrySetResult(it.Result) && late != null) _ = ForgetAsync(late(it.Result));
                }
                else if (it.IsCanceled) ends.TrySetCanceled();
                else if (it.Exception is { } fault) ends.TrySetException(fault.InnerExceptions); // looked at, also when nobody waits for it any more
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            Pause(NetTimes.OneTry).ContinueWith(_ => ends.TrySetException(new RpcException(new Status(StatusCode.DeadlineExceeded, "No answer, although the line is alive."))),
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return ends.Task;
        }

        private static async Task ForgetAsync(Task ends)
        {
            try { await ends; }
            catch (Exception) { } // nobody waits for it any more
        }
    }
}
