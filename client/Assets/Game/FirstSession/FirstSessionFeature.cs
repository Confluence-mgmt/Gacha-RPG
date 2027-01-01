using System.IO;
using Game.App;
using Game.Boot;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Comfort;
using Game.Home;
using Game.Menu;
using Game.Net;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.FirstSession
{
    /// <summary>Leads a new player through his first session: the page behind Home, the first fight with its lessons, and the one button that glows on Home.</summary>
    public sealed class FirstSessionFeature : IFeature
    {
        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(PhoneFolder.Path, "first-session");

        public string Id => "FirstSession";

        /// <summary>After the Battle scene and its overlay.</summary>
        public int Order => 20;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle) frame.gameObject.AddComponent<CoachScreen>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AccountPlaces.Add("FirstSession", () => Folder);
            SessionPlaces.Memory = new SessionMemory(Folder, () => SignIn.Player, text => Debug.LogWarning("FirstSession: " + text));
            foreach (var place in SessionPlaces.All()) MenuPlaces.Add(place);
            HomePage.Session = SessionPlaces.Runs;
            MenuPlaces.Corner = () => new WayOut();
            WayOut.Anew = () => SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            WayOut.ToStart = () =>
            {
                // All that a new start of the app has: a connection that is not stuck, and a login. What still waits to be sent lies on the phone and goes out again with its old id.
                GameNet.Use(null, null);
                BootFeature.Forget();
                SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            };
            SessionPage.Still = () => GameComfort.Settings.ReducedShake;
            Opening.Open = BattleScreen.Open;
            Opening.Read = () => PackedFiles.TextAsync(OpeningFile.Path);
            Opening.Report = Debug.LogException;
            Features.Add(new FirstSessionFeature());
        }

        /// <summary>
        /// The first fight ends here, every other one where it ended before. Results says its own word one step earlier (AfterAssembliesLoaded): nobody promises
        /// which method of one step comes first, so this one is in the next.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Listen()
        {
            var others = BattleOverlayFeature.Ended;
            BattleOverlayFeature.Ended = (order, overlay, phase) => Opening.Ended(order, overlay.Fight, phase) || others?.Invoke(order, overlay, phase) == true;
        }
    }
}
