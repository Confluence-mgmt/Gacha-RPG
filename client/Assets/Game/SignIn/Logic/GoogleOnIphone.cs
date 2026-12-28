using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.PhoneSignIn
{
    /// <summary>The sign-in window of iOS for a web page: ASWebAuthenticationSession, through Plugins/SignIn.mm.</summary>
    public interface IWebWindow
    {
        void Open(string address, string scheme);

        /// <summary>Still open, or Done with the address that the page came back to as Text, or another end.</summary>
        PhoneSays Look();

        void Close();
    }

    /// <summary>One POST of a form. Done with the body as Text, also when the server refused it.</summary>
    public interface IWebPost
    {
        void Send(string address, string form);
        PhoneSays Look();
        void Close();
    }

    /// <summary>
    /// Google on an iPhone without Google's package, as README.md says why: OAuth 2.0 for installed apps with PKCE (RFC 8252, RFC 7636),
    /// developers.google.com/identity/protocols/oauth2/native-app. It asks for "openid" and nothing else, so for no name and no email.
    /// There is no client secret: Google gives none to an iPhone app.
    /// </summary>
    public sealed class GoogleOnIphone : ISignInPhone
    {
        public const string AskAddress = "https://accounts.google.com/o/oauth2/v2/auth";
        public const string TokenAddress = "https://oauth2.googleapis.com/token";

        private readonly string _client;
        private readonly IWebWindow _window;
        private readonly IWebPost _post;
        private string _state = "", _verifier = "";
        private bool _trading;

        public GoogleOnIphone(string client, IWebWindow window, IWebPost post) => (_client, _window, _post) = (client, window, post);

        /// <summary>The client id backwards, as Google wants it. iOS gives the address to this window alone, whoever else knows the scheme.</summary>
        public string Scheme => string.Join(".", _client.Split('.').Reverse());

        public bool GameIsInFront => false;

        /// <summary>The player may have to type an address, a password and a code into the web page.</summary>
        public TimeSpan Patience => SignInWindows.Longest;

        private string Back => Scheme + ":/oauth2redirect";

        public void Open(string nonce)
        {
            Close();
            (_state, _verifier) = (Random(), Random());
            using var sha = SHA256.Create();
            _window.Open(AskAddress + "?" + Form(
                ("client_id", _client), ("redirect_uri", Back), ("response_type", "code"), ("scope", "openid"), ("nonce", nonce), ("state", _state),
                ("code_challenge", Url(sha.ComputeHash(Encoding.ASCII.GetBytes(_verifier)))), ("code_challenge_method", "S256")), Scheme);
        }

        public PhoneSays Look()
        {
            if (_trading)
            {
                var got = _post.Look();
                return got.End == SignInEnd.Done ? Token(got.Text) : got;
            }
            var says = _window.Look();
            if (says.End != SignInEnd.Done) return says;
            if (!TryRead(says.Text, out var values) || !values.TryGetValue("state", out var state) || _state.Length == 0 || state != _state)
                return PhoneSays.Ended(SignInEnd.Failed, "not the answer to our question");
            if (values.TryGetValue("error", out var error)) return error == "access_denied" ? PhoneSays.Ended(SignInEnd.Cancelled, "") : PhoneSays.Ended(SignInEnd.Failed, "google refused");
            if (!values.TryGetValue("code", out var code) || code.Length == 0) return PhoneSays.Ended(SignInEnd.Failed, "no code");
            _post.Send(TokenAddress, Form(("client_id", _client), ("code", code), ("code_verifier", _verifier), ("grant_type", "authorization_code"), ("redirect_uri", Back)));
            _trading = true;
            return PhoneSays.Open;
        }

        public void Close()
        {
            (_state, _verifier, _trading) = ("", "", false);
            try { _window.Close(); }
            finally { _post.Close(); }
        }

        private static PhoneSays Token(string body)
        {
            try
            {
                // Beside it stands an access token, which we did not ask for. It is dropped here.
                if (JObject.Parse(body)["id_token"] is JValue { Type: JTokenType.String } token && PhoneAnswers.LooksLikeAToken((string)token!)) return PhoneSays.Token((string)token!);
            }
            catch (JsonException) { }
            return PhoneSays.Ended(SignInEnd.Failed, "no token");
        }

        /// <summary>False when it is not our address, or names something twice.</summary>
        private bool TryRead(string address, out Dictionary<string, string> values)
        {
            values = new Dictionary<string, string>();
            var parts = address.Split(new[] { '?' }, 2);
            if (parts.Length < 2 || !string.Equals(parts[0], Back, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var pair in parts[1].Split('#')[0].Split('&'))
            {
                var at = pair.IndexOf('=');
                if (at > 0 && !values.TryAdd(Uri.UnescapeDataString(pair.Substring(0, at)), Uri.UnescapeDataString(pair.Substring(at + 1).Replace('+', ' ')))) return false;
            }
            return true;
        }

        private static string Form(params (string Name, string Value)[] values) => string.Join("&", values.Select(v => v.Name + "=" + Uri.EscapeDataString(v.Value)));

        private static string Random()
        {
            var bytes = new byte[32];
            using var random = RandomNumberGenerator.Create();
            random.GetBytes(bytes);
            return Url(bytes);
        }

        private static string Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
