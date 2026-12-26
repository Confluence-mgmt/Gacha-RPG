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
        /// <summary>A line that is dead without a word is found out within these two together. How long the server waits before it lets auto fight or gives a seat away is its own matter.</summary>
        private static readonly TimeSpan Beat = TimeSpan.FromSeconds(2), Silence = TimeSpan.FromSeconds(4);

        /// <summary>
        /// Connects, once. A live connection cannot renew a session that is over, so an ordinary question goes first: that one can.
        /// What comes out as RpcException: ServerFaults. In Unity, called from the main thread, the receiver hears everything there.
        /// </summary>
        public static async Task<THub> ConnectAsync<THub, TReceiver>(this GameConnection server, TReceiver receiver, CancellationToken stop = default)
            where THub : IStreamingHub<THub, TReceiver>
        {
            await server.Service<IPlayerService>().WithCancellationToken(stop).GetState();
            var options = StreamingHubClientOptions.CreateWithDefault().WithClientHeartbeatInterval(Beat).WithClientHeartbeatTimeout(Silence);
            return await StreamingHubClient.ConnectAsync<THub, TReceiver>(server, receiver, options, MagicOnionClients.StreamingHubClientFactoryProvider, stop);
        }
    }
}
