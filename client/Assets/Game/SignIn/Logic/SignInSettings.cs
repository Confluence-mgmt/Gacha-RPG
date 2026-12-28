using System;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.PhoneSignIn
{
    /// <summary>
    /// What a build decides: Resources/sign-in-settings.json, written before the build. Everybody can read it in the app. Client ids are
    /// no secrets, a client secret is one and never belongs in here. As committed all is empty: sign-in is not available.
    /// </summary>
    public sealed class SignInSettings
    {
        private static readonly Regex GoogleClient = new Regex(@"\A[0-9]+-[a-z0-9]+\.apps\.googleusercontent\.com\z");

        private SignInSettings(string googleServer, string googleIphone, bool apple) => (GoogleServerClientId, GoogleIphoneClientId, AppleIsSetUp) = (googleServer, googleIphone, apple);

        /// <summary>Android: the client of the kind "Web application", for whom Google makes the token. Our server knows it too: Linking:Google:ClientIds.</summary>
        public string GoogleServerClientId { get; }

        /// <summary>iPhone: the client of the kind "iOS". The token is made for it, so our server must know it too.</summary>
        public string GoogleIphoneClientId { get; }

        /// <summary>The id of the app has "Sign in with Apple" at Apple. Without it a build with that right cannot be signed.</summary>
        public bool AppleIsSetUp { get; }

        public static SignInSettings Nothing { get; } = new SignInSettings("", "", false);

        /// <summary>Throws FormatException with the reason, without the value.</summary>
        public static SignInSettings Read(string json)
        {
            JObject file;
            try { file = JObject.Parse(json); }
            catch (JsonException) { throw new FormatException("sign-in-settings is not JSON"); }
            var known = new[] { "googleServerClientId", "googleIphoneClientId", "appleIsSetUp" };
            if (file.Properties().FirstOrDefault(p => !known.Contains(p.Name)) is { } strange)
                throw new FormatException($"sign-in-settings: nobody knows '{strange.Name}'. A secret does not belong in here");
            var apple = file[known[2]] is JValue { Type: JTokenType.Boolean } value ? (bool)value : throw new FormatException($"sign-in-settings: '{known[2]}' must be true or false");
            return new SignInSettings(Client(file, known[0]), Client(file, known[1]), apple);
        }

        private static string Client(JObject file, string name)
        {
            var id = file[name] is JValue { Type: JTokenType.String } value ? (string)value! : throw new FormatException($"sign-in-settings: '{name}' is missing");
            if (id.Length > 0 && !GoogleClient.IsMatch(id)) throw new FormatException($"sign-in-settings: '{name}' is no client id of Google (numbers-letters.apps.googleusercontent.com)");
            return id;
        }
    }
}
