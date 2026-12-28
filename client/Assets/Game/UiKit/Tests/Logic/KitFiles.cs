using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>The files of the kit, read without Unity.</summary>
    public static class KitFiles
    {
        public static readonly string[] Screens = { "home", "battle", "stages", "exploring", "prepare", "units", "leave" };

        /// <summary>tools/ui wants three kinds of glass, the add-on names four: the fourth is a phone with a deep notch.</summary>
        public static readonly (string Name, Glass Glass)[] Glasses =
        {
            ("tall", new Glass(1080, 2340, 140, 100)),
            ("small", new Glass(1080, 1920, 48, 24)),
            ("tablet", new Glass(1440, 1920, 48, 24)),
        };

        public static string Assets { get; } = Find();
        public static string Repo => Path.GetFullPath(Path.Combine(Assets, "../.."));

        public static string LookFile(string name) => Path.Combine(name == "Tiny" ? Path.Combine(Assets, "Game/UiKit/Tests/Resources/Looks") : Path.Combine(Assets, "Art/UiKit/Resources/Looks"), name);
        public static Look Plain()
        {
            var look = Look.Parse(Look.Plain, File.ReadAllText(Path.Combine(LookFile(Look.Plain), "look.json")));
            if (ElementShapes) look = look.WithShapes();
            return LetterScale > 1 ? look.WithLetters(LetterScale, Letters.Width) : look;
        }


        /// <summary>1.3: every page that a test builds has the largest words. Whoever sets it, as LargeTextTests does, sets it back.</summary>
        public static float LetterScale { get; set; } = 1;

        /// <summary>The same for the shapes of the elements.</summary>
        public static bool ElementShapes { get; set; }

        public static Look Tiny() => Look.Parse("Tiny", File.ReadAllText(Path.Combine(LookFile("Tiny"), "look.json")), Plain());
        public static ScreenLayout Layout(string screen) => ScreenLayout.Parse(Data(screen + ".layout.json"), Words);
        public static IReadOnlyList<ScreenLayout> GalleryPages() => Gallery.Pages(Data("gallery.json"), Words);
        public static string Data(string file) => File.ReadAllText(Path.Combine(Assets, "Game/UiKit/Resources/UiKit", file));

        public static bool IsPicture(byte[] file) => file.Length > 8 && file[0] == 0x89 && file[1] == 'P' && file[2] == 'N' && file[3] == 'G';

        public static string Words(string table, string id) =>
            (string?)JObject.Parse(File.ReadAllText(Path.Combine(Repo, "strings", (table == "name" ? "names" : table) + ".en.json")))[id] ?? throw new KeyNotFoundException(table + ":" + id);

        private static string Find()
        {
            for (var d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); d != null; d = d.Parent)
                foreach (var way in new[] { "Assets", "client/Assets" })
                    if (Directory.Exists(Path.Combine(d.FullName, way, "Game/UiKit"))) return Path.Combine(d.FullName, way);
            return Path.GetFullPath("Assets"); // inside Unity the test runs from the project folder
        }
    }
}
