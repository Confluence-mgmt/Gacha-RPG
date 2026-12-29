using System;
using System.Globalization;
using System.IO;

namespace Game.Home
{
    /// <summary>
    /// The last day on which this phone showed a player the login reward, in a small file for each player, which goes with the account. One that cannot be
    /// read counts as none, and a phone that cannot write asks again after the next start of the app.
    /// </summary>
    public sealed class LoginNotes
    {
        private readonly string _folder;
        private readonly Action<string> _report;

        public LoginNotes(string folder, Action<string> report) => (_folder, _report) = (folder, report);

        /// <summary>True: not shown on this day yet. From now on it is.</summary>
        public bool IsNew(Guid player, long day)
        {
            var file = Path.Combine(_folder, "login-" + player.ToString("N") + ".txt");
            var written = day.ToString(CultureInfo.InvariantCulture);
            try
            {
                if (File.Exists(file) && File.ReadAllText(file) == written) return false;
                Directory.CreateDirectory(_folder);
                File.WriteAllText(file, written);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("the day of the login reward: " + e.GetType().Name); }
            return true;
        }
    }
}
