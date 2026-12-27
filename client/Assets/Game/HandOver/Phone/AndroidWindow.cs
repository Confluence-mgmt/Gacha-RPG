#if UNITY_ANDROID && !UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEngine.Android;

namespace Game.HandOver
{
    /// <summary>
    /// Android: Plugins/HandOver/HandOver.androidlib. The class is called by its name: whoever turns on Minify in the player settings
    /// keeps com.game.handover.** in the ProGuard file.
    /// </summary>
    internal sealed class AndroidWindow : IPhoneWindow
    {
        private readonly AndroidJavaClass _java = new AndroidJavaClass("com.game.handover.HandOverActivity");

        public AndroidWindow() => Folder = _java.CallStatic<string>("folder", AndroidApplication.currentContext);

        public string Folder { get; }

        public WindowSays Says => PhoneAnswers.FromAndroid(_java.CallStatic<string>("state"));

        public void Open(string file) => _java.CallStatic("open", AndroidApplication.currentActivity, Path.GetFileName(file));

        public void Close() => _java.CallStatic("close");
    }
}
#endif
