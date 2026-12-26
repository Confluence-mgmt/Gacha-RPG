using System;
using System.Globalization;

namespace Game.Menu
{
    /// <summary>Numbers and times as every screen writes them. The same on every phone, whatever its language.</summary>
    public static class Written
    {
        /// <summary>184,250</summary>
        public static string Number(long number) => number.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>01:41. The second in which it comes still says 00:01, never 00:00.</summary>
        public static string Clock(TimeSpan left)
        {
            var seconds = Math.Max(0, (long)Math.Ceiling(left.TotalSeconds));
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", seconds / 60, seconds % 60);
        }
    }
}
