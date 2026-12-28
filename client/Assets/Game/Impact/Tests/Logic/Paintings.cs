using System;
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
        public static string Folder => Path.Combine(Fights.Project, "client/Assets/Art/Units/u01/Resources/Showcase/u01");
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
