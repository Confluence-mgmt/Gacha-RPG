#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine.Networking;

namespace Game.PhoneSignIn
{
    /// <summary>iOS: Apple's own window, through Plugins/SignIn.mm.</summary>
    internal sealed class AppleSignIn : ISignInPhone
    {
        /// <summary>Whether Apple's sheet takes the focus stands nowhere on Apple's pages. Better to wait than to cut off a player who types.</summary>
        public bool GameIsInFront => false;

        /// <summary>Face ID takes seconds, a password with a code a minute or two. Nothing tells us that Apple has gone silent.</summary>
        public TimeSpan Patience => TimeSpan.FromMinutes(3);

        public void Open(string nonce) => GameSignInApple(nonce);

        public PhoneSays Look() => PhoneAnswers.Read(GameSignInState());

        public void Close() => GameSignInClose();

        [DllImport("__Internal")]
        private static extern void GameSignInApple([MarshalAs(UnmanagedType.LPUTF8Str)] string nonce);

        [DllImport("__Internal")]
        private static extern string GameSignInState();

        [DllImport("__Internal")]
        private static extern void GameSignInClose();
    }

    /// <summary>iOS: the window for a web page, through Plugins/SignIn.mm.</summary>
    internal sealed class AppleWebWindow : IWebWindow
    {
        public void Open(string address, string scheme) => GameSignInWeb(address, scheme);

        public PhoneSays Look()
        {
            var said = GameSignInWebState() ?? "";
            const string back = "back:";
            return said.StartsWith(back, StringComparison.Ordinal) ? PhoneSays.Token(said.Substring(back.Length)) : PhoneAnswers.Read(said);
        }

        public void Close() => GameSignInWebClose();

        [DllImport("__Internal")]
        private static extern void GameSignInWeb([MarshalAs(UnmanagedType.LPUTF8Str)] string address, [MarshalAs(UnmanagedType.LPUTF8Str)] string scheme);

        [DllImport("__Internal")]
        private static extern string GameSignInWebState();

        [DllImport("__Internal")]
        private static extern void GameSignInWebClose();
    }

    internal sealed class WebPost : IWebPost
    {
        private UnityWebRequest? _request;

        public void Send(string address, string form)
        {
            Close();
            _request = new UnityWebRequest(address, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.ASCII.GetBytes(form)) { contentType = "application/x-www-form-urlencoded" },
                downloadHandler = new DownloadHandlerBuffer(),
                redirectLimit = 0,
                timeout = 20,
            };
            _request.SendWebRequest();
        }

        public PhoneSays Look()
        {
            if (_request == null) return PhoneSays.Ended(SignInEnd.Failed, "nothing was sent");
            if (!_request.isDone) return PhoneSays.Open;
            return _request.result == UnityWebRequest.Result.ConnectionError ? PhoneSays.Ended(SignInEnd.NoNetwork, "google cannot be reached") : PhoneSays.Token(_request.downloadHandler.text ?? "");
        }

        public void Close()
        {
            _request?.Dispose();
            _request = null;
        }
    }
}
#endif
