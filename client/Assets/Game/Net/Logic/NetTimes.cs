using System;

namespace Game.Net
{
    /// <summary>
    /// How long the app waits for the network. They hang together: a connection that died without a word must be found out within
    /// one try. Otherwise it stays in use, and every Retry goes into it again.
    /// </summary>
    public static class NetTimes
    {
        /// <summary>One try. The server itself gives up after 10 seconds at most (server/README.md, "Lock order").</summary>
        public static readonly TimeSpan OneTry = TimeSpan.FromSeconds(10);

        /// <summary>No new try after this long: a player who waits in front of a dead line wants to know it.</summary>
        public static readonly TimeSpan Patience = TimeSpan.FromSeconds(12);

        /// <summary>For a new connection.</summary>
        public static readonly TimeSpan Connect = TimeSpan.FromSeconds(5);

        /// <summary>While a call waits for its answer, the app asks this often whether the other side is still there.</summary>
        public static readonly TimeSpan Ping = TimeSpan.FromSeconds(3);

        /// <summary>No answer to that for so long: the connection is closed, and the next try makes a new one.</summary>
        public static readonly TimeSpan PingAnswer = TimeSpan.FromSeconds(4);
    }
}
