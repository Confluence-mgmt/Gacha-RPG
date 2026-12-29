using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Game.App
{
    /// <summary>Opens the private folder of the app, and brings what older versions left in the public one. PhoneFolder knows where both are.</summary>
    public static class PrivateFolder
    {
        /// <summary>
        /// Instead of a folder that is not there. Nothing can be made below it, on Android and on iOS, so the app goes on as on a full phone:
        /// it remembers as long as it runs. Never the public folder instead.
        /// </summary>
        public const string Nowhere = "/dev/null/kept";

        /// <summary>
        /// What is done with, a line each. "all" and the old folder: every file of it was brought. By folder, for Unity may name another one while the storage is
        /// away. "account": the account is gone, and with it whatever of it lies in any old folder, also in one that comes back only later. "band": the age band
        /// too. From then on what lies there is only a copy that would not go, or put there by somebody else.
        /// </summary>
        public const string Moved = "moved-in.txt";

        /// <summary>Whatever does not have its right name yet: the app ended while it was copied.</summary>
        private const string Unfinished = ".moving";

        /// <summary>All that the app keeps in its folder and that is the phone's. Those with .new are there when the app ended while it saved.</summary>
        public static readonly IReadOnlyList<string> OfThePhone = new[] { "comfort.json", "comfort.json.new", "battle-speed.txt", "battle-speed.txt.new", "cut-ins.json", "cut-ins.json.new", "house-server.txt" };

        /// <summary>All that is the account's. PhoneFolderTests.EveryPlaceIsOnTheList finds whoever forgets a new one.</summary>
        public static readonly IReadOnlyList<string> OfTheAccount = new[] { "account.txt", "arena-taps", "cut-ins", "first-session", "home", "move-account", "news", "pulls", "purchases", "result", "start", "story", "taps", "waiting" };

        /// <param name="find">Asks the phone. Null, or a fault: it has none.</param>
        /// <param name="old">Where older versions kept their files. Empty: the phone does not say.</param>
        public static string Open(Func<string?> find, string old, Action<string> report) => Open(find, old, report, File.Delete);

        /// <param name="remove">For tests: a phone that does not let go of a file.</param>
        public static string Open(Func<string?> find, string old, Action<string> report, Action<string> remove)
        {
            string? folder = null;
            try { folder = find(); }
            catch (Exception e) { report("the phone does not say where: " + e.GetType().Name); } // from Java anything may come
            if (string.IsNullOrEmpty(folder))
            {
                report("there is none, so nothing is kept");
                return Nowhere;
            }
            if (folder == old) return folder!;
            if (Try(report, "make", () => Directory.CreateDirectory(folder!)) && old.Length > 0) Bring(old, folder!, report, remove);
            return folder!;
        }

        /// <summary>Files and folders in the old place that go with a deleted account, should some still lie there: else the next start would bring them back.</summary>
        public static string[] OldOfTheAccount(string folder, string old) =>
            old.Length == 0 || folder == old ? Array.Empty<string>() : OfTheAccount.Select(name => Path.Combine(old, name)).ToArray();

        /// <summary>
        /// The account is gone from this phone. An old file of it that could not be brought and does not go either must not come back with a later start, whichever
        /// old folder the phone names then.
        /// </summary>
        /// <param name="band">False: only the account. The age band stays with the phone, and one that has not moved yet still comes.</param>
        public static void AccountIsGone(string folder, string old, Action<string> report, bool band = true)
        {
            if (folder == Nowhere || folder == old || !Directory.Exists(folder)) return;
            var done = Read(folder, report);
            if (!done.Contains(Account)) Note(folder, Account, report);
            if (band && !done.Contains(Band)) Note(folder, Band, report);
        }

        /// <summary>account.txt of an older version, as long as it is not brought and nobody deleted that account.</summary>
        public static string? OldAccountNote(string folder, string old, Action<string> report)
        {
            if (folder == Nowhere || folder == old || old.Length == 0) return null;
            var done = Read(folder, report);
            var file = Path.Combine(old, OfTheAccount[0]);
            return !done.Contains(All + NameOf(old)) && !done.Contains(Account) && File.Exists(file) ? file : null;
        }

        /// <summary>The age band among the notes of the start. PhoneNotes writes it.</summary>
        public static bool IsBand(string file) => Path.GetFileName(file) is var name && (name == BandFile || name == BandFile + ".new") && Path.GetFileName(Path.GetDirectoryName(file)) == "start";

        public const string BandFile = "age-band.txt";

        /// <summary>
        /// One file after the other: a whole copy under another name, then its right name, then the old one goes. So each file is whole in one of the
        /// two places, wherever the app ends, and the next start goes on. Not File.Move: between two disks it copies too, and not in one step.
        /// </summary>
        private static void Bring(string old, string folder, Action<string> report, Action<string> remove)
        {
            // Halves of a start that was cut off. Their old files are still there, or nobody wants them any more.
            Try(report, "clear", () =>
            {
                foreach (var half in Directory.GetFiles(folder, "*" + Unfinished, SearchOption.AllDirectories)) File.Delete(half);
            });
            if (!Directory.Exists(old)) return; // the storage is away: that says nothing about what lies there
            var done = Read(folder, report);
            var isDone = done.Contains(All + NameOf(old));
            var all = true;
            foreach (var name in OfThePhone.Concat(OfTheAccount))
            {
                var place = Path.Combine(old, name);
                var ofTheAccount = OfTheAccount.Contains(name);
                var files = new List<string>();
                all &= Try(report, "read", () => files.AddRange(Directory.Exists(place) ? Directory.GetFiles(place, "*", SearchOption.AllDirectories) : File.Exists(place) ? new[] { place } : Array.Empty<string>()));
                foreach (var file in files)
                {
                    var isOver = isDone || ofTheAccount && done.Contains(IsBand(file) ? Band : Account);
                    var target = Path.Combine(folder, Path.GetRelativePath(old, file));
                    // What has its right name there is whole, and may be newer than this one.
                    if (!isOver && !File.Exists(target) && !Try(report, "move", () => Copy(file, target, report))) all = false;
                    else Try(report, "remove", () => remove(file));
                }
                // An empty one says nothing about anybody. One that is not empty stays.
                Try(report, "remove", () => { if (Directory.Exists(place) && Directory.GetFiles(place, "*", SearchOption.AllDirectories).Length == 0) Directory.Delete(place, true); });
            }
            if (all && !isDone) Note(folder, All + NameOf(old), report);
        }

        private static void Copy(string from, string to, Action<string> report)
        {
            var half = to + Unfinished;
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            try
            {
                using (var source = File.OpenRead(from))
                using (var whole = new FileStream(half, FileMode.Create))
                {
                    source.CopyTo(whole);
                    whole.Flush(true); // on the disk and not only on its way there
                }
                // PhoneNotes knows by it what is left of a deleted account, and SavedFights how old the taps are.
                Try(report, "keep the time of", () => File.SetLastWriteTimeUtc(half, File.GetLastWriteTimeUtc(from)));
                File.Move(half, to);
            }
            catch
            {
                Try(report, "clear", () => File.Delete(half));
                throw;
            }
        }

        private const string All = "all ", Account = "account", Band = "band";

        /// <summary>iOS gives the folder of the app another number with each update.</summary>
        private static string NameOf(string old) => Regex.Replace(old, "[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}", "-");

        private static string[] Read(string folder, Action<string> report)
        {
            var lines = Array.Empty<string>();
            Try(report, "read", () => { if (File.Exists(Path.Combine(folder, Moved))) lines = File.ReadAllLines(Path.Combine(folder, Moved)); });
            return lines;
        }

        /// <summary>On a line of its own, also after one that the app did not get to its end.</summary>
        private static void Note(string folder, string line, Action<string> report) => Try(report, "note", () => File.AppendAllText(Path.Combine(folder, Moved), "\n" + line + "\n"));

        private static bool Try(Action<string> report, string what, Action act)
        {
            try
            {
                act();
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                report("cannot " + what + ": " + e.GetType().Name); // never the name of a file: some have the id of a player
                return false;
            }
        }
    }
}
