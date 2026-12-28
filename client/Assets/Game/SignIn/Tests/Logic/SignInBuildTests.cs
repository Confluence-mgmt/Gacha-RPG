using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
#if !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
#endif

namespace Game.PhoneSignIn.Tests
{
    /// <summary>The native parts: that the build takes them, and what they do. Neither Google's nor Apple's own code is here: Tests/Native~ stands in for it.</summary>
    public sealed class SignInBuildTests
    {
        // Criterion 5

        [Test]
        public void BridgesAreInTheBuild()
        {
            // Android: a library with a build.gradle of its own, or Unity's Gradle loses the manifest.
            StringAssert.IsMatch(@"first:\n      Android: Android\n    second:\n      enabled: 1", Folder.Read("Plugins/GoogleSignIn.androidlib.meta"));
            var gradle = Folder.Bare(Folder.Library + "build.gradle");
            StringAssert.Contains("apply plugin: 'com.android.library'", gradle);
            StringAssert.Contains("namespace \"com.game.signin\"", gradle);
            foreach (var value in new[] { "compileSdkVersion", "buildToolsVersion", "minSdkVersion", "javaCompatabilityVersion" }) StringAssert.Contains($"getProperty(\"unity.{value}\")", gradle);
            Assert.AreEqual("manifest", XDocument.Parse(Folder.Read(Folder.Library + "src/main/AndroidManifest.xml")).Root!.DescendantsAndSelf().Single().Name.LocalName);

            // Only Google's own libraries, each with one exact version and its line in the list.
            var libraries = Regex.Matches(gradle, @"^\s*(?:implementation|api|runtimeOnly|compileOnly)\b(.*)$", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value.Trim(' ', '\'')).ToArray();
            Assert.AreEqual(3, libraries.Length);
            var borrowed = File.ReadAllText(Path.Combine(Folder.Path, "../../../../docs/BORROWED.md"));
            foreach (var library in libraries)
            {
                StringAssert.IsMatch(@"\A(androidx\.credentials|com\.google\.android\.libraries\.identity\.googleid):[a-z-]+:\d+\.\d+\.\d+\z", library);
                StringAssert.Contains(library, borrowed);
            }

            // Called by name from C#: a wrong one shows only on a phone.
            var java = Folder.Bare(Folder.Java);
            var android = Folder.Read("Phone/AndroidGoogle.cs");
            StringAssert.Contains("new AndroidJavaClass(\"com.game.signin.GoogleSignIn\")", android);
            StringAssert.Contains("package com.game.signin;", java);
            StringAssert.Contains("consumerProguardFiles 'keep.pro'", gradle);
            StringAssert.Contains("-keep class com.game.signin.GoogleSignIn {", Folder.Read(Folder.Library + "keep.pro"));
            var called = Regex.Matches(android, "CallStatic(?:<string>)?\\(\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(new[] { "open", "state", "close" }, called);
            foreach (var name in called) StringAssert.IsMatch(@"public static (?:synchronized )?\w+ " + name + @"\(", java);

            // iOS: the file, Apple's framework, and the right that a build with Apple needs.
            StringAssert.IsMatch(@"iPhone: iOS\n    second:\n      enabled: 1", Folder.Read("Plugins/SignIn.mm.meta"));
            StringAssert.Contains("AuthenticationServices;", Folder.Read("Plugins/SignIn.mm.meta"));
            var mm = Folder.Bare("Plugins/SignIn.mm");
            mm = mm.Substring(mm.IndexOf("extern \"C\"", System.StringComparison.Ordinal));
            var externs = Regex.Matches(Folder.Read("Phone/AppleSignIn.cs"), @"static extern \w+ (\w+)\(").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(6, externs.Length);
            foreach (var name in externs) StringAssert.IsMatch(@"\n[\w ]+[ *]" + name + @"\(", mm);
            StringAssert.Contains("rights.AddSignInWithApple();", Folder.Read("Editor/SignInBuild.cs"));
        }

#if !UNITY_5_3_OR_NEWER
        // Only dotnet does these: they need javac and clang, which every machine of the check has.

        /// <summary>The real GoogleSignIn.java, with stand-ins for Android and Google that end in every way (Tests/Native~/java/Ends.java).</summary>
        [Test]
        public void EveryEndOfTheJavaPart()
        {
            var classes = Path.Combine(Path.GetTempPath(), "game-sign-in-" + Guid.NewGuid().ToString("N"));
            try
            {
                var files = Directory.GetFiles(Native("java"), "*.java", SearchOption.AllDirectories).Append(Path.Combine(Folder.Path, Folder.Java));
                Run("javac", new[] { "-Xlint:all", "-Werror", "--release", "11", "-d", classes }.Concat(files));
                var said = Run("java", new[] { "-cp", classes, "Ends" }).Split('\n').Where(l => l.Contains(" = ")).Select(l => l.Split(new[] { " = " }, 2, StringSplitOptions.None)).ToDictionary(p => p[0], p => p[1].Trim());
                var expected = new Dictionary<string, SignInEnd?>
                {
                    ["before"] = SignInEnd.Failed,
                    ["waits"] = null,
                    ["good"] = SignInEnd.Done,
                    ["cancelled"] = SignInEnd.Cancelled,
                    ["reauth"] = SignInEnd.Failed,
                    ["no account"] = SignInEnd.NoAccount,
                    ["no play"] = SignInEnd.NotAvailable,
                    ["unsupported"] = SignInEnd.NotAvailable,
                    ["interrupted"] = SignInEnd.Failed,
                    ["unknown"] = SignInEnd.Failed,
                    ["throws"] = SignInEnd.Failed,
                    ["library missing"] = SignInEnd.Failed,
                    ["password"] = SignInEnd.Failed,
                    ["other type"] = SignInEnd.Failed,
                    ["broken data"] = SignInEnd.Failed,
                    ["closed"] = SignInEnd.Failed,
                    ["late after close"] = SignInEnd.Failed,
                    ["late of the first"] = null,
                    ["second"] = SignInEnd.Done,
                };
                Assert.That(said.Keys.Where(k => !k.StartsWith("fact ")), Is.EquivalentTo(expected.Keys));
                foreach (var pair in expected) Assert.AreEqual(pair.Value, PhoneAnswers.Read(said[pair.Key]).End, $"{pair.Key}: {said[pair.Key]}");
                Assert.AreEqual("the-nonce for the-client", said["fact asked"]);
                Assert.AreEqual("true", said["fact close cancels"]);
                foreach (var answer in said.Values) StringAssert.DoesNotContain("example.com", answer, "nothing about the player");
            }
            finally { if (Directory.Exists(classes)) Directory.Delete(classes, true); }
        }

        /// <summary>
        /// Clang reads SignIn.mm for an iPhone, with and without ARC, against declarations that we wrote after Apple's pages (Tests/Native~/apple).
        /// It finds wrong grammar, types and calls. Whether Apple's own headers say the same only a Mac can show.
        /// </summary>
        [TestCase("-fobjc-arc")]
        [TestCase("-fno-objc-arc")]
        public void TheApplePartIsGoodForClang(string arc) =>
            Run("clang", new[] { "-fsyntax-only", "-x", "objective-c++", "-std=gnu++17", "-target", "arm64-apple-ios16.0", "-fblocks", "-Wall", "-Wextra", "-Wno-unused-parameter", "-Werror", "-nostdinc", arc, "-isystem", Native("apple"), Path.Combine(Folder.Path, "Plugins/SignIn.mm") });

        private static string Native(string kind) => Path.Combine(Folder.Path, "Tests/Native~", kind);

        private static string Run(string program, IEnumerable<string> arguments)
        {
            var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var run = Process.Start(start)!;
            var errors = Task.Run(() => run.StandardError.ReadToEnd());
            var text = run.StandardOutput.ReadToEnd();
            run.WaitForExit();
            Assert.AreEqual(0, run.ExitCode, program + ": " + text + errors.Result);
            return text;
        }
#endif
    }
}
