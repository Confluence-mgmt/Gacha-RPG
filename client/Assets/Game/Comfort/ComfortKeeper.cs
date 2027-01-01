using Game.App;
using UnityEngine;

namespace Game.Comfort
{
    /// <summary>Lives as long as the app. Saves the settings, also when the app goes to the back: a phone may end it there without a word.</summary>
    [DisallowMultipleComponent]
    internal sealed class ComfortKeeper : MonoBehaviour
    {
        private void Update() => GameComfort.Settings.Tick(GameTime.Delta);

        private void OnApplicationPause(bool away) => ComeOrGo(away);

        private void OnApplicationFocus(bool here) => ComeOrGo(!here);

        private void OnApplicationQuit() => GameComfort.Settings.Save();

        private static void ComeOrGo(bool away)
        {
            if (away) GameComfort.Settings.Save();
            // Meanwhile the phone may have changed the rate of its screen.
            else GameComfort.SetFrameRate();
        }
    }
}
