using System;
using System.Collections.Concurrent;
using System.IO;
using Newtonsoft.Json.Linq;

namespace Game.Impact.Tests
{
    /// <summary>
    /// The paintings of u01 as they are shipped, and a stand-in book for looking at all three steps: her Arts picture in the places of the other two, for the pictures that
    /// were made for these are refused (R95) and the next ones are not there yet. It never leaves the tests.
    /// </summary>
    internal static class Paintings
    {
        public static string Folder => FolderOf("u01");
        public static string FolderOf(string unit) => Path.Combine(Fights.Project, $"client/Assets/Art/Units/{unit}/Resources/Showcase/{unit}");

        /// <summary>The ten whom a player can have and who are painted (T-217).</summary>
        public static readonly string[] Heroes = { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        private static readonly ConcurrentDictionary<string, string> Texts = new ConcurrentDictionary<string, string>();

        /// <summary>A book of its own each time, for whoever takes something out of it.</summary>
        public static ShowcaseBook Of(string unit) => ShowcaseBook.Read(Texts.GetOrAdd(unit, one => File.ReadAllText(Path.Combine(FolderOf(one), ShowcaseBook.FileName))), unit);

        private static readonly Lazy<string> Read = new Lazy<string>(() => File.ReadAllText(Path.Combine(Folder, ShowcaseBook.FileName)));
        public static string Json => Read.Value;

        public static ShowcaseBook Shipped() => ShowcaseBook.Read(Json, "u01");

        public static ShowcaseBook AllThree()
        {
            var all = JObject.Parse(Json);
            all["true"] = all["arts"]!.DeepClone();
            all["super"] = all["arts"]!.DeepClone();
            return ShowcaseBook.Read(all.ToString(), "u01");
        }
    }
}
