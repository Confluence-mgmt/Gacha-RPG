using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.App;
using Game.Net;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// What can be read from the parts of the start that only a phone runs. Whether the Keychain and the Keystore then do what
    /// their makers say shows only on a phone.
    /// </summary>
    public sealed class PhoneStorageTests
    {
        private static readonly string Game = Path.Combine(ClientFolder.Path, "Assets/Game");

        [TestCase("UNITY_IOS")]
        [TestCase("UNITY_ANDROID")]
        [TestCase("UNITY_EDITOR")]
        public void NobodyUsesPlayerPrefs(string place)
        {
            var files = Directory.GetFiles(Game, "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            // The name in a comment is fine, so only the code is read. The place matters: what is behind another #if is no code.
            var users = files.Where(f => Parse(f, place).GetRoot().DescendantTokens().Any(t => t.ValueText == "PlayerPrefs"));
            Assert.IsEmpty(users);
        }

        [TestCase("UNITY_IOS", "KeychainSecretStore")]
        [TestCase("UNITY_ANDROID", "KeystoreSecretStore")]
        public void EachPhoneHasItsOwnStoreAndNoStandIn(string phone, string store)
        {
            Assert.AreEqual(new[] { store }, Stores(phone).ToArray());
            Assert.AreEqual(new[] { store }, Made(phone).ToArray());
            // The editor of somebody who builds for this phone.
            Assert.AreEqual(new[] { "EditorOnlySecretStore" }, Stores(phone, "UNITY_EDITOR").ToArray());
            Assert.AreEqual(new[] { "EditorOnlySecretStore" }, Made(phone, "UNITY_EDITOR").ToArray());
        }

        /// <summary>The robot's stand-in is an open file. It is there in a test build for Linux, and nowhere else.</summary>
        [Test]
        public void TheOpenFileOfTheRobotIsInNoPhone()
        {
            Assert.AreEqual(new[] { "RobotSecretStore" }, Stores("UNITY_STANDALONE", "UNITY_STANDALONE_LINUX", "GAME_TEST_BUILD").ToArray());
            Assert.AreEqual(new[] { "RobotSecretStore" }, Made("UNITY_STANDALONE", "UNITY_STANDALONE_LINUX", "GAME_TEST_BUILD").ToArray());
            foreach (var phone in new[] { "UNITY_IOS", "UNITY_ANDROID" })
                foreach (var more in new[] { "GAME_TEST_BUILD", "DEVELOPMENT_BUILD" }) CollectionAssert.DoesNotContain(Stores(phone, more).Concat(Made(phone, more)).ToArray(), "RobotSecretStore");
            StringAssert.Contains("#error", string.Join("\n", Trees("UNITY_STANDALONE", "UNITY_STANDALONE_LINUX").SelectMany(t => t.GetDiagnostics()).Select(d => d.Id == "CS1029" ? "#error" : d.ToString())), "no Linux for players");
        }

        [Test]
        public void AnotherPlatformDoesNotCompile() =>
            StringAssert.Contains("#error", string.Join("\n", Trees("UNITY_STANDALONE").SelectMany(t => t.GetDiagnostics()).Select(d => d.Id == "CS1029" ? "#error" : d.ToString())));

        [TestCase("DeviceSecret.mm", "iPhone: iOS", "Android: Android")]
        [TestCase("DeviceSecretStore.java", "Android: Android", "iPhone: iOS")]
        public void EachNativePartGoesToItsPhoneOnly(string file, string on, string never)
        {
            var meta = File.ReadAllText(Path.Combine(Game, "Net/Plugins", file + ".meta"));
            Assert.AreEqual(1, Regex.Matches(meta, "enabled: 1").Count);
            StringAssert.Contains($"      {on}\n    second:\n      enabled: 1\n", meta);
            StringAssert.DoesNotContain(never, meta);
        }

        [Test]
        public void TheSecretNeverLeavesThePhone()
        {
            var ios = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecret.mm"));
            Assert.AreEqual(new[] { "kSecAttrAccessibleWhenUnlockedThisDeviceOnly" }, Regex.Matches(ios, @"kSecAttrAccessible\w+").Select(m => m.Value).ToArray());
            StringAssert.DoesNotContain("kSecAttrSynchronizable", ios);
            var android = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecretStore.java"));
            Assert.AreEqual(3, Regex.Matches(android, @"new File\(context\.getNoBackupFilesDir\(\), FILE\)").Count);
            // The one before goes only by the rename of the new one over it, or under a name of its own: in between there is no moment without a file.
            StringAssert.DoesNotContain(".delete", android);
            Assert.AreEqual(new[] { "file.renameTo(aside)", "fresh.renameTo(file)" }, Regex.Matches(android, @"\w+\.renameTo\(.*?\)").Select(m => m.Value).OrderBy(m => m, StringComparer.Ordinal).ToArray());
            StringAssert.DoesNotContain("SharedPreferences", android);
        }

        /// <summary>
        /// The app's own Java, unchanged, with small stand-ins for Android's classes (Boot/java). What Android's key store may throw
        /// comes from its source; whether a phone does it, only a phone can show.
        /// </summary>
        [Test]
        public void WhatTheKeystorePartAnswers()
        {
            var github = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != null;
            try { ClientFolder.Run("javac", "", null, "-version"); }
            catch (System.ComponentModel.Win32Exception) when (!github) { Assert.Ignore("NOT RUN: there is no JDK on this computer. GitHub's has one."); }

            var folder = Directory.CreateTempSubdirectory("game-java-").FullName;
            try
            {
                var sources = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Dotnet/Tests/Boot/java"), "*.java", SearchOption.AllDirectories)
                    .Append(Path.Combine(Game, "Net/Plugins/DeviceSecretStore.java"));
                var (code, text) = ClientFolder.Run("javac", "", null, new[] { "-encoding", "UTF-8", "-d", folder }.Concat(sources).ToArray());
                Assert.AreEqual(0, code, text);
                (code, text) = ClientFolder.Run("java", "", null, "-cp", folder, "PhoneRun", folder);
                Assert.AreEqual(0, code, text);
                var answers = text.Split('\n').Select(l => l.Trim()).Where(l => l.Contains('=') && !l.StartsWith("Picked up", StringComparison.Ordinal));
                Assert.AreEqual(new[]
                {
                    "empty=none",
                    "save=null",
                    "read=found:AAEC",
                    "save again=there is one already",
                    "read again=found:AAEC",
                    "passing=later:InvalidKeyException",
                    "locked=later:InvalidKeyException",
                    "key service ill=later:InvalidKeyException",
                    "broken=lost:InvalidKeyException",
                    "no reason=later:InvalidKeyException",
                    "invalidated=lost:KeyPermanentlyInvalidatedException",
                    "busy at the key=later:UnrecoverableKeyException",
                    "broken at the key=lost:UnrecoverableKeyException",
                    "no reason at the key=later:UnrecoverableKeyException",
                    "no store=later:IllegalStateException",
                    "broken, Android 12=later:InvalidKeyException",
                    "fine again=found:AAEC",
                    "changed file=lost:AEADBadTagException",
                    "cut file=lost:broken file",
                    "no key=lost:no key",
                    "replace=null",
                    "read the new one=found:AwQF",
                    "the old one is kept=true",
                    "keys=2",
                    "a new one that does not open=it cannot be read back",
                    "the one before is whole=found:AwQF",
                    "all keys of a phone=null",
                    "read all=true",
                    "set aside=null",
                    "nothing there=none",
                    "kept under its own name=1",
                    "set aside nothing=null",
                }, answers.ToArray());
            }
            finally { Directory.Delete(folder, true); }
        }

        /// <summary>
        /// Only its text: there is no Apple compiler here. All keys of the phone lie in one item, so it is never deleted, not even to replace it: an app that ends
        /// between deleting and adding would have lost them (T-119). It is changed in one step, only behind "replace", and added only when there was none.
        /// </summary>
        [Test]
        public void TheKeychainPartNeverDeletes()
        {
            var ios = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecret.mm"));
            StringAssert.DoesNotContain("SecItemDelete", ios);
            Assert.AreEqual((2, 1), (Regex.Matches(ios, @"SecItemUpdate\(").Count, Regex.Matches(ios, @"SecItemAdd\(").Count), "to change it, and to give it another name");
            StringAssert.IsMatch(@"int GameDeviceSecretSave\(.*, int replace\)\n\{\n    @autoreleasepool \{\n.*\n        if \(replace\) \{\n.*\n.*SecItemUpdate\(.*\n            if \(changed != errSecItemNotFound\) return \(int\)changed;\n        \}\n", ios);
            StringAssert.IsMatch(@"GameDeviceSecretSave\(secret, secret\.Length, replace \? 1 : 0\)", File.ReadAllText(Path.Combine(Game, "Net/Phone/KeychainSecretStore.cs")));
        }

        /// <summary>Without these three the real network waits for ever on a dead line. NetTests has the times themselves.</summary>
        [Test]
        public void TheRealNetworkHasItsLimits()
        {
            var made = Trees("UNITY_IOS").SelectMany(t => t.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
                .Where(o => o.Type.ToString() == "YetAnotherHttpHandler").ToArray();
            Assert.AreEqual(1, made.Length);
            Assert.That(made[0].Initializer!.Expressions.Select(e => e.ToString()), Is.SupersetOf(new[]
            {
                "ConnectTimeout = NetTimes.Connect",
                "Http2KeepAliveInterval = NetTimes.Ping",
                "Http2KeepAliveTimeout = NetTimes.PingAnswer",
            }));
        }

        /// <summary>The rule itself: NetTests.ABuildForPlayersNeedsTls. Here: every build asks it.</summary>
        [Test]
        public void EveryBuildAsksWhetherItsServerIsGoodEnough()
        {
            var hook = File.ReadAllText(Path.Combine(Game, "Net/Editor/SettingsBeforeTheBuild.cs"));
            StringAssert.Contains(": IPreprocessBuildWithReport", hook);
            StringAssert.Contains("var development = (report.summary.options & BuildOptions.Development) != 0;", hook);
            StringAssert.Contains("AppSettings.ReadForBuild(File.ReadAllText(file), development || ForTesters)", hook);
            // Only a build that is made for testers says so, and only as long as it is made. Android and Linux.
            var build = File.ReadAllText(Path.Combine(Game, "../Editor/ClientBuild.cs"));
            Assert.AreEqual(new[] { "order.IsTest", "false", "order.IsTest", "false" }, System.Text.RegularExpressions.Regex.Matches(build, @"ForTesters = ([^;]+);").Select(m => m.Groups[1].Value));
            Assert.AreEqual(0, Directory.GetFiles(Path.Combine(Game, ".."), "*.cs", SearchOption.AllDirectories).Count(f => Path.GetFileName(f) != "ClientBuild.cs" && File.ReadAllText(f).Contains("ForTesters =", StringComparison.Ordinal)));
            StringAssert.Contains("throw new BuildFailedException", hook);
        }

        /// <summary>A wrong name shows only when a phone calls it.</summary>
        [Test]
        public void TheNamesOnBothSidesAreTheSame()
        {
            var ios = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecret.mm"));
            var calls = Trees("UNITY_IOS").SelectMany(t => t.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                .Where(m => m.Modifiers.Any(SyntaxKind.ExternKeyword)).ToArray();
            Assert.AreEqual(3, calls.Length);
            foreach (var call in calls)
            {
                var native = Regex.Match(ios, $@"^int {call.Identifier.ValueText}\((?:void)?(.*)\)$", RegexOptions.Multiline);
                Assert.IsTrue(native.Success, call.Identifier.ValueText);
                Assert.AreEqual(call.ParameterList.Parameters.Count, native.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Length);
            }

            var android = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecretStore.java"));
            var caller = File.ReadAllText(Path.Combine(Game, "Net/Phone/KeystoreSecretStore.cs"));
            var name = Regex.Match(android, @"^package (\S+);", RegexOptions.Multiline).Groups[1].Value + ".DeviceSecretStore";
            StringAssert.Contains($"\"{name}\"", caller);
            foreach (var method in new[] { "read(Context context)", "save(Context context, String secret, boolean replace)", "setAside(Context context)" })
            {
                StringAssert.Contains("public static synchronized String " + method, android);
                StringAssert.Contains($"CallStatic<string>(\"{method.Split('(')[0]}\", AndroidApplication.currentContext", caller);
            }
        }

        [Test]
        public void TheCommittedServerIsThisMachine()
        {
            var settings = AppSettings.Read(File.ReadAllText(Path.Combine(Game, "Net/Resources/app-settings.json")));
            Assert.IsTrue(new Uri(settings.Server).IsLoopback, "the address of a real server is written by the build, not committed");
        }

        /// <summary>A word in the code never comes from /strings. So the start screens give every element a name in a constant, and no text.</summary>
        [Test]
        public void NoWordsForThePlayerInTheCode()
        {
            var trees = Trees("UNITY_IOS").Where(t => t.FilePath.Contains("/Boot/")).ToArray();
            Assert.IsNotEmpty(trees);
            var texts = trees.SelectMany(t => t.GetRoot().DescendantNodes()).SelectMany(n => n switch
            {
                AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name: { Identifier: { ValueText: "text" } } } } a => new[] { a.Right },
                ObjectCreationExpressionSyntax { Type: IdentifierNameSyntax { Identifier: { ValueText: "Label" or "Button" or "StartPage" } } } o => o.ArgumentList?.Arguments.Select(x => x.Expression) ?? Array.Empty<ExpressionSyntax>(),
                InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: { Identifier: { ValueText: "Text" } } } } i => i.ArgumentList.Arguments.Take(1).Select(x => x.Expression),
                _ => Array.Empty<ExpressionSyntax>(),
            }).ToArray();
            Assert.That(texts.Length, Is.GreaterThan(5));
            var words = texts.SelectMany(e => e.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>()).Where(l => l.Token.Value is string s && s.Trim().Length > 0);
            Assert.IsEmpty(words.Select(w => w.GetLocation().GetLineSpan() + " " + w));
        }

        [Test]
        public void TheBuildTakesTheStringsAlong()
        {
            var repo = Path.GetFullPath(Path.Combine(ClientFolder.Path, ".."));
            var files = WordFiles.In(repo);
            CollectionAssert.IsSubsetOf(new[] { "strings/names.en.json", "strings/text.en.json" }, files);
            Assert.IsTrue(files.All(f => File.Exists(Path.Combine(repo, f))));
            var build = File.ReadAllText(Path.Combine(Game, "App/Editor/WordsIntoTheBuild.cs"));
            StringAssert.Contains("var files = WordFiles.In(PackedFiles.Repo);", build);
            StringAssert.Contains("foreach (var file in files) buildPlayerContext.AddAdditionalPathToStreamingAssets(", build);
            StringAssert.Contains("AddAdditionalPathToStreamingAssets(list, WordFiles.ListFile)", build);
        }

        private static IEnumerable<string> Stores(params string[] place) => Trees(place)
            .SelectMany(t => t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            .Where(c => c.BaseList?.Types.Any(b => b.ToString() == "ISecretStore") == true).Select(c => c.Identifier.ValueText);

        private static IEnumerable<string> Made(params string[] place) => Trees(place)
            .SelectMany(t => t.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            .Select(o => o.Type.ToString()).Where(n => n.EndsWith("SecretStore", StringComparison.Ordinal));

        private static IEnumerable<SyntaxTree> Trees(params string[] place) => new[] { "Net", "Boot" }
            .SelectMany(f => Directory.GetFiles(Path.Combine(Game, f), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains("/Tests/"))
            .Select(f => Parse(f, place));

        private static SyntaxTree Parse(string file, params string[] place) =>
            CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: place), file);
    }
}
