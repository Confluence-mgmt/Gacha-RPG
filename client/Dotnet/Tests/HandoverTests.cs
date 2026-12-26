using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The real client/ci/handover.py on a small pretend project. Everybody can download what it copies. The login is made up and put
    /// together here, as in LicenceTests.
    /// </summary>
    public sealed class HandoverTests
    {
        private const string Mail = "somebody@example.com";
        private const string Machine = "machine-of-nobody";
        private const string Disk = "disk-of-nobody";
        private const string Settings = "ProjectSettings/ProjectSettings.asset";
        private static readonly string Password = new string('n', 6) + "&" + new string('m', 6);
        private static readonly string Serial = "F4-" + string.Join("-", "AB12", "CD34", "EF56", "GH78", "JK90");
        private static readonly string Packed = Convert.ToBase64String(new byte[] { 1, 0, 0, 0 }.Concat(Encoding.ASCII.GetBytes(Serial)).ToArray());

        private static readonly string Licence =
            $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><root>\n  <License id=\"Terms\">\n    <MachineBindings>\n      <Binding Key=\"1\" Value=\"{Disk}\"/>\n    </MachineBindings>\n" +
            $"    <MachineID Value=\"{Machine}\"/>\n    <SerialHash Value=\"hash-of-nobody\"/>\n    <DeveloperData Value=\"{Packed}\"/>\n    <SerialMasked Value=\"{Serial[..^4]}XXXX\"/>\n" +
            "    <StartDate Value=\"2026-12-25T00:00:00\"/>\n  </License>\n</root>\n";

        /// <summary>What goes over. The texts look like Unity's own: fields without a value, commits, ids, names of tests.</summary>
        private static readonly Dictionary<string, string> Wanted = new()
        {
            ["Assets/Settings.meta"] = "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n",
            ["Assets/Settings/Pipeline.asset"] = "%YAML 1.1\n  m_Script: {fileID: 11500000, guid: bf2edee5c58d82540a51f03df9d42094, type: 3}\n",
            ["Assets/Settings/Deep/Renderer2D.asset"] = "  _typelessdata: " + string.Concat(Enumerable.Repeat("00ff3c", 40)) + "\n",
            ["Assets/UniversalRenderPipelineGlobalSettings.asset"] = "  m_Name: UniversalRenderPipelineGlobalSettings\n",
            ["Assets/UniversalRenderPipelineGlobalSettings.asset.meta"] = "guid: 1123456789abcdef0123456789abcdef\n",
            ["Assets/DefaultVolumeProfile.asset"] = "  m_Name: DefaultVolumeProfile\n",
            ["Assets/DefaultVolumeProfile.asset.meta"] = "guid: 2123456789abcdef0123456789abcdef\n",
            ["Assets/Art/UiKit/Resources/Looks/Plain/Pictures/place.png.meta"] = "guid: 3123456789abcdef0123456789abcdef\nTextureImporter:\n  textureShape: 1\n  userData: \n    spriteID: 5e97eb03825dee720800000000000000\n",
            ["Packages/packages-lock.json"] = "{ \"com.cysharp.yetanotherhttphandler\": {\n  \"version\": \"https://github.com/Cysharp/YetAnotherHttpHandler.git?path=src/YetAnotherHttpHandler#c386c1cc48d2e56711c15286cf2769353fdccf07\",\n" +
                "  \"source\": \"git\",\n  \"hash\": \"c386c1cc48d2e56711c15286cf2769353fdccf07\" },\n  \"com.unity.burst\": { \"version\": \"1.8.25\", \"url\": \"https://packages.unity.com\" } }\n",
            [Settings] = "PlayerSettings:\n  companyName: Game\n  cloudProjectId: \n  framebufferDepthMemorylessMode: 0\n  projectName: \n  organizationId: \n  cloudEnabled: 0\n",
            ["ProjectSettings/Packages/com.unity.services/Settings.json"] = "{ \"projectId\": \"\", \"organizationId\": null, \"userId\": 0 }\r\n",
            ["Build/tests/EditMode.xml"] = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<test-run id=\"2\" start-time=\"2026-12-25 20:43:59Z\"><test-case fullname=\"A.B\" result=\"Passed\"/></test-run>",
            ["Build/tests/PlayMode-Game.App.Tests.xml"] = "<test-case fullname=\"Game.App.Tests.BuildListTests.AnyOtherExtraSceneStays(&quot;Assets/Scenes/InitTestScene0f8fad5b-d9cb-469f-a165-70867728950e.unity&quot;)\"/>\n" +
                "  at /home/runner/work/Gacha-RPG/Gacha-RPG/client/Library/PackageCache/com.unity.test-framework@0b7a23ab2e1d/UnityEngine.TestRunner/A.cs:120\n",
        };

        [Test]
        public void TakesTheNamedFilesAndNothingElse()
        {
            var run = Run(root =>
            {
                foreach (var other in new[]
                {
                    "Library/ArtifactDB", "Logs/AssetImportWorker0.log", "Build/tests/raw.log", "Build/other.txt", "UserSettings/a", "Packages/manifest.json", "Assets/Game/A.cs",
                    "Assets/SettingsOfOurs.asset", "Assets/InitTestScene1.unity", "Unity_lic.ulf",
                }) Write(root, other, "x");
            });
            Assert.AreEqual(0, run.Code, run.Shown);
            Assert.AreEqual(Wanted.OrderBy(w => w.Key, StringComparer.Ordinal), run.Handed.OrderBy(w => w.Key, StringComparer.Ordinal), run.Shown);
            foreach (var file in Wanted.Keys) StringAssert.Contains($"handover: {file}\n", run.Shown);
        }

        /// <summary>In a settings file, in a report, in an asset, by turns. And in a file name.</summary>
        [Test]
        public void OneFindStopsEverything()
        {
            var files = new[] { Settings, "Build/tests/PlayMode.xml", "Assets/Settings/Pipeline.asset" };
            var turn = 0;
            foreach (var (what, text) in new[]
            {
                ("mail", Mail), ("another mail", "some.one" + "@" + "example.org"), ("password", Password), ("password in XML", Password.Replace("&", "&amp;")),
                ("serial", Serial), ("serial without dashes", Serial.Replace("-", "")), ("half a serial", Serial[..12]), ("packed serial", Packed),
                ("packed serial of another", Convert.ToBase64String(Encoding.ASCII.GetBytes("\u0001\0\0\0" + Serial.Replace("F4", "F5")))),
                ("machine", Machine), ("machine, packed", Convert.ToBase64String(Encoding.ASCII.GetBytes(Machine))), ("disk", Disk), ("hash", "hash-of-nobody"),
                ("colour", Password.Insert(4, "\u001b[0m")), ("far behind", new string('.', 9000) + Mail),
                ("project", "\n  cloudProjectId: 4711-kp"), ("project name", "\n  projectName: Kpqr"), ("organisation", "\n  organizationId: kpqr"),
                ("project in JSON", "{\"projectId\":\"4711-kp\",\"x\":1}"), ("organisation in JSON", "{\"organization_id\": \"kpqr\"}"), ("user", "\n  userId: kpqr"), ("user, spoken", "user id 4711"), ("machine in XML", "<MachineID Value=\"kpqr\"/>"),
                ("organisation behind an empty project", "{\"projectId\":\"\",\"organizationId\":\"kpqr\"}"),
                ("Unity's user", "{\"unityUserId\":\"kpqr\"}"), ("the old user", "genesisUserId: 4711"), ("organisations", "{\"organizationForeignKeys\": \"4711,4712\"}"),
                ("a list of organisations", "{\"organizationForeignKeys\": [ \"4711\"]}"), ("account", "\"accountId\" : \"kpqr\""), ("device", "deviceId=kpqr"), ("refresh", "{\"refreshToken\":\"kpqr\"}"),
                ("a list in YAML", "\n  organizationForeignKeys:\n  - 4711"), ("a list of a longer name", "\n  old_unityUserId:\n  - 4711"), ("further in", "\n  organizationForeignKeys: \n    - 4711"), ("later in YAML", "\n  organizationForeignKeys:\n  - 0\n  - \n  - 4711"),
                ("a list of fields", "\n  organization:\n  - x: 4711"), ("later in a list", "{\"organizationForeignKeys\": [\"\", 0, \"4711\"]}"), ("a list over lines", "{\"organizationForeignKeys\": [\n    \"\",\n    \"4711\"\n  ]}"),
                ("a list in the next line", "{\"organizationForeignKeys\":\n  [ \"4711\" ]}"), ("later in one text", "{\"organizationForeignKeys\":\"0,4711\"}"), ("later without quotes", "\n  organizationForeignKeys: 0,4711"),
                ("the next line", "\n  unityUserId:\n    kpqr"), ("the next line, no space", "\n  unityUserId:\n  kp:qr"), ("the next line in JSON", "{\"accountId\":\n  \"kpqr\",\n \"x\": 1}"), ("the next line in XML", "<userId>\n  4711\n</userId>"), ("an empty line between", "\n  deviceId:\n\n    kpqr"),
                ("session", "access token " + "aB3dE6gH" + "iJ..."),
            })
            {
                var file = files[turn++ % files.Length];
                var run = Run(root => File.AppendAllText(Path.Combine(root, file), " " + text + "\n"));
                Assert.AreEqual(1, run.Code, $"{what} in {file}: {run.Shown}");
                Assert.IsEmpty(run.Handed, what);
                StringAssert.Contains($"handover: {file} holds ", run.Shown);
                StringAssert.DoesNotContain(text.Trim(), run.Shown, what);
            }
            foreach (var value in new[] { Mail, Machine, Disk, "hash-of-nobody" })
            {
                var named = Run(root => Write(root, $"ProjectSettings/{value}.json", "{}"));
                Assert.AreEqual(1, named.Code);
                StringAssert.DoesNotContain(value, named.Shown);
            }
        }

        /// <summary>The next time takes a minute: which shape, which line, which test. Never the value, also when it is in the name of the test.</summary>
        [Test]
        public void SaysWhereItFoundSomething()
        {
            string Case(string method, string value, string output = "") =>
                $"<test-case id=\"1\" name=\"{method}(&quot;{value}&quot;)\" fullname=\"A.B.{method}(&quot;{value}&quot;)\" methodname=\"{method}\" classname=\"A.B\"" +
                (output == "" ? "/>\n" : $">\n<output><![CDATA[one\r\ntwo {output}\n]]></output>\n</test-case>\n");
            var other = "some.one" + "@" + "example.org";
            var bearer = "Bearer " + "kpqr4711";
            var token = "access token " + "aB3dE6gH" + "iJ";
            var run = Run(root =>
            {
                File.WriteAllText(root + "/Build/tests/PlayMode.xml", "<test-run>\n" + Case("Fine", "x") + Case("InTheName", other) + Case("InTheOutput", "x", bearer) + $"behind it {token}\n" +
                    Case("Fine", "x") + $"{Serial} behind it\n" + $"<test-case methodname=\"M\" classname=\"{Serial.Replace("-", "")}\" fullname=\"{Password.Replace("&", "&amp;")}\"/>\n");
                File.AppendAllText(root + "/" + Settings, "  userId: kpqr\n");
            });
            Assert.AreEqual(1, run.Code);
            Assert.AreEqual(new[]
            {
                $"handover: {Settings} holds an id of the account, line 8",
                "handover: Build/tests/PlayMode.xml holds something that looks like a login (a mail address, or a name before @), line 3 in A.B.InTheName",
                "handover: Build/tests/PlayMode.xml holds something that looks like a login (what follows Bearer), line 6 in A.B.InTheOutput",
                "handover: Build/tests/PlayMode.xml holds something that looks like a login (an access token), line 9",
                "handover: Build/tests/PlayMode.xml holds a value of the login or the licence, line 11",
                "handover: Build/tests/PlayMode.xml holds something that looks like a login (a serial), line 11",
            }, run.Shown.Split('\n').Where(l => l.Contains(" holds ") && !l.Contains("line 12")));
            // Here the name of the class is a find itself, so no test is named.
            StringAssert.Contains("holds a value of the login or the licence, line 12\n", run.Shown);
            StringAssert.DoesNotContain("line 12 in", run.Shown);
            foreach (var value in new[] { other, "kpqr", "4711", token[^10..], Serial, Password, Machine }) StringAssert.DoesNotContain(value, run.Shown);
        }

        /// <summary>
        /// The names of the tests that Unity runs too, made by NUnit as Unity makes them, and every text in the code of the app and its
        /// tests. One that looks like a login makes the Unity run red, and that shows only after the merge. What a test puts together
        /// while it runs in Unity is not in here.
        /// </summary>
        [Test]
        public void OurOwnTestsDoNotLookLikeALogin()
        {
            var all = new NUnit.Framework.Api.DefaultTestAssemblyBuilder().Build(typeof(HandoverTests).Assembly, new Dictionary<string, object>());
            // The rules of the project itself run in dotnet only, and they are full of made-up logins.
            var tests = Cases(all).Where(t => !t.ClassName!.StartsWith("Game.Client.Tests.", StringComparison.Ordinal)).ToArray();
            Assert.That(tests.Length, Is.GreaterThan(100));
            var names = tests.Select(t => $"<test-case fullname=\"{System.Security.SecurityElement.Escape(t.FullName)}\" methodname=\"{t.MethodName}\" classname=\"{t.ClassName}\"/>");
            var files = Directory.GetFiles(ClientFolder.Path + "/Assets", "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/Assets/Plugins/")).ToArray();
            var texts = files.SelectMany(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(preprocessorSymbols: new[] { "UNITY_EDITOR", "UNITY_INCLUDE_TESTS" })).GetRoot().DescendantTokens()
                .Where(t => t.IsKind(SyntaxKind.StringLiteralToken) || t.IsKind(SyntaxKind.InterpolatedStringTextToken))
                .Select(t => $"<test-case classname=\"{Path.GetFileNameWithoutExtension(file)}\" methodname=\"text\">{t.ValueText.Replace('\n', ' ').TrimEnd()}</test-case>"));
            var run = Run(root =>
            {
                File.WriteAllLines(root + "/Build/tests/PlayMode.xml", names);
                File.WriteAllLines(root + "/Build/tests/EditMode.xml", texts);
            });
            Assert.AreEqual(0, run.Code, run.Shown);
        }

        private static IEnumerable<NUnit.Framework.Interfaces.ITest> Cases(NUnit.Framework.Interfaces.ITest test) => test.IsSuite ? test.Tests.SelectMany(Cases) : new[] { test };

        /// <summary>"00000000" stands in the licence file of a machine without a number for its disk, and in many of Unity's ids.</summary>
        [TestCase("00000000", 0)]
        [TestCase("01201201", 0)]
        [TestCase("01230123", 1)]
        public void AValueThatIsNobodysStopsNothing(string disk, int code)
        {
            var run = Run(root => File.AppendAllText(Path.Combine(root, Settings), $"  guid: {disk}deadbeef\n"), new() { ["UNITY_LICENSE"] = Licence.Replace(Disk, disk) });
            Assert.AreEqual(code, run.Code, run.Shown);
        }

        /// <summary>The fields of an account without a value, as Unity writes them into every project.</summary>
        [Test]
        public void EmptyFieldsOfTheAccountStopNothing()
        {
            var run = Run(root => File.AppendAllText(Path.Combine(root, Settings), "  unityUserId: \n  accountId: 0\n  deviceId: null\n  { \"organizationForeignKeys\": [], \"refreshToken\": \"\" }\n" +
                "  organizationForeignKeys:\n  - 0\n  - \n  cloudEnabled: 1\n  - userId: \n    x: 1\n  - userId:\n  - accountId: \n- userId:\n- other: 1\n  unityUserId: \n\n  m_Name: x\n{ \"accountId\":\n  \"\",\n  \"userId\": [\n    \"\",\n    null\n  ],\n" +
                "  \"deviceId\": \"\"\n}\n<userId>\n</userId>\n  organizationId: \n--- !u!1 &1\n  machineId:"));
            Assert.AreEqual(0, run.Code, run.Shown);
        }

        /// <summary>Nobody can look through them, and a link could lead anywhere.</summary>
        [Test]
        public void LinksAndPackedFilesStayHere()
        {
            var run = Run(root =>
            {
                Write(root, "secret.txt", "x");
                Directory.CreateDirectory(root + "/home");
                Write(root, "home/licence", "x");
                File.CreateSymbolicLink(root + "/ProjectSettings/link.asset", root + "/secret.txt");
                Directory.CreateSymbolicLink(root + "/Assets/Settings/folder", root + "/home");
                File.WriteAllBytes(root + "/ProjectSettings/packed.asset", new byte[] { 65, 0, 66 });
                File.WriteAllBytes(root + "/ProjectSettings/strange.asset", new byte[] { 65, 0xff, 66 });
            });
            Assert.AreEqual(0, run.Code, run.Shown);
            Assert.That(run.Handed.Keys, Is.EquivalentTo(Wanted.Keys));
            foreach (var file in new[] { "a link: ProjectSettings/link.asset", "a link: Assets/Settings/folder", "no plain text: ProjectSettings/packed.asset", "no plain text: ProjectSettings/strange.asset" })
                StringAssert.Contains(file, run.Shown);
        }

        /// <summary>The screens go into a folder of their own: the pictures as they are, and all that says what is on them.</summary>
        [Test]
        public void Captures()
        {
            var files = new Dictionary<string, byte[]>
            {
                ["home/captures.json"] = Text("{ \"screen\": \"home\" }"),
                ["home/tokens.json"] = Text("{}"),
                ["home/tall-normal/layout.json"] = Text("{ \"sha256\": { \"picture.png\": \"" + string.Concat(Enumerable.Repeat("0a1b2c3d", 8)) + "\" }, \"text\": \"184,250\" }"),
                ["home/tall-normal/words.txt"] = Text("Quests\n"),
                ["home/tall-normal/picture.png"] = Png.Of(1080, 2340),
                ["home/tall-normal/bare.png"] = Png.Of(1080, 2340, 9),
                ["battle-fight/tablet-normal/words.txt"] = Text("Wave 1\n"),
                ["battle-fight/tablet-normal/picture.png"] = Png.Of(1440, 1920),
                ["check.txt"] = Text("pictures: ok\n"),
                ["index.html"] = Text("<!doctype html>"),
            };
            void All(string root)
            {
                foreach (var (name, data) in files) Bytes(root, name, data);
            }
            var good = Run(All);
            Assert.AreEqual(0, good.Code, good.Shown);
            Assert.That(good.Handed.Keys, Is.EquivalentTo(Wanted.Keys), "the other download has none of them");
            Assert.AreEqual(files.OrderBy(f => f.Key, StringComparer.Ordinal), good.Pictures.OrderBy(f => f.Key, StringComparer.Ordinal));
            StringAssert.Contains("handover: 2 pictures of screens\n", good.Shown);

            // What is no picture, or more than one, or nobody can say what is written on it, stays here. The rest goes.
            foreach (var (name, data, why) in new[]
            {
                ("home/tall-normal/bare.png", Png.With("tEXt", Text("Author\0me")), "more than a picture in it: a part tEXt"),
                ("home/tall-normal/bare.png", Png.With("eXIf", Text("somewhere")), "more than a picture in it: a part eXIf"),
                ("home/tall-normal/bare.png", Png.Of(9, 9).Concat(Text("more")).ToArray(), "more behind its end"),
                ("home/tall-normal/bare.png", Png.Of(9, 9)[..^20], "broken or cut off"),
                ("home/tall-normal/bare.png", Png.Of(9, 9, extra: 5), "more or less in it than its pixels"),
                ("home/tall-normal/bare.png", Text("GIF89a"), "no PNG file"),
                ("home/small-normal/picture.png", Png.Of(9, 9), "nobody wrote down what it says"),
                ("home/tall-normal/other.png", Png.Of(9, 9), "no capture"),
                ("home/tall-normal/raw.log", Text("x"), "no capture"),
                ("home/clip/deep/picture.png", Png.Of(9, 9), "no capture"),
                ("Home/tall-normal/picture.png", Png.Of(9, 9), "no capture"),
            })
            {
                var run = Run(root =>
                {
                    All(root);
                    Bytes(root, name, data);
                });
                Assert.AreEqual(0, run.Code, run.Shown);
                StringAssert.Contains($"handover: left here, {why}: Build/captures/{name}\n", run.Shown);
                CollectionAssert.DoesNotContain(run.Pictures.Keys, name);
                Assert.AreEqual(files.Count - (files.ContainsKey(name) ? 1 : 0), run.Pictures.Count, name);
            }

            // One find stops all of it, in both folders.
            foreach (var (name, text) in new[]
            {
                ("home/tall-normal/words.txt", "Player\n" + Mail), ("home/tall-normal/layout.json", "{ \"text\": \"" + Machine + "\" }"), ("check.txt", "User ID 4711"), ("index.html", Password), ("home/captures.json", "{\"userId\": \"kpqr\"}"),
            })
            {
                var run = Run(root =>
                {
                    All(root);
                    Bytes(root, name, Text(text));
                });
                Assert.AreEqual(1, run.Code, name);
                StringAssert.Contains($"handover: Build/captures/{name} holds ", run.Shown);
                Assert.IsEmpty(run.Handed);
                Assert.IsEmpty(run.Pictures);
                foreach (var value in new[] { Mail, Machine, Password }) StringAssert.DoesNotContain(value, run.Shown);
            }
            StringAssert.Contains("a link: Build/captures", Run(root => { Directory.CreateDirectory(root + "/Build"); Directory.CreateSymbolicLink(root + "/Build/captures", root); }).Shown);
            Assert.IsEmpty(Run(_ => { }).Pictures, "none were made: that is said elsewhere");
        }

        private static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

        private static void Bytes(string root, string name, byte[] data)
        {
            var path = Path.Combine(root, "Build/captures", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
        }

        /// <summary>Its one line is scrambled by Unity: the search would find nothing in it, whatever it says.</summary>
        [Test]
        public void WhatNobodyCanReadStaysHere()
        {
            var run = Run(root => Write(root, "ProjectSettings/PackageManager.policy", "bm90aGluZyByZWFs"));
            Assert.AreEqual(0, run.Code, run.Shown);
            Assert.That(run.Handed.Keys, Is.EquivalentTo(Wanted.Keys));
            StringAssert.Contains("left here, scrambled: ProjectSettings/PackageManager.policy", run.Shown);
        }

        /// <summary>A search for nothing finds nothing.</summary>
        [TestCase("UNITY_EMAIL", "")]
        [TestCase("UNITY_PASSWORD", " ")]
        [TestCase("UNITY_PASSWORD", "xyz")]
        [TestCase("UNITY_LICENSE", "")]
        [TestCase("UNITY_LICENSE", "no licence file")]
        public void WithoutTheLoginNothingGoesOver(string name, string value)
        {
            var run = Run(_ => { }, new() { [name] = value });
            Assert.AreNotEqual(0, run.Code);
            Assert.IsEmpty(run.Handed);
        }

        [Test]
        public void OnlyIntoANewFolder()
        {
            var run = Run(root => Write(root, "../out/old.txt", "x"));
            Assert.AreNotEqual(0, run.Code);
            Assert.AreEqual(new[] { "old.txt" }, run.Handed.Keys);
        }

        [Test]
        public void SettingsAloneAreEnough()
        {
            var run = Run(root => Directory.Delete(root + "/Build", true));
            Assert.AreEqual(0, run.Code, run.Shown);
            Assert.AreEqual(Wanted.Count - 2, run.Handed.Count);
        }

        /// <summary>So that a file nobody thought of shows up in the log.</summary>
        [Test]
        public void NamesWhatElseUnityWrote()
        {
            var run = Run(root =>
            {
                Assert.AreEqual(0, ClientFolder.Run("git", "", null, "init", "-q", root).Code);
                Write(root, "Assets/Surprise.asset", "x");
            });
            Assert.AreEqual(0, run.Code, run.Shown);
            StringAssert.Contains("it stays here: ?? Assets/Surprise.asset", run.Shown);
            StringAssert.DoesNotContain("it stays here: ?? " + Settings, run.Shown);
            StringAssert.Contains($"handed over, not as in the repo: ?? {Settings}\n", run.Shown);
        }

        /// <summary>What is committed and came out the same is not named: only then does the log say whether Unity still changes something.</summary>
        [Test]
        public void NamesWhatUnityChangedAgain()
        {
            var run = Run(root =>
            {
                void Git(params string[] words) => Assert.AreEqual(0, ClientFolder.Run("git", "", null, new[] { "-C", root, "-c", "user.name=t", "-c", "user.email=t@t.invalid", "-c", "commit.gpgsign=false" }.Concat(words).ToArray()).Code);
                Git("init", "-q");
                Git("add", "-A");
                Git("commit", "-q", "-m", "x");
                File.AppendAllText(root + "/" + Settings, "  m_New: 1\n");
            });
            Assert.AreEqual(0, run.Code, run.Shown);
            Assert.AreEqual(new[] { "handover: handed over, not as in the repo:  M " + Settings }, run.Shown.Split('\n').Where(l => l.Contains("not as in the repo")));
        }

        private static void Write(string root, string name, string text)
        {
            var path = Path.GetFullPath(Path.Combine(root, name));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        private static (int Code, string Shown, Dictionary<string, string> Handed, Dictionary<string, byte[]> Pictures) Run(Action<string> change, Dictionary<string, string>? login = null)
        {
            var temp = Directory.CreateTempSubdirectory("client-handover-").FullName;
            try
            {
                var root = temp + "/client";
                foreach (var file in new[] { "handover.py", "serial.py", "redact.py", "png.py" }) Write(root, "ci/" + file, ClientFolder.Read("ci/" + file));
                foreach (var (name, text) in Wanted) Write(root, name, text);
                change(root);
                var environment = new Dictionary<string, string> { ["UNITY_SERIAL"] = "", ["UNITY_LICENSE"] = Licence, ["UNITY_EMAIL"] = Mail, ["UNITY_PASSWORD"] = Password };
                foreach (var (name, value) in login ?? new()) environment[name] = value;
                var (code, all) = ClientFolder.Run("python3", "", environment, "-I", root + "/ci/handover.py", temp + "/out", temp + "/pictures");
                // Orders to GitHub's machine, which hides these values from there on: LicenceTests.
                var shown = string.Join("\n", all.Split('\n').Where(l => !l.StartsWith("::add-mask::", StringComparison.Ordinal)));
                var handed = !Directory.Exists(temp + "/out") ? new() : Directory.GetFiles(temp + "/out", "*", SearchOption.AllDirectories)
                    .ToDictionary(f => Path.GetRelativePath(temp + "/out", f), File.ReadAllText);
                var pictures = !Directory.Exists(temp + "/pictures") ? new() : Directory.GetFiles(temp + "/pictures", "*", SearchOption.AllDirectories)
                    .ToDictionary(f => Path.GetRelativePath(temp + "/pictures", f), File.ReadAllBytes);
                return (code, shown, handed, pictures);
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
