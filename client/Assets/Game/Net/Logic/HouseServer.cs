#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Net
{
    /// <summary>
    /// Only in a test build: the game server that a tester runs at home (tools/playtest). It speaks http, because nobody can give it a certificate. A build for the store does not hold
    /// this file and refuses http altogether: AppSettings, TestBuildTests, and tools/phone/check_app.py on the finished files.
    /// </summary>
    public static class HouseServer
    {
        /// <summary>House.Port in tools/playtest.</summary>
        public const int Port = 28211;

        /// <summary>The computer that the emulator runs on: https://developer.android.com/studio/run/emulator-networking. BlueStacks does not write down its own, so the player can choose another one.</summary>
        public const string Emulator = "10.0.2.2";

        public static readonly string Usual = $"http://{Emulator}:{Port}";

        /// <summary>What a player types: 192.168.1.20, or with the port behind it. Null: that is no computer in the house.</summary>
        public static string? Read(string typed)
        {
            var text = typed.Trim();
            if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) text = text.Substring(7);
            text = text.TrimEnd('/');
            var parts = text.Split(':');
            // "192.168.1" is an address for Uri too, and another one than whoever typed it thinks.
            if (parts.Length > 2 || parts[0].Split('.').Length != 4 || !AppSettings.IsNearby(parts[0])) return null;
            var port = Port;
            if (parts.Length == 2 && !(int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out port) && port > 0 && port < 65536)) return null;
            return $"http://{parts[0]}:{port}";
        }

        /// <summary>As a player reads and types it: without the http, and without the usual port.</summary>
        public static string Shown(string address)
        {
            var text = address.StartsWith("http://", StringComparison.Ordinal) ? address.Substring(7) : address;
            return text.EndsWith(":" + Port, StringComparison.Ordinal) ? text.Substring(0, text.LastIndexOf(':')) : text;
        }

        /// <summary>The one that this phone was told. Null: none, or the note cannot be read.</summary>
        public static string? Kept(string file, Action<string> report)
        {
            try { return File.Exists(file) ? Read(File.ReadAllText(file)) : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                report("the address of the server cannot be read: " + e.Message);
                return null;
            }
        }

        /// <summary>It counts for this run also when the phone cannot keep it.</summary>
        public static void Keep(string file, string address, Action<string> report)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, address, new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { report("the address of the server cannot be kept: " + e.Message); }
        }
    }

    /// <summary>The server that a tester has chosen, from the note on the phone at first.</summary>
    public sealed class ServerChoice
    {
        private readonly string _file;
        private readonly Action _drop;
        private readonly Action<string> _report;

        /// <param name="file">Where the phone keeps it.</param>
        /// <param name="given">The server of the build, as long as nobody has chosen another one.</param>
        /// <param name="drop">Lets go of the connection to the old one.</param>
        public ServerChoice(string file, string given, Action drop, Action<string> report)
        {
            (_file, _drop, _report) = (file, drop, report);
            Address = HouseServer.Kept(file, report) ?? given;
        }

        public string Address { get; private set; }

        public void Choose(string address)
        {
            HouseServer.Keep(_file, address, _report);
            Address = address; // before the drop: whoever connects next asks for it
            HearsTheCommit.Forget();
            _drop();
        }
    }

    /// <summary>The server of tools/playtest says in every answer from which commit it is. App and server of one commit fit together, others may not.</summary>
    public sealed class HearsTheCommit : DelegatingHandler
    {
        /// <summary>PlaytestServer.CommitHeader.</summary>
        public const string Header = "game-commit";

        private static volatile string? _heard;

        public HearsTheCommit(HttpMessageHandler inner) : base(inner) { }

        /// <summary>Null: no such server has answered yet.</summary>
        public static string? Heard => _heard;

        public static void Forget() => _heard = null;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var answer = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (answer.Headers.TryGetValues(Header, out var values))
                foreach (var value in values) _heard = value;
            return answer;
        }
    }
}
#endif
