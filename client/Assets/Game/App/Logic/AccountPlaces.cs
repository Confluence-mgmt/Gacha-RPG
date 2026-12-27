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

        /// <param name="where">Asked when Boot starts. Empty: there is none on this phone.</param>
        public static void Add(string feature, Func<string> where) => Places[feature] = where;

        public static string[] All() => Places.Values.Select(p => p()).Where(p => p.Length > 0).ToArray();
    }
}
