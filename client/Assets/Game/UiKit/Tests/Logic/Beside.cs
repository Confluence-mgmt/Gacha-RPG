using System;
using System.Threading.Tasks;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Work that needs nothing of Unity's own thread and goes on beside it: packing a picture and writing its files, while the next one is set up. One piece
    /// at a time and in their order, so two never write into the same folder and memory holds no more than two. What breaks in there breaks the
    /// test all the same, at the next Add or at End. Whoever starts one ends it in the same test: only then its files are there.
    /// </summary>
    public sealed class Beside
    {
        private readonly TimeSpan _patience;
        private Task? _open;

        /// <param name="patience">It is a computation without an end of its own to wait for. Nothing: two minutes, as good as never.</param>
        public Beside(TimeSpan? patience = null) => _patience = patience ?? TimeSpan.FromMinutes(2);

        public void Add(Action work)
        {
            End();
            _open = Task.Run(work);
        }

        /// <summary>Waits until all is done.</summary>
        public void End()
        {
            var open = _open;
            _open = null;
            if (open == null) return;
            if (Task.WaitAny(new[] { open }, _patience) < 0) throw new TimeoutException("the files of a picture were not written in " + _patience.TotalSeconds + " seconds");
            open.GetAwaiter().GetResult(); // its own fault, not one wrapped into another
        }
    }
}
