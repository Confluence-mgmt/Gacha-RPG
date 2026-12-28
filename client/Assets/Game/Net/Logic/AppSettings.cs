using System;
using System.Net;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Net
{
    /// <summary>
    /// What a build decides: Net/Resources/app-settings.json, written before the build. Everybody can read it in the app, so
    /// it never holds a secret. As committed it points at a server on this very machine: on a phone that is nobody.
    /// </summary>
    public sealed class AppSettings
    {
        private AppSettings(string server, string store)
        {
            Server = server;
            Store = store;
        }

        /// <summary>Such as https://play.example.com. No path.</summary>
        public string Server { get; }

        /// <summary>The page of the app in the store, for "update required". Empty: there is none yet, so there is no button.</summary>
        public string Store { get; }

        /// <summary>Throws FormatException with the reason.</summary>
        public static AppSettings Read(string json)
        {
            JObject file;
            try { file = JObject.Parse(json); }
            catch (JsonException e) { throw new FormatException("app-settings is not JSON: " + e.Message, e); }
            var server = Text(file, "server");
            var store = Text(file, "store");
            if (!Uri.TryCreate(server, UriKind.Absolute, out var address) || address.PathAndQuery != "/" || address.Fragment.Length > 0 || address.UserInfo.Length > 0)
                throw new FormatException($"app-settings: '{server}' is not the address of a server");
            // The device secret travels in the first call. Without TLS everybody on the way could take the account.
            if (address.Scheme != "https" && !IsForTests(address))
                throw new FormatException($"app-settings: '{server}' must be https. http is only for a test build, with a server on this machine or in the same house");
            if (store.Length > 0 && !(Uri.TryCreate(store, UriKind.Absolute, out var page) && page.Scheme == "https"))
                throw new FormatException($"app-settings: the store page '{store}' must be https");
            return new AppSettings(address.GetLeftPart(UriPartial.Authority), store);
        }

        /// <summary>The same before a build. Only a build for developers or testers may use a server without TLS: players would talk to nobody.</summary>
        public static AppSettings ReadForBuild(string json, bool forTests)
        {
            var settings = Read(json);
            if (!forTests && !settings.Server.StartsWith("https:", StringComparison.Ordinal))
                throw new FormatException($"app-settings: '{settings.Server}' is for developers and testers only. A build for players needs https");
            return settings;
        }

        private static string Text(JObject file, string name) =>
            file[name] is JValue { Type: JTokenType.String } value ? (string)value! : throw new FormatException($"app-settings: '{name}' is missing");

#if UNITY_EDITOR || DEVELOPMENT_BUILD || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
        private static bool IsForTests(Uri address) => address.Scheme == "http" && IsNearby(address.Host);

        /// <summary>This machine, or an address of RFC 1918 that no router passes on to the internet. 10.0.2.2 is the computer behind Android's emulator.</summary>
        internal static bool IsNearby(string host)
        {
            if (host == "localhost") return true;
            if (!IPAddress.TryParse(host.Trim('[', ']'), out var address)) return false;
            if (IPAddress.IsLoopback(address)) return true;
            if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
            var parts = address.GetAddressBytes();
            return parts[0] == 10 || (parts[0] == 172 && parts[1] >= 16 && parts[1] < 32) || (parts[0] == 192 && parts[1] == 168);
        }
#else
        /// <summary>A build for the store knows no address without TLS, wherever it comes from.</summary>
        private static bool IsForTests(Uri address) => false;
#endif
    }
}
