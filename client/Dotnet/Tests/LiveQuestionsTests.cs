using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Net;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// A question over a live connection has no time limit of its own, and nobody notices when it is forgotten: until a part of the server stands still and a player waits for
    /// ever. So only Live (client/Assets/Game/Net/Logic/Live.cs) holds the hub, and every question goes through its limit. Here it is held that nobody gets a hub past it.
    /// </summary>
    public sealed class LiveQuestionsTests
    {
        private static readonly Type[] HubTypes = typeof(IRoomHub).Assembly.GetTypes()
            .Where(type => type.IsInterface && type.GetInterfaces().Any(i => i.IsGenericType && i.Name.StartsWith("IStreamingHub", StringComparison.Ordinal))).ToArray();

        [Test]
        public void NobodyHoldsAHub()
        {
            CollectionAssert.IsSupersetOf(HubTypes, new[] { typeof(IRoomHub), typeof(IMatchHub) });
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets", "Game"), "*.cs", SearchOption.AllDirectories).Where(file => !file.Replace('\\', '/').Contains("/Tests/"))
                .Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file))).ToArray();
            Assert.That(files.Count(file => HubTypes.Any(hub => file.Text.Contains(hub.Name))), Is.GreaterThan(1));
            var faults = files.SelectMany(file => Held(file.Text, file.Name == "Hubs.cs").Select(where => file.Name + ": " + where)).ToArray();
            Assert.IsEmpty(faults, "a hub without a time limit, take it from Hubs.ConnectAsync and ask with Live.AskAsync:\n" + string.Join("\n", faults));
        }

        [TestCase("private IRoomHub? _hub;", 1)]
        [TestCase("private Task<IRoomHub>\n    _hub;", 1)]
        [TestCase("void Do(Game.Contracts.IMatchHub hub) { }", 1)]
        [TestCase("var hub = await StreamingHubClient\n    .ConnectAsync<A, B>(server, ear);", 1)]
        [TestCase("private Live<IRoomHub>? _hub;", 0)]
        [TestCase("Task<Game.Net.Live<Game.Contracts.IRoomHub>>", 0)]
        [TestCase("AskAsync(Func<IRoomHub, Task<RoomAnswer>> ask)", 0)]
        [TestCase("server.ConnectAsync<IRoomHub, IRoomHubReceiver>(receiver)", 0)]
        [TestCase("/// The wait (IMatchHub), from the tap to the room.", 0)]
        public void ItFindsWhoDoes(string text, int faults) => Assert.AreEqual(faults, Held(text, false).Length);

        /// <summary>And Live itself gives it to nobody but a question.</summary>
        [Test]
        public void LiveKeepsIt()
        {
            var all = typeof(Live<IRoomHub>).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(member => member.Name).ToArray();
            CollectionAssert.AreEquivalent(new[] { "AskAsync", "EndAsync", "GoneAsync" }, all);
        }

        private static string[] Held(string text, bool mayConnect)
        {
            var code = Regex.Replace(text, "//.*", "");
            var names = string.Join("|", HubTypes.Select(hub => hub.Name));
            return Regex.Matches(code, $@"(?<!(?:Live<|Func<|ConnectAsync<)(?:[A-Za-z]+\.)*)\b(?:{names})\b").Select(match => match.Value)
                .Concat(mayConnect ? Array.Empty<string>() : Regex.Matches(code, @"\bStreamingHubClient\s*\.").Select(match => match.Value)).ToArray();
        }
    }
}
