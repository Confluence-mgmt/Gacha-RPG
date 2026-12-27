using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Contracts;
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
        /// line brings him back. These two times are the second net, for a connection that still answers while the room does not. A scene that loads for long is silence too, so they have patience. And not many
        /// questions at once: MagicOnion takes only the answer to the newest one (StreamingHubClientHeartbeatManager.cs, 7.12.0), so
        /// a line whose answers need longer than the interval would be cut although it is well. The server asks by itself, often enough for a sign of life.
        /// </summary>
        public static StreamingHubClientOptions Patience { get; } =
            StreamingHubClientOptions.CreateWithDefault().WithClientHeartbeatInterval(TimeSpan.FromSeconds(4)).WithClientHeartbeatTimeout(TimeSpan.FromSeconds(10));

        /// <summary>
        /// Connects, once. A live connection cannot renew a session that is over, so an ordinary question goes first: that one can.
        /// What comes out as RpcException: ServerFaults. In Unity, called from the main thread, the receiver hears everything there.
        /// </summary>
        public static async Task<THub> ConnectAsync<THub, TReceiver>(this GameConnection server, TReceiver receiver, CancellationToken stop = default)
            where THub : IStreamingHub<THub, TReceiver>
        {
            await server.Service<IPlayerService>().WithCancellationToken(stop).GetState();
            return await StreamingHubClient.ConnectAsync<THub, TReceiver>(server, receiver, Patience, MagicOnionClients.StreamingHubClientFactoryProvider, stop);
        }
    }
}
