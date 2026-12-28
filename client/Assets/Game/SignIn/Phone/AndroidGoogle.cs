#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Android;

namespace Game.PhoneSignIn
{
    /// <summary>Android: Google's Credential Manager, through Plugins/GoogleSignIn.androidlib. Called by name: keep.pro in there keeps the name.</summary>
    internal sealed class AndroidGoogle : ISignInPhone
    {
        private readonly AndroidJavaClass _java = new AndroidJavaClass("com.game.signin.GoogleSignIn");
        private readonly string _client;

        public AndroidGoogle(string client) => _client = client;

        /// <summary>False while the switch in GoogleSignIn.androidlib/build.gradle is off.</summary>
        public bool IsInTheBuild => _java.CallStatic<bool>("isHere");

        /// <summary>Google's windows are windows of their own, and take the focus from ours.</summary>
        public bool GameIsInFront => Application.isFocused;

        public TimeSpan Patience => SignInWindows.Longest;

        public void Open(string nonce) => _java.CallStatic("open", AndroidApplication.currentActivity, _client, nonce);

        public PhoneSays Look() => PhoneAnswers.Read(_java.CallStatic<string>("state"));

        public void Close() => _java.CallStatic("close");
    }
}
#endif
