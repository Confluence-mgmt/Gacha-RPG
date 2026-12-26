using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Strings;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UiKit.ArtLab
{
    /// <summary>
    /// Every part in every state, then sample screens made of them: behind the button Parts in the lab scene. Next and Back turn the
    /// pages, Back on the first one leads to the lab again. On a sample screen its tab Menu or its main button does what Next does.
    /// Like the lab this assembly exists only in the editor and in development builds (its asmdef): players cannot get here.
    /// </summary>
    public sealed class GalleryFeature : IFeature
    {
        public const string DoorName = "to-parts";

        private static readonly string[] Samples = { "home", "battle", "stages", "exploring", "prepare", "units", "leave" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new GalleryFeature());

        public string Id => "UiKit";
        public int Order => 1001; // after the lab, so that the button lies over it

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.ArtLab) return;
            var door = new Button(() => Turn(frame, Pages(), 0, MakeRoom(frame))) { name = DoorName, text = "Parts" };
            door.style.position = Position.Absolute;
            door.style.right = 0;
            door.style.top = 0;
            door.style.minHeight = door.style.minWidth = 124;
            door.style.fontSize = 32;
            frame.Menu.Add(door);
        }

        /// <summary>
        /// Hides the buttons of the lab. Its figure lies under every page, but a menu lies over uGUI. What comes back shows them again.
        /// </summary>
        internal static Action MakeRoom(SceneFrame frame)
        {
            var hidden = frame.Menu.Children().Where(c => c.style.display != DisplayStyle.None).ToArray();
            foreach (var c in hidden) c.style.display = DisplayStyle.None;
            return () =>
            {
                foreach (var c in hidden) c.style.display = StyleKeyword.Null;
            };
        }

        internal static IReadOnlyList<ScreenLayout> Pages()
        {
            var words = StringTable.Load(Words("names"), Words("text"));
            string Say(string table, string id) => table == "name" ? words.Name(id) : words.Text(id);
            return Gallery.Pages(Text("gallery"), Say).Concat(Samples.Select(s => ScreenLayout.Parse(Text(s + ".layout"), Say))).ToArray();
        }

        /// <summary>The battle is uGUI, everything else UI Toolkit (C5).</summary>
        internal static KitSystem SystemOf(ScreenLayout page) => page.Name == "battle" ? KitSystem.Battle : KitSystem.Menu;

        private static void Turn(SceneFrame frame, IReadOnlyList<ScreenLayout> pages, int at, Action leave)
        {
            var screen = KitScreen.Open(frame, pages[at], SystemOf(pages[at]));
            screen.Tapped += id =>
            {
                var way = id == Gallery.Back ? -1 : id == Gallery.Next || id == "Menu" || id == "Tabs/Menu" || id == "Box/Stay" || id == "Places/Schedule" ? 1 : 0;
                if (way == 0) return;
                screen.Closed += () =>
                {
                    if (at + way < 0) leave();
                    else Turn(frame, pages, (at + way) % pages.Count, leave);
                };
                screen.Close();
            };
        }

        private static string Text(string name) => Resources.Load<TextAsset>("UiKit/" + name).text;

#if UNITY_EDITOR
        /// <summary>The one home of display words (law 7). A build gets a copy from Editor/GalleryWords.cs.</summary>
        private static string WordsFile(string name) => System.IO.Path.Combine(Application.dataPath, "../../strings", name + ".en.json");

        private static string Words(string name) => System.IO.File.ReadAllText(WordsFile(name));
#else
        private static string Words(string name) => Text("words-" + name);
#endif
    }
}
