using System;
using System.Threading.Tasks;

namespace Game.Menu
{
    /// <summary>Something without which no menu can stand there. When it cannot be read the player is asked, and it is read again as often as he wants: never a portal that turns for ever.</summary>
    public static class Reading
    {
        /// <summary>Something that this scene needs is not there yet, or could not be read: then the glass needs a bridge.</summary>
        public static bool IsMissing(params Task[] what)
        {
            foreach (var one in what)
                if (one.Status != TaskStatus.RanToCompletion) return true;
            return false;
        }

        /// <param name="read">Begins anew each time.</param>
        /// <param name="ask">Says what is wrong, and is done when he wants it tried again.</param>
        /// <param name="isGone">The scene is gone, so nobody can be asked.</param>
        public static async Task<T?> UntilItIsThere<T>(Func<Task<T>> read, Func<Exception, Task> ask, Func<bool> isGone) where T : class
        {
            while (!isGone())
            {
                Exception why;
                try { return await read(); }
                catch (Exception e) { why = e; }
                if (!isGone()) await ask(why);
            }
            return null;
        }
    }
}
