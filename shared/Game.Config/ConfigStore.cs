using System;
using System.Collections.Generic;

namespace Game.Config
{
    /// <summary>One thing that is wrong: where, on which row, and why.</summary>
    public sealed record ConfigProblem(string File, string Id, string Reason)
    {
        public override string ToString() => File + ".json, " + Id + ": " + Reason;
    }

    /// <summary>The full check of an upload. tools/validator has the real one.</summary>
    public interface IConfigCheck
    {
        /// <summary>Empty means good. Never throws because of what is in the files.</summary>
        IReadOnlyList<ConfigProblem> Check(ConfigFiles files);
    }

    /// <summary>
    /// Holds every version that was accepted, side by side, and knows which one is live.
    /// A battle asks for Get(its version), everything else for Current. Safe to use from many threads.
    /// </summary>
    public sealed class ConfigStore
    {
        private readonly object gate = new object();
        private readonly Dictionary<string, GameConfig> versions = new Dictionary<string, GameConfig>(StringComparer.Ordinal);
        private readonly IConfigCheck check;
        private GameConfig? current;

        public ConfigStore(IConfigCheck check) => this.check = check;

        /// <summary>The live version. Null until the first good upload.</summary>
        public GameConfig? Current { get { lock (gate) return current; } }

        public GameConfig? Get(string version) { lock (gate) return versions.TryGetValue(version, out var found) ? found : null; }

        /// <summary>Checks an upload and makes it live. If anything is wrong the reasons come back and nothing changes.</summary>
        public IReadOnlyList<ConfigProblem> Upload(ConfigFiles files)
        {
            var problems = check.Check(files);
            if (problems.Count > 0) return problems;
            GameConfig loaded;
            try { loaded = ConfigLoader.Load(files); }
            catch (ConfigFormatException e) { return new[] { new ConfigProblem(e.File, "-", e.Reason) }; }
            lock (gate)
            {
                versions[loaded.Version] = loaded;
                current = loaded;
            }
            return problems;
        }

        /// <summary>
        /// Brings back a version that was accepted earlier, for a replay. The live version stays. Today's check is not run
        /// on it, because a rule made later must not make an old battle unreadable.
        /// </summary>
        public GameConfig Restore(ConfigFiles files)
        {
            var loaded = ConfigLoader.Load(files);
            lock (gate)
            {
                if (versions.TryGetValue(loaded.Version, out var known)) return known;
                versions.Add(loaded.Version, loaded);
                return loaded;
            }
        }
    }
}
