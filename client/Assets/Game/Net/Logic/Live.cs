using System;
using System.Threading.Tasks;
using MagicOnion;

namespace Game.Net
{
    /// <summary>
    /// A live connection that was made (Hubs.ConnectAsync). Nobody gets the hub itself: whoever asks it something does so through AskAsync, and that has the time limit. So it
    /// cannot be forgotten, however the question is written.
    /// </summary>
    public sealed class Live<THub> where THub : class
    {
        private readonly THub _hub;
        private readonly Func<Task> _end, _gone;

        internal Live(THub hub, Func<Task> end, Func<Task> gone) => (_hub, _end, _gone) = (hub, end, gone);

        /// <summary>One question, with its answer or ServerFault.NoAnswer after as long as one try of an ordinary call.</summary>
        public Task<T> AskAsync<T>(Func<THub, Task<T>> ask) => Hubs.InTimeAsync(ask(_hub));

        public Task EndAsync() => _end();

        /// <summary>Ends when the line does, whoever ended it.</summary>
        public Task GoneAsync() => _gone();
    }

    public static class Live
    {
        public static Live<THub> Over<THub, TReceiver>(THub hub) where THub : class, IStreamingHub<THub, TReceiver> => new Live<THub>(hub, hub.DisposeAsync, hub.WaitForDisconnect);
    }
}
