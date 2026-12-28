using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.Quests
{
    /// <summary>
    /// Keeps the fights that follow each other on the phone, one file for each player, so that what came in is told also after the app was closed.
    /// Such a run never goes on by itself: nobody expects fights, and energy that is spent, from an app that he has just opened.
    /// </summary>
    public sealed class ByItselfKeeper
    {
        private const string Ending = ".by-itself", New = ".new";

        private readonly string? _folder;
        private readonly Action<string> _report;
        private readonly Dictionary<Guid, ByItselfRun?> _kept = new Dictionary<Guid, ByItselfRun?>();

        /// <param name="folder">Null: only as long as the app runs.</param>
        public ByItselfKeeper(string? folder, Action<string> report) => (_folder, _report) = (folder, report);

        public void Keep(ByItselfRun run)
        {
            _kept[run.Player] = run;
            // A full phone must not stop the game: then it is kept only as long as the app runs.
            Try("keep", folder =>
            {
                Directory.CreateDirectory(folder);
                var path = PathOf(folder, run.Player);
                // Under another name first: what has the right name is whole.
                using (var file = new FileStream(path + New, FileMode.Create))
                {
                    using var writer = new BinaryWriter(file);
                    run.Write(writer);
                    writer.Flush();
                    file.Flush(true);
                }
                if (!File.Exists(path)) File.Move(path + New, path);
                else File.Replace(path + New, path, null);
            });
        }

        /// <summary>Null: there is none.</summary>
        public ByItselfRun? Of(Guid player)
        {
            if (_kept.TryGetValue(player, out var run)) return run;
            Try("read", folder => run = Read(PathOf(folder, player) + New, player) ?? Read(PathOf(folder, player), player));
            run?.Stop(TextIds.StopClosed); // it was going on when the app ended
            return _kept[player] = run;
        }

        /// <summary>Those of other players that still go on.</summary>
        internal IReadOnlyList<ByItselfRun> Others(Guid player) => _kept.Values.Where(r => r != null && r.Player != player && r.GoesOn).Select(r => r!).ToArray();

        public void Forget(Guid player)
        {
            _kept[player] = null;
            Try("remove", folder =>
            {
                var path = PathOf(folder, player);
                if (File.Exists(path + New)) File.Delete(path + New);
                if (File.Exists(path)) File.Delete(path);
            });
        }

        /// <summary>The account is gone. Boot takes the files away.</summary>
        public void ForgetMemory() => _kept.Clear();

        private static string PathOf(string folder, Guid player) => Path.Combine(folder, player.ToString("N") + Ending);

        /// <summary>Null: there is none, or it is broken.</summary>
        private static ByItselfRun? Read(string path, Guid player)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using var file = File.OpenRead(path);
                using var reader = new BinaryReader(file);
                return ByItselfRun.Read(reader, player);
            }
            catch (Exception) { return null; }
        }

        private void Try(string what, Action<string> action)
        {
            if (_folder == null) return;
            try { action(_folder); }
            catch (Exception e) { _report($"could not {what} what came in: {e.GetType().Name}"); }
        }
    }
}
