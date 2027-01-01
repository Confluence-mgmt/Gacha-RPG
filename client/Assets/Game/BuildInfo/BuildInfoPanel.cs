using System;
using Game.App;
using Game.Boot;
using Game.MenuPages;
using Game.Net;
using UnityEngine;

namespace Game.BuildInfo
{
    /// <summary>Gives the BuildInfoLine to the page of the options, as long as the menus are there. It draws nothing itself: no page but that one shows it (T-265).</summary>
    internal sealed class BuildInfoPanel : MonoBehaviour
    {
        private BuildInfoLine? _line;
        private Func<string?>? _mine;

        public async void Begin()
        {
            try
            {
                var commit = await BuildLine.CommitAsync();
                if (this == null) return; // the scene is gone already
                var line = _line = new BuildInfoLine(Application.version, commit, BootFeature.Flow, GameNet.Server, Debug.LogException);
                OptionsPage.Build = _mine = () => line.Text;
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void OnDestroy()
        {
            _line?.Dispose();
            // The next scene may have brought its own already.
            if (_mine != null && OptionsPage.Build == _mine) OptionsPage.Build = null;
        }
    }
}
