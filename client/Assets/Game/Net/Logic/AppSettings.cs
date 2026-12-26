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
            if (address.Scheme != "https" && !(address.Scheme == "http" && IsNearby(address)))
                throw new FormatException($"app-settings: '{server}' must be https. http is only for a server on this machine or in the same house");
            if (store.Length > 0 && !(Uri.TryCreate(store, UriKind.Absolute, out var page) && page.Scheme == "https"))
                throw new FormatException($"app-settings: the store page '{store}' must be https");
            return new AppSettings(address.GetLeftPart(UriPartial.Authority), store);
        }

        /// <summary>The same before a build. Only a development build may use a server without TLS: players would talk to nobody.</summary>
        public static AppSettings ReadForBuild(string json, bool development)
        {
            var settings = Read(json);
            if (!development && !settings.Server.StartsWith("https:", StringComparison.Ordinal))
                throw new FormatException($"app-settings: '{settings.Server}' is for developers only. A build for players needs https");
            return settings;
        }

        private static string Text(JObject file, string name) =>
            file[name] is JValue { Type: JTokenType.String } value ? (string)value! : throw new FormatException($"app-settings: '{name}' is missing");

        /// <summary>This machine, or an address of RFC 1918 that no router passes on to the internet. 10.0.2.2 is the computer behind Android's emulator.</summary>
        private static bool IsNearby(Uri address)
        {
            if (address.IsLoopback) return true;
            if (address.HostNameType != UriHostNameType.IPv4) return false;
            var parts = IPAddress.Parse(address.Host).GetAddressBytes();
            return parts[0] == 10 || (parts[0] == 172 && parts[1] >= 16 && parts[1] < 32) || (parts[0] == 192 && parts[1] == 168);
        }
    }
}
