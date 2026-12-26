using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Strings;
using UnityEngine;

namespace Game.UiKit
{
    /// <summary>
    /// Every part in every state, then sample screens made of them, in the lab scene. Next and Back turn the pages, on a sample
    /// screen its tab Menu or its main button does what Next does.
    /// </summary>
    public sealed class GalleryFeature : IFeature
    {
        private static readonly string[] Samples = { "home", "battle", "stages", "exploring", "prepare", "units", "leave" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new GalleryFeature());

        public string Id => "UiKit";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.ArtLab) Turn(frame, Pages(), 0);
        }

        internal static IReadOnlyList<ScreenLayout> Pages()
        {
            var words = StringTable.Load(Words("names"), Words("text"));
            string Say(string table, string id) => table == "name" ? words.Name(id) : words.Text(id);
            return Gallery.Pages(Text("gallery"), Say).Concat(Samples.Select(s => ScreenLayout.Parse(Text(s + ".layout"), Say))).ToArray();
        }

        /// <summary>The battle is uGUI, everything else UI Toolkit (C5).</summary>
        internal static KitSystem SystemOf(ScreenLayout page) => page.Name == "battle" ? KitSystem.Battle : KitSystem.Menu;

        private static void Turn(SceneFrame frame, IReadOnlyList<ScreenLayout> pages, int at)
        {
            var screen = KitScreen.Open(frame, pages[at], SystemOf(pages[at]));
            screen.Tapped += id =>
            {
                var way = id == Gallery.Back ? -1 : id == Gallery.Next || id == "Menu" || id == "Tabs/Menu" || id == "Box/Stay" || id == "Places/Schedule" ? 1 : 0;
                if (way == 0) return;
                screen.Closed += () => Turn(frame, pages, (at + way + pages.Count) % pages.Count);
                screen.Close();
            };
        }

        private static string Text(string name) => Resources.Load<TextAsset>("UiKit/" + name).text;

#if UNITY_EDITOR
        /// <summary>The one home of display words (law 7). A build gets a copy from Editor/GalleryWords.cs.</summary>
        internal static string WordsFile(string name) => System.IO.Path.Combine(Application.dataPath, "../../strings", name + ".en.json");

        private static string Words(string name) => System.IO.File.ReadAllText(WordsFile(name));
#else
        private static string Words(string name) => Text("words-" + name);
#endif
    }
}
