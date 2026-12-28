using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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

        /// <summary>All old files were brought. From then on what still lies in the old place is only a copy that would not go.</summary>
        public const string Moved = "moved-in.txt";

        /// <summary>Whatever does not have its right name yet: the app ended while it was copied.</summary>
        private const string Unfinished = ".moving";

        // What versions before T-100 kept, and nothing that came later: a new file never was in the old place. Those with .new are there when the app ended while it saved.
        private static readonly string[] OldOfThePhone = { "comfort.json", "comfort.json.new", "battle-speed.txt", "battle-speed.txt.new", "cut-ins.json", "cut-ins.json.new" };
        private static readonly string[] OldOfAccount = { "account.txt", "arena-taps", "pulls", "result", "start", "story", "taps", "waiting" };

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
            old.Length == 0 || folder == old ? Array.Empty<string>() : OldOfAccount.Select(name => Path.Combine(old, name)).ToArray();

        /// <summary>
        /// One file after the other: a whole copy under another name, then its right name, then the old one goes. So each file is whole in one of the
        /// two places, wherever the app ends, and the next start goes on. Not File.Move: between two disks it copies too, and not in one step.
        /// </summary>
        private static void Bring(string old, string folder, Action<string> report, Action<string> remove)
        {
            var moved = Path.Combine(folder, Moved);
            var isDone = File.Exists(moved);
            var all = true;
            foreach (var place in OldOfThePhone.Concat(OldOfAccount).Select(name => Path.Combine(old, name)))
            {
                var files = new List<string>();
                all &= Try(report, "read", () => files.AddRange(Directory.Exists(place) ? Directory.GetFiles(place, "*", SearchOption.AllDirectories) : File.Exists(place) ? new[] { place } : Array.Empty<string>()));
                foreach (var file in files)
                {
                    var target = Path.Combine(folder, Path.GetRelativePath(old, file));
                    // What has its right name there is whole, and may be newer than this one.
                    if (!isDone && !File.Exists(target) && !Try(report, "move", () => Copy(file, target))) all = false;
                    else Try(report, "remove", () => remove(file));
                }
                // An empty one says nothing about anybody. One that is not empty stays.
                Try(report, "remove", () => { if (Directory.Exists(place) && Directory.GetFiles(place, "*", SearchOption.AllDirectories).Length == 0) Directory.Delete(place, true); });
            }
            if (all && !isDone) Try(report, "note", () => File.WriteAllText(moved, "yes"));
        }

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            using (var source = File.OpenRead(from))
            using (var whole = new FileStream(to + Unfinished, FileMode.Create))
            {
                source.CopyTo(whole);
                whole.Flush(true); // on the disk and not only on its way there
            }
            File.Move(to + Unfinished, to);
        }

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
