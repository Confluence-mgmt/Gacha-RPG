using Game.App;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.FramePlayer.ArtLab
{
    /// <summary>
    /// The room where builders look at figures. This assembly exists only in the editor and in development builds (its asmdef), so
    /// the app of a player has nothing that could open it.
    /// </summary>
    public sealed class ArtLabFeature : IFeature
    {
        public const string DoorName = "to-art-lab";

        public string Id => "ArtLab";
        public int Order => 1000;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.ArtLab) frame.gameObject.AddComponent<ArtLabScreen>().Begin(frame);
            // In the editor one opens the scene itself, and pictures of Home stay clean.
            else if (frame.SceneName == SceneNames.Home && !Application.isEditor) AddDoor(frame);
        }

        /// <summary>A small button at the left edge of Home, in development builds.</summary>
        public static void AddDoor(SceneFrame frame)
        {
            var menu = frame.Menu;
            var door = new Button(() => SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single)) { name = DoorName, text = "Art\nLab" };
            door.style.position = Position.Absolute;
            door.style.left = 0;
            door.style.top = Length.Percent(40);
            door.style.minHeight = door.style.minWidth = 100;
            door.style.fontSize = 28;
            menu.Add(door);
            // Home builds itself later and would lie over it.
            door.schedule.Execute(() => { if (menu.IndexOf(door) != menu.childCount - 1) door.BringToFront(); }).Every(500);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new ArtLabFeature());
    }
}
