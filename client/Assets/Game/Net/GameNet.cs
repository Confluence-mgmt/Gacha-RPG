using System;
using System.IO;
using System.Net.Http;
using Cysharp.Net.Http;
using Game.App;
using Grpc.Net.Client;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// The real parts, put together once: the network, the files and the secure storage of this phone. Every feature takes
    /// GameNet.Server and asks it for its service.
    /// </summary>
    public static class GameNet
    {
        private static GameConnection? _server;
        private static DeviceAccount? _account;
        private static AppSettings? _settings;

        public static GameConnection Server => _server ??= Connect();

        public static DeviceAccount Account => _account ??= new DeviceAccount(Store(), Path.Combine(PhoneFolder.Path, "account.txt"), Report, PhoneFolder.OldAccountNote);

        public static AppSettings Settings => _settings ??= AppSettings.Read(Resources.Load<TextAsset>("app-settings").text);

#if UNITY_EDITOR || GAME_TEST_BUILD
        private static string? _chosen;

        /// <summary>Of the phone and not of the account: a new player at home still has the same computer.</summary>
        private static string Chosen => Path.Combine(PhoneFolder.Path, "house-server.txt");

        /// <summary>The one that the tester has chosen, or the one of the build.</summary>
        public static string Address => _chosen ??= HouseServer.Kept(Chosen, Report) ?? Settings.Server;

        /// <summary>From now on another one. Whoever calls it starts the app from its first scene again: everything that was asked of the old server is no longer true.</summary>
        public static void Choose(string address)
        {
            HouseServer.Keep(Chosen, address, Report);
            HearsTheCommit.Forget();
            Use(null, null);
            _chosen = address;
        }
#else
        private static string Address => Settings.Server;
#endif

        /// <summary>For tests: another server and another phone. Null: the real ones again.</summary>
        public static void Use(GameConnection? server, DeviceAccount? account)
        {
            _server = server;
            _account = account;
        }

        private static GameConnection Connect()
        {
            var address = Address;
            // From the handler itself there is no limit at all: a connection that died without a word would stay in use.
            var http = new YetAnotherHttpHandler
            {
                ConnectTimeout = NetTimes.Connect,
                Http2KeepAliveInterval = NetTimes.Ping,
                Http2KeepAliveTimeout = NetTimes.PingAnswer,
            };
            // Without TLS there is nobody who could agree on HTTP/2, so it has to be said.
            if (address.StartsWith("http:", StringComparison.Ordinal)) http.Http2Only = true;
            HttpMessageHandler way = http;
#if UNITY_EDITOR || GAME_TEST_BUILD
            way = new HearsTheCommit(http);
#endif
            var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = way, DisposeHttpClient = true });
            var waiting = new WaitingRequests(Path.Combine(PhoneFolder.Path, "waiting"), Application.version, NowMs, Report);
            return new GameConnection(channel.CreateCallInvoker(), waiting, NowMs);
        }

        private static ISecretStore Store() =>
#if UNITY_EDITOR
            new EditorOnlySecretStore();
#elif UNITY_IOS
            new KeychainSecretStore();
#elif UNITY_ANDROID
            new KeystoreSecretStore();
#else
#error This app is for iOS and Android. Another platform needs a secure storage of its own first.
#endif

        private static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private static void Report(string problem) => Debug.LogWarning("net: " + problem);

        /// <summary>The editor can start the game twice without loading the code anew.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Use(null, null);
            _settings = null;
#if UNITY_EDITOR || GAME_TEST_BUILD
            _chosen = null;
            HearsTheCommit.Forget();
#endif
        }
    }
}
