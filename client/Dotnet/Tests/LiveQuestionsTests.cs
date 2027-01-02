using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Contracts;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// A question over a live connection has no time limit of its own, and nobody notices when it is forgotten: until a part of the server stands still and a player waits for
    /// ever. So each goes through Hubs.InTimeAsync (client/Assets/Game/Net/Logic/Hubs.cs), also one that is written tomorrow.
    /// </summary>
    public sealed class LiveQuestionsTests
    {
        private static readonly Type[] HubTypes = typeof(IRoomHub).Assembly.GetTypes().Where(type => type.IsInterface && Regex.IsMatch(type.Name, "^I[A-Za-z]+Hub$")).ToArray();

        private static readonly string Questions = string.Join("|", HubTypes.SelectMany(hub => hub.GetMethods()).Select(question => question.Name).Distinct());

        [Test]
        public void EachHasATimeLimit()
        {
            CollectionAssert.IsSupersetOf(HubTypes, new[] { typeof(IRoomHub), typeof(IMatchHub) });
            var files = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets", "Game"), "*.cs", SearchOption.AllDirectories).Where(file => !file.Replace('\\', '/').Contains("/Tests/"))
                .Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file))).Where(file => HubTypes.Any(hub => file.Text.Contains(hub.Name))).ToArray();
            Assert.That(files, Is.Not.Empty);
            var faults = files.SelectMany(file => Forgotten(file.Text).Select(line => file.Name + ": " + line)).ToArray();
            Assert.IsEmpty(faults, "no time limit, put Hubs.InTimeAsync(...) around it:\n" + string.Join("\n", faults));
        }

        [TestCase("var answer = await hub.Join(way);", 1)]
        [TestCase("var answer = await _hub!.Leave(way);", 1)]
        [TestCase("try { return await ask(hub); }", 1)]
        [TestCase("var answer = await Hubs.InTimeAsync(hub.Join(way));", 0)]
        [TestCase("SitAsync(hub => hub.Join(way));", 0, Description = "whoever asks it has the limit")]
        [TestCase("try { return await Hubs.InTimeAsync(ask(hub)); }", 0)]
        public void ItFindsWhoForgot(string line, int faults) => Assert.AreEqual(faults, Forgotten(line).Length);

        private static string[] Forgotten(string text) => text.Split('\n').Where(line => Regex.IsMatch(line, $@"(?<!InTimeAsync\()(?<!=> )\b_?hub[?!]*\.({Questions})\(") || Regex.IsMatch(line, @"(?<!InTimeAsync\()\bask\(_?hub\)")).Select(line => line.Trim()).ToArray();
    }
}
