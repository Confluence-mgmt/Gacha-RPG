using System;
using Game.App;
using Game.Boot;
using Game.Net;
using Game.UiKit;
using UnityEngine;

namespace Game.BuildInfo
{
    /// <summary>Draws the BuildInfoLine. It takes no tap and moves nothing.</summary>
    internal sealed class BuildInfoPanel : MonoBehaviour
    {
        public const string LabelName = "build-info";

        /// <summary>
        /// The free strip over the top bar: every screen begins 33 under the edge of the safe area or lower. At the foot Back, the main
        /// button and the rows of a list take all the room.
        /// </summary>
        private static readonly float[] Strip = { 110, 137, 860, 38 };

        /// <summary>Over the pages, under pop-ups and what covers everything.</summary>
        private const int Layer = 15;

        private SceneFrame _frame = null!;
        private KitScreen? _strip;
        private BuildInfoLine? _line;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                var commit = await BuildLine.CommitAsync();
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
                var line = new Element { Id = LabelName, Part = "text", At = "top", Numbers = Strip, Text = text, Role = "smallQuiet", Align = "center", Held = true };
                _strip = KitScreen.Open(_frame, new ScreenLayout(LabelName, new[] { line }), KitSystem.Menu, Way.Fade, layer: Layer);
            }
            else _strip.Change(LabelName, e => e.Text = text);
        }
    }
}
