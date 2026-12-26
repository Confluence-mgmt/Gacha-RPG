using System;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Net;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace Game.BuildInfo
{
    /// <summary>Draws the BuildInfoLine. It takes no tap and moves nothing.</summary>
    internal sealed class BuildInfoPanel : MonoBehaviour
    {
        public const string LabelName = "build-info";

        /// <summary>
        /// The free strip of Home, on a canvas 1080 wide: the tabs end 191 above the bottom, the buttons over them begin 43 higher
        /// (docs/REFERENCE_TOUR.md, the canvas and Home).
        /// </summary>
        private const float Bottom = 193;
        private const float Height = 38;

        // Over any figure at least 4.5 to 1: on pure white it comes to about 5.
        private static readonly Color Quiet = new Color32(186, 194, 216, 255);
        private static readonly Color Shade = new Color32(16, 20, 34, 200);

        private Label _label = null!;
        private VisualElement _strip = null!;
        private BuildInfoLine? _line;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                var commit = await ReadCommitAsync();
                if (this == null) return; // the scene is gone already
                MakeStrip();
                frame.Menu.Add(_strip);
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
            var hidden = _strip.style.display == DisplayStyle.None;
            _label.text = text ?? "";
            _strip.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
            // Home may have been built after this line and lie over it.
            if (hidden && text != null) _strip.BringToFront();
        }

        private void MakeStrip()
        {
            _strip = new VisualElement { pickingMode = PickingMode.Ignore };
            _label = new Label { name = LabelName, pickingMode = PickingMode.Ignore };
            var strip = _strip.style;
            strip.position = Position.Absolute;
            strip.left = strip.right = 0;
            strip.bottom = Bottom;
            strip.height = Height;
            strip.alignItems = Align.Center;
            strip.display = DisplayStyle.None;
            var label = _label.style;
            label.height = Height;
            label.marginLeft = label.marginRight = label.marginTop = label.marginBottom = 0;
            label.paddingTop = label.paddingBottom = 0;
            label.paddingLeft = label.paddingRight = 16;
            label.fontSize = 26;
            label.color = Quiet;
            label.backgroundColor = Shade;
            label.whiteSpace = WhiteSpace.NoWrap;
            label.unityTextAlign = TextAnchor.MiddleCenter;
            _strip.Add(_label);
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
