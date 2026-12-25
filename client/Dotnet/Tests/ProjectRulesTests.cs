using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game.App;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The rules of the Unity project that can be read from its files. They run without Unity.</summary>
    public sealed class ProjectRulesTests
    {
        private static readonly string Client = FindClient();

        [Test]
        public void MetaFilesComplete()
        {
            var (code, text) = Meta("check", Client);
            Assert.AreEqual(0, code, text);
        }

        [Test]
        public void EachMetaFaultIsRed()
        {
            foreach (var (name, damage, says) in new (string, Action<string>, string)[]
            {
                ("nothing wrong", _ => { }, "meta: ok"),
                ("a file without .meta", root => File.Delete(root + "/Assets/A/One.cs.meta"), "Assets/A/One.cs has no .meta"),
                ("a folder without .meta", root => File.Delete(root + "/Assets/A.meta"), "Assets/A has no .meta"),
                ("a .meta left behind", root => File.Delete(root + "/Assets/A/One.cs"), "Assets/A/One.cs.meta belongs to nothing"),
                ("two with one guid", root => File.Copy(root + "/Assets/A/One.cs.meta", root + "/Assets/A/Two.cs.meta", true), "have the same guid"),
                ("no guid", root => File.WriteAllText(root + "/Assets/A/One.cs.meta", "fileFormatVersion: 2\n"), "has no guid"),
                ("a package without .meta", root => File.Delete(root + "/Packages/own/package.json.meta"), "Packages/own/package.json has no .meta"),
            })
            {
                var root = Directory.CreateTempSubdirectory("client-meta-").FullName;
                try
                {
                    Directory.CreateDirectory(root + "/Assets/A/.hidden");
                    Directory.CreateDirectory(root + "/Assets/A/Ignored~");
                    Directory.CreateDirectory(root + "/Packages/own");
                    foreach (var file in new[] { "Assets/A/One.cs", "Assets/A/Two.cs", "Assets/A/.hidden/x", "Assets/A/Ignored~/x", "Packages/own/package.json", "Packages/manifest.json" })
                        File.WriteAllText(Path.Combine(root, file), "");
                    Assert.AreEqual(0, Meta("fix", root).Code);
                    damage(root);
                    var (code, text) = Meta("check", root);
                    Assert.AreEqual(says == "meta: ok" ? 0 : 1, code, name + ": " + text);
                    StringAssert.Contains(says, text, name);
                }
                finally { Directory.Delete(root, true); }
            }
        }

        [Test]
        public void FeatureRegistersItself()
        {
            var game = Path.Combine(Client, "Assets/Game");
            var features = Directory.GetDirectories(game).Select(d => Path.GetFileName(d)!).ToArray();
            Assert.IsNotEmpty(features);
            Assert.IsEmpty(Directory.GetFiles(game, "*.cs"), "code belongs in a feature folder");

            foreach (var feature in features)
            {
                var path = Path.Combine(game, feature, $"Game.{feature}.asmdef");
                Assert.IsTrue(File.Exists(path), $"{feature} has no Game.{feature}.asmdef");
                Assert.AreEqual($"Game.{feature}", Name(path));
            }

            // App is shared. If it named a feature, that feature would need a change to a shared file.
            foreach (var path in Directory.GetFiles(Path.Combine(game, "App"), "*.asmdef", SearchOption.AllDirectories))
                foreach (var feature in features.Where(f => f != "App"))
                    CollectionAssert.DoesNotContain(References(path), $"Game.{feature}", $"{path} knows the feature {feature}");
        }

        [Test]
        public void EveryAssemblyNameIsUsedOnce()
        {
            var names = Definitions().Select(Name).ToArray();
            Assert.That(names, Is.Unique);
            foreach (var path in Definitions())
                foreach (var reference in References(path).Where(r => r.StartsWith("Game.", StringComparison.Ordinal)))
                    CollectionAssert.Contains(names, reference, $"{path} refers to {reference}, which does not exist");
        }

        [Test]
        public void FourScenesInTheBuildList()
        {
            var list = Read("ProjectSettings/EditorBuildSettings.asset");
            var listed = Regex.Matches(list, @"enabled: 1\s+path: (\S+)\s+guid: ([0-9a-f]{32})").Select(m => (Path: m.Groups[1].Value, Guid: m.Groups[2].Value)).ToArray();
            Assert.AreEqual(SceneNames.All.Select(n => $"Assets/Scenes/{n}.unity"), listed.Select(l => l.Path));
            Assert.AreEqual(SceneNames.All.Count, Directory.GetFiles(Path.Combine(Client, "Assets/Scenes"), "*.unity").Length, "a fifth scene");

            var frame = Guid("Assets/Game/App/SceneFrame.cs");
            foreach (var (path, guid) in listed)
            {
                Assert.AreEqual(Guid(path), guid, path);
                StringAssert.Contains($"guid: {frame}, type: 3", Read(path), $"{path} does not hold the SceneFrame");
            }
        }

        [TestCase("ProjectVersion.txt", "m_EditorVersion: 6000.3.31f1")]
        [TestCase("EditorSettings.asset", "m_SerializationMode: 2", Description = "Force Text")]
        [TestCase("VersionControlSettings.asset", "m_Mode: Visible Meta Files")]
        [TestCase("ProjectSettings.asset", "defaultScreenOrientation: 0", Description = "Portrait, and nothing else")]
        [TestCase("ProjectSettings.asset", "iOSTargetOSVersionString: 16.0")]
        [TestCase("ProjectSettings.asset", "AndroidMinSdkVersion: 29", Description = "Android 10")]
        [TestCase("ProjectSettings.asset", "AndroidTargetArchitectures: 2", Description = "ARM64")]
        [TestCase("ProjectSettings.asset", "activeInputHandler: 1", Description = "The new input system")]
        public void Settings(string file, string line) =>
            CollectionAssert.Contains(Read("ProjectSettings/" + file).Split('\n').Select(l => l.Trim()), line);

        [Test]
        public void SharedCodeIsLinkedNeverCopied()
        {
            var package = Path.Combine(Client, "Packages/com.game.shared");
            foreach (var (name, home) in new[] { ("Game.Sim", "sim"), ("Game.Contracts", "shared"), ("Game.Strings", "shared") })
            {
                var linked = Path.Combine(package, name, "Linked");
                Assert.IsTrue(Directory.Exists(linked), "run client/ci/prepare.sh first");
                var source = Path.GetFullPath(Path.Combine(Client, "..", home, name));
                var targets = Directory.GetFiles(linked, "*.cs", SearchOption.AllDirectories)
                    .Select(f => new FileInfo(f).ResolveLinkTarget(true)?.FullName ?? f + " is a copy");
                Assert.That(targets, Is.EquivalentTo(Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !Regex.IsMatch(Path.GetRelativePath(source, f), @"(^|/)(bin|obj)/"))));

                // No engine in the shared code: the server has none.
                StringAssert.Contains("\"noEngineReferences\": true", File.ReadAllText(Path.Combine(package, name, name + ".asmdef")));
            }
            Assert.IsEmpty(Directory.GetFiles(package, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/Linked/")));
        }

        [TestCase("Unity -username someone@example.com -batchmode", "someone@example.com")]
        [TestCase("Serial F4-AB12-" + "CD34-EF56-GH78-XXXX is in use", "AB12", Description = "made up, in two parts for our own key scan")]
        [TestCase("Machine Id: 0123abcd rejected", "0123abcd")]
        [TestCase("the word was hunter2-hunter2.", "hunter2-hunter2")]
        public void ThePublicLogShowsNoLogin(string line, string hidden)
        {
            var (code, text) = Python("redact.py", line, new Dictionary<string, string> { ["UNITY_PASSWORD"] = "hunter2-hunter2" });
            Assert.AreEqual(0, code, text);
            StringAssert.DoesNotContain(hidden, text);
            StringAssert.Contains(line.Split(' ')[0], text);
        }

        private static (int Code, string Text) Meta(string what, string root) => Python("meta.py", "", new Dictionary<string, string>(), what, root);

        private static (int Code, string Text) Python(string script, string input, Dictionary<string, string> environment, params string[] arguments)
        {
            var start = new ProcessStartInfo("python3") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "-I", Path.Combine(Client, "ci", script) }.Concat(arguments)) start.ArgumentList.Add(argument);
            foreach (var pair in environment) start.Environment[pair.Key] = pair.Value;
            using var run = Process.Start(start)!;
            run.StandardInput.Write(input);
            run.StandardInput.Close();
            var text = run.StandardOutput.ReadToEnd() + run.StandardError.ReadToEnd();
            run.WaitForExit();
            return (run.ExitCode, text);
        }

        private static IEnumerable<string> Definitions() => new[] { "Assets", "Packages" }
            .SelectMany(d => Directory.GetFiles(Path.Combine(Client, d), "*.asmdef", SearchOption.AllDirectories));

        private static string Name(string path) => JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("name").GetString()!;

        private static string[] References(string path) =>
            JsonDocument.Parse(File.ReadAllText(path)).RootElement.TryGetProperty("references", out var list)
                ? list.EnumerateArray().Select(r => r.GetString()!).ToArray()
                : Array.Empty<string>();

        private static string Guid(string path) => Regex.Match(Read(path + ".meta"), "^guid: (.+)$", RegexOptions.Multiline).Groups[1].Value;

        private static string Read(string path) => File.ReadAllText(Path.Combine(Client, path));

        private static string FindClient()
        {
            var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "ProjectSettings"))) folder = folder.Parent;
            return folder?.FullName ?? throw new InvalidOperationException("no ProjectSettings folder above the tests");
        }
    }
}
