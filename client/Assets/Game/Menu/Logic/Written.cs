using System;
using System.Globalization;

namespace Game.Menu
{
    /// <summary>Numbers and times as every screen writes them. The same on every phone, whatever its language.</summary>
    public static class Written
    {
        /// <summary>184,250</summary>
        public static string Number(long number) => number.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>The same, and from "most" on in short, never more than there is: 123K, 1.2M, 12M. For a place that does not grow.</summary>
        public static string Number(long number, long most)
        {
            if (number < most) return Number(number);
            var (one, letter) = number < 1_000_000 ? (1_000L, "K") : number < 1_000_000_000 ? (1_000_000L, "M") : (1_000_000_000L, "B");
            var tenths = number / (one / 10);
            return (tenths < 100 && tenths % 10 != 0 ? string.Format(CultureInfo.InvariantCulture, "{0}.{1}", tenths / 10, tenths % 10) : Number(tenths / 10)) + letter;
        }

        /// <summary>The seconds that Clock shows.</summary>
        public static long Seconds(TimeSpan left) => Math.Max(0, (long)Math.Ceiling(left.TotalSeconds));

        /// <summary>01:41. The second in which it comes still says 00:01, never 00:00.</summary>
        public static string Clock(TimeSpan left)
        {
            var seconds = Seconds(left);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", seconds / 60, seconds % 60);
        }
    }
}
