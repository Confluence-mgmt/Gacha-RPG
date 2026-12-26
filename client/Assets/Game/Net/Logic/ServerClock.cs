using System;
using System.Diagnostics;

namespace Game.Net
{
    /// <summary>
    /// The server's time, going on by itself from one answer. It does not look at the phone's clock, which the player can turn.
    /// While a phone sleeps it can stand still, so ask the server again when the app comes back.
    /// </summary>
    public sealed class ServerClock
    {
        private readonly long _serverMs;
        private readonly Func<TimeSpan> _since;

        public ServerClock(long serverTimeMs, Func<TimeSpan>? since = null)
        {
            _serverMs = serverTimeMs;
            var watch = Stopwatch.StartNew();
            _since = since ?? (() => watch.Elapsed);
        }

        /// <summary>UTC.</summary>
        public DateTimeOffset Now => DateTimeOffset.FromUnixTimeMilliseconds(_serverMs + (long)_since().TotalMilliseconds);
    }
}
