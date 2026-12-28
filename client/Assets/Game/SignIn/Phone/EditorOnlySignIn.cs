#if UNITY_EDITOR
using System;
using System.Text;
using Game.Contracts;
using UnityEditor;

namespace Game.PhoneSignIn
{
    /// <summary>
    /// A STAND-IN for the editor on a computer: a box with yes and no. Its token is signed by nobody, so every server refuses it.
    /// The whole file is inside #if UNITY_EDITOR, so it cannot get into an app.
    /// </summary>
    internal sealed class EditorOnlySignIn : ISignInPhone
    {
        private readonly LoginProvider _provider;
        private PhoneSays _says = PhoneSays.Open;

        public EditorOnlySignIn(LoginProvider provider) => _provider = provider;

        public bool GameIsInFront => true;

        public TimeSpan Patience => SignInWindows.Longest;

        /// <summary>The editor stands still until the box is closed.</summary>
        public void Open(string nonce) =>
            _says = EditorUtility.DisplayDialog("Stand-in", $"Sign in with {_provider}? The token is made up, and the server refuses it.", "Sign in", "Cancel")
                ? PhoneSays.Token(Part("{\"alg\":\"none\"}") + "." + Part("{\"sub\":\"editor\",\"nonce\":\"" + nonce + "\"}") + "." + Part("nobody"))
                : PhoneSays.Ended(SignInEnd.Cancelled, "");

        public PhoneSays Look() => _says;

        public void Close() => _says = PhoneSays.Open;

        private static string Part(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
#endif
