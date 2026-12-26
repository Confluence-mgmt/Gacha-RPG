using System;

namespace Game.Impact
{
    /// <summary>Whatever is only beside the fight must never stop it: when making it fails, it is taken back, said, and the fight goes on.</summary>
    internal static class Beside
    {
        /// <param name="takeBack">Undoes whatever was made until then. It may find half of it.</param>
        /// <returns>False: it is not there.</returns>
        public static bool TryMake(Action make, Action takeBack, Action<Exception> say)
        {
            try
            {
                make();
                return true;
            }
            catch (Exception e) { say(e); }
            try { takeBack(); }
            catch (Exception e) { say(e); }
            return false;
        }
    }
}
