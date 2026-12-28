using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Game.FramePlayer
{
    /// <summary>
    /// A folder of art, as it lies in the project: Assets/Art/Units/u01 with an animation.json, or a boss with a parts.json and
    /// one folder for each part. Whoever puts such a folder there has a new unit: no list names them.
    /// </summary>
    public sealed class UnitFolder
    {
        /// <summary>Seen from the Unity project.</summary>
        public const string Root = "Assets/Art/Units";

        private UnitFolder(string path)
        {
            Path = path;
            Name = System.IO.Path.GetFileName(path);
        }

        public string Path { get; }
        public string Name { get; }

        /// <summary>Every unit in a folder, by name. A folder without an animation.json or a parts.json is not one (yet).</summary>
        public static IReadOnlyList<UnitFolder> All(string root) => !Directory.Exists(root) ? Array.Empty<UnitFolder>()
            : Directory.GetDirectories(root).Select(p => new UnitFolder(p.Replace('\\', '/'))).Where(f => f.IsUnit).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();

        /// <summary>Is this one of the atlases? The packer also leaves pictures for the reviewer in the folder: they never go into the app.</summary>
        public static bool IsAtlas(string assetPath) => Regex.IsMatch(assetPath, $@"\A{Root}/[^/]+/([^/]+/)?atlas_\d+\.png\z");

        /// <summary>An atlas of true pixels (ruling R66): the animation.json beside it says so. Then it is not packed with loss.</summary>
        public static bool IsPixels(string assetPath)
        {
            var set = System.IO.Path.GetDirectoryName(assetPath) + "/" + FrameSet.FileName;
            if (!IsAtlas(assetPath) || !File.Exists(set)) return false;
            try { return FrameSet.Read(File.ReadAllText(set), assetPath).IsPixels; }
            catch (FormatException) { return false; } // whoever reads the unit says what is wrong with it
        }

        /// <summary>The drawings of a hero in true pixels, from the packer of the score sheets (Motion). They lie in Resources, so every build has them.</summary>
        public static bool IsDrawings(string assetPath) => Regex.IsMatch(assetPath, $@"\A{Root}/[^/]+/Resources/Motion/[^/]+/motion_drawings_\d+\.png\z");

        /// <summary>A layer of a painting before an ability (Impact/README.md). Large and smooth, so it is packed as an atlas is.</summary>
        public static bool IsShowcase(string assetPath) => Regex.IsMatch(assetPath, $@"\A{Root}/[^/]+/Resources/Showcase/[^/]+/showcase_[a-z0-9_]+\.png\z");

        /// <summary>The unit a file belongs to, or null.</summary>
        public static string? UnitOf(string assetPath) => Regex.Match(assetPath, $@"\A{Root}/([^/]+)/([^/]+/)?({Regex.Escape(FrameSet.FileName)}|{Regex.Escape(Figure.PartsFileName)}|atlas_\d+\.png)\z") is { Success: true } match
            ? match.Groups[1].Value : null;

        // Unity passes over the same names (its manual, "Special folder names").
        private bool IsUnit => Name[0] != '.' && !Name.EndsWith("~", StringComparison.Ordinal) && (File.Exists(At(Figure.PartsFileName)) || File.Exists(At(FrameSet.FileName)));

        /// <summary>The parts.json, or null for a unit in one piece.</summary>
        public string? PartsJson() => File.Exists(At(Figure.PartsFileName)) ? File.ReadAllText(At(Figure.PartsFileName)) : null;

        /// <summary>The folder of a set: the unit itself, or one of its parts.</summary>
        public string FolderOf(string set) => PartsJson() == null ? Path : At(set);

        public string SetJson(string set)
        {
            var file = FolderOf(set) + "/" + FrameSet.FileName;
            return File.Exists(file) ? File.ReadAllText(file) : throw new FormatException($"{Name}: {file} is missing");
        }

        /// <summary>Throws FormatException with the place and the reason.</summary>
        public Figure Read() => Figure.Read(Name, PartsJson(), SetJson);

        private string At(string file) => Path + "/" + file;
    }
}
