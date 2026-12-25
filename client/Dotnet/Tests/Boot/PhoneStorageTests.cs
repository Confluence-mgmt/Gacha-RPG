using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
            Assert.AreEqual(2, Regex.Matches(android, @"new File\(context\.getNoBackupFilesDir\(\), FILE\)").Count);
            StringAssert.DoesNotContain("SharedPreferences", android);
        }

        /// <summary>A wrong name shows only when a phone calls it.</summary>
        [Test]
        public void TheNamesOnBothSidesAreTheSame()
        {
            var ios = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecret.mm"));
            var calls = Trees("UNITY_IOS").SelectMany(t => t.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                .Where(m => m.Modifiers.Any(SyntaxKind.ExternKeyword)).ToArray();
            Assert.AreEqual(2, calls.Length);
            foreach (var call in calls)
            {
                var native = Regex.Match(ios, $@"^int {call.Identifier.ValueText}\((.*)\)$", RegexOptions.Multiline);
                Assert.IsTrue(native.Success, call.Identifier.ValueText);
                Assert.AreEqual(call.ParameterList.Parameters.Count, native.Groups[1].Value.Split(',').Length);
            }

            var android = File.ReadAllText(Path.Combine(Game, "Net/Plugins/DeviceSecretStore.java"));
            var caller = File.ReadAllText(Path.Combine(Game, "Net/Phone/KeystoreSecretStore.cs"));
            var name = Regex.Match(android, @"^package (\S+);", RegexOptions.Multiline).Groups[1].Value + ".DeviceSecretStore";
            StringAssert.Contains($"\"{name}\"", caller);
            foreach (var method in new[] { "read(Context context)", "save(Context context, String secret, boolean replace)" })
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
            foreach (var file in new[] { "names.en.json", "text.en.json" })
            {
                Assert.IsTrue(File.Exists(Path.Combine(ClientFolder.Path, "../strings", file)));
                StringAssert.Contains($"\"{file}\"", File.ReadAllText(Path.Combine(Game, "Boot/GameTexts.cs")));
            }
            StringAssert.Contains("foreach (var name in GameTexts.Files)", File.ReadAllText(Path.Combine(Game, "Boot/Editor/TextsIntoTheBuild.cs")));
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
