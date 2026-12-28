using System.IO;
using System.Linq;
using Game.App;
using Game.Net;
using UnityEngine;

namespace Game.Boot
{
    /// <summary>
    /// The start of the app in the Boot scene. There is one StartFlow for the whole run of the app, so Home finds the player signed
    /// in, and also works when somebody starts right there. Everybody else asks Game.App.SignIn.
    /// </summary>
    public sealed class BootFeature : IFeature
    {
        private static StartFlow? _flow;

        public static StartFlow Flow => _flow ??= Make();

        public string Id => "Boot";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            // In a fight it comes in front only when the account is gone. Whoever starts right there has no flow, and needs none.
            if (frame.SceneName != SceneNames.Boot && frame.SceneName != SceneNames.Home && _flow == null) return;
            frame.gameObject.AddComponent<StartScreen>().Begin(frame);
        }

        /// <summary>For tests, after GameNet.Use: the next scene starts from the beginning.</summary>
        public static void Forget()
        {
            _flow = null;
            SignIn.Leave();
        }

        /// <summary>For tests: where the phone keeps its files. Null: the real place.</summary>
        public static string? Folder { get; set; }

        private static StartFlow Make()
        {
            var folder = Folder ?? PhoneFolder.Path;
            // What other features keep there of the account, and what goes with it: StartFlowTests.EveryPlaceOnThePhoneIsKnown.
            var notes = new PhoneNotes(Path.Combine(folder, "start"), problem => Debug.LogWarning("Boot: " + problem), AccountPlaces.All().Append(Path.Combine(folder, "pulls")).Append(Path.Combine(folder, "result")).Append(Path.Combine(folder, "cut-ins")).Concat(PhoneFolder.OldOfTheAccount()).ToArray());
            var flow = new StartFlow(GameNet.Account, GameNet.Server, Debug.LogException, notes);
            flow.TellSignIn(() => flow == _flow);
            return flow;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            Forget();
            Features.Add(new BootFeature());
        }
    }
}
