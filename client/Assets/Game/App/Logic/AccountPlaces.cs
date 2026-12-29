using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.App
{
    /// <summary>
    /// Files and folders on the phone that belong to the account and not to the phone. Boot takes them away when the account is deleted.
    /// A feature says its own in its Register, so that Boot does not have to know it.
    /// </summary>
    public static class AccountPlaces
    {
        private static readonly Dictionary<string, Func<string>> Places = new Dictionary<string, Func<string>>();
        private static readonly Dictionary<string, Action<bool>> Memories = new Dictionary<string, Action<bool>>();

        /// <param name="where">Asked when Boot starts. Empty: there is none on this phone.</param>
        public static void Add(string feature, Func<string> where) => Places[feature] = where;

        /// <summary>What a feature still has in memory of the account while the app runs. It is asked to forget it when the files go.</summary>
        public static void AddMemory(string feature, Action forget) => AddMemory(feature, _ => forget());

        /// <param name="forget">true: the account is deleted, and the age band goes with it. false: another account comes, and the band stays with the phone.</param>
        public static void AddMemory(string feature, Action<bool> forget)
        {
            lock (Memories) Memories[feature] = forget; // tests run side by side, and each of them says it anew
        }

        /// <param name="band">The age band goes too.</param>
        public static void ForgetMemories(bool band = true)
        {
            Action<bool>[] all;
            lock (Memories) all = Memories.Values.ToArray();
            foreach (var forget in all) forget(band);
        }

        public static string[] All() => Places.Values.Select(p => p()).Where(p => p.Length > 0).ToArray();
    }
}
