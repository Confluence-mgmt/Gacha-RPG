using System.IO;
using System.Linq;

namespace Game.FramePlayer.Tests
{
    /// <summary>
    /// The puppet of tools/art/post/tests/draw.py, packed by the real packer: u_drawn has all 13 actions, boss_drawn has two parts.
    /// Only the texts are kept, in Drawn~, which Unity passes over. How to make them again: README.md.
    /// </summary>
    public static class DrawnUnits
    {
        public const string Unit = "u_drawn", Boss = "boss_drawn";

        /// <summary>The Unity project: the folder that has Assets in it.</summary>
        public static string Project { get; } = FindProject();

        public static string Folder => Path.Combine(Project, "Assets/Game/FramePlayer/Tests/Drawn~");

        public static Figure Read(string name) => UnitFolder.All(Folder).Single(u => u.Name == name).Read();

        /// <summary>Copies a unit to another folder, under any name.</summary>
        public static void CopyTo(string name, string target)
        {
            var from = Path.Combine(Folder, name);
            foreach (var file in Directory.GetFiles(from, "*.json", SearchOption.AllDirectories))
            {
                var to = Path.Combine(target, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to);
            }
        }

        /// <summary>Unity works in its project folder. dotnet works somewhere below the repo.</summary>
        private static string FindProject()
        {
            for (var at = new DirectoryInfo(Directory.GetCurrentDirectory()); at != null; at = at.Parent)
                foreach (var folder in new[] { at.FullName, Path.Combine(at.FullName, "client") })
                    if (Directory.Exists(Path.Combine(folder, "Assets/Game/FramePlayer"))) return folder;
            throw new DirectoryNotFoundException("the Unity project is not above " + Directory.GetCurrentDirectory());
        }
    }
}
