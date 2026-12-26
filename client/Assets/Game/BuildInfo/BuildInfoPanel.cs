using System;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Net;
using Game.UiKit;
using UnityEngine;
using UnityEngine.Networking;

namespace Game.BuildInfo
{
    /// <summary>Draws the BuildInfoLine. It takes no tap and moves nothing.</summary>
    internal sealed class BuildInfoPanel : MonoBehaviour
    {
        public const string LabelName = "build-info";

        /// <summary>
        /// The free strip of Home: the tabs end 191 above the bottom, the buttons over them begin 43 higher (docs/REFERENCE_TOUR.md,
        /// the canvas and Home). Drawn for a glass with 100 below that are not ours.
        /// </summary>
        private static readonly float[] Strip = { 110, 2340 - 100 - 193 - 38, 860, 38 };

        /// <summary>Over the pages, under pop-ups and what covers everything.</summary>
        private const int Layer = 15;

        private SceneFrame _frame = null!;
        private KitScreen? _strip;
        private BuildInfoLine? _line;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                var commit = await ReadCommitAsync();
                if (this == null) return; // the scene is gone already
                _frame = frame;
                _line = new BuildInfoLine(Application.version, commit, BootFeature.Flow, GameNet.Server, Debug.LogException);
                _line.Changed += Show;
                Show();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void OnDestroy() => _line?.Dispose();

        private void Show()
        {
            var text = _line!.Text;
            if (text == null)
            {
                if (_strip != null) Destroy(_strip.gameObject);
                _strip = null;
            }
            else if (_strip == null)
            {
                // Held: it is simply there, and does not come flying in with a page.
                var line = new Element { Id = LabelName, Part = "text", At = "bottom", Numbers = Strip, Text = text, Role = "smallQuiet", Align = "center", Held = true };
                _strip = KitScreen.Open(_frame, new ScreenLayout(LabelName, new[] { line }), KitSystem.Menu, Way.Fade, layer: Layer);
            }
            else _strip.Change(LabelName, e => e.Text = text);
        }

        private static async Task<string> ReadCommitAsync()
        {
#if UNITY_EDITOR
            await Task.CompletedTask;
            return GitCommit.Read(Application.dataPath, Debug.LogWarning);
#else
            // On Android the file lies inside the packed app, and only a web request can open it there. On iOS it wants a scheme.
            var place = Application.streamingAssetsPath + "/" + GitCommit.File;
            using var request = UnityWebRequest.Get(place.Contains("://") ? place : "file://" + place);
            var work = request.SendWebRequest();
            while (!work.isDone) await Task.Yield();
            if (request.result == UnityWebRequest.Result.Success) return request.downloadHandler.text;
            Debug.LogWarning(GitCommit.File + ": " + request.error);
            return "";
#endif
        }
    }
}
