using System.IO;
using System.Linq;
using Game.UiKit.Tests;

namespace Game.MenuPages.Tests
{
    /// <summary>What Resources.Load finds in the app, read without Unity.</summary>
    public static class LicenceFiles
    {
        public static string Read(string path) => File.ReadAllText(Directory.GetDirectories(KitFiles.Assets, "Resources", SearchOption.AllDirectories)
            .SelectMany(d => new[] { ".txt", ".md", ".json" }.Select(end => Path.Combine(d, path + end))).Single(File.Exists));
    }
}
