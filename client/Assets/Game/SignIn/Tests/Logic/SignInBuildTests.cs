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
            var called = Regex.Matches(android, "CallStatic(?:<\\w+>)?\\(\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(new[] { "isHere", "open", "state", "close" }, called);
            foreach (var name in called)
                foreach (var one in new[] { java, Folder.Bare(Folder.JavaOff) }) StringAssert.IsMatch(@"public static (?:synchronized )?\w+ " + name + @"\(", one);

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

        /// <summary>
        /// Google's libraries stand under terms that only the owner can accept. Until docs/BORROWED.md has that yes the one switch is off, and then
        /// nothing in the project makes phone.yml or a build on somebody's machine fetch them.
        /// </summary>
        [Test]
        public void NothingOfGoogleWithoutTheYes()
        {
            var gradle = Folder.Bare(Folder.Library + "build.gradle");
            var on = Regex.Matches(gradle, @"^def googleSignIn = (true|false)$", RegexOptions.Multiline).Cast<Match>().Single().Groups[1].Value == "true";
            Assert.AreEqual(3, Regex.Matches(gradle, @"\bgoogleSignIn\b").Count, "said once, asked twice: nobody changes it on the way");
            var repo = Path.Combine(Folder.Path, "../../../..");
            var line = File.ReadAllLines(Path.Combine(repo, "docs/BORROWED.md")).Single(l => l.Contains("com.google.android.libraries.identity.googleid:googleid:"));
            if (on) StringAssert.DoesNotContain("NOT ACCEPTED YET", line, "first the yes of the owner, then the switch");
            else StringAssert.Contains("NOT ACCEPTED YET", line);

            // Every library hangs on the switch, and so does the Java that needs them.
            StringAssert.Contains("main.java.srcDirs = [googleSignIn ? 'src/google/java' : 'src/off/java']", gradle);
            var parts = gradle.Split(new[] { "if (googleSignIn) {\n    dependencies {\n" }, System.StringSplitOptions.None);
            Assert.AreEqual(2, parts.Length);
            const string library = @"androidx\.credentials|play-services|googleid:|com\.google\.android|com\.google\.gms|firebase";
            StringAssert.DoesNotMatch(library + @"|\bdependencies\b", parts[0]);
            StringAssert.IsMatch(@"\A(\s*implementation '[\w.:-]+'\n)+    \}\n\}\s*\z", parts[1]);
            StringAssert.DoesNotMatch(@"androidx|google\.", Folder.Bare(Folder.JavaOff));
            Assert.IsFalse(Directory.Exists(Path.Combine(Folder.Path, Folder.Library, "src/main/java")), "Gradle would look there too");
            Assert.IsEmpty(Directory.GetFiles(Path.Combine(Folder.Path, Folder.Library), "*.*ar", SearchOption.AllDirectories));

            // Nobody else asks for them: no other library, no list of packages, no template, not the workflow and not its scripts.
            var others = Directory.GetFiles(Path.Combine(repo, "client/Assets"), "*", SearchOption.AllDirectories).Where(f => Regex.IsMatch(f, @"(\.gradle|\.gradle\.kts|\.properties|Dependencies\.xml|Manifest\.xml)$"))
                .Concat(Directory.GetFiles(Path.Combine(repo, "client/Packages"), "*.json")).Concat(Directory.GetFiles(Path.Combine(repo, "tools/phone"), "*"))
                .Append(Path.Combine(repo, ".github/workflows/phone.yml")).Where(f => !f.Replace('\\', '/').EndsWith(Folder.Library + "build.gradle")).ToArray();
            Assert.Greater(others.Length, 8);
            foreach (var file in others) StringAssert.DoesNotMatch(library, Regex.Replace(File.ReadAllText(file), "<!--.*?-->", "", RegexOptions.Singleline), file);

            // And the app: Google is offered only when the library says that it is in the build.
            StringAssert.Contains("IsInTheBuild => _java.CallStatic<bool>(\"isHere\")", Folder.Read("Phone/AndroidGoogle.cs"));
            StringAssert.Contains("{ IsInTheBuild: true } google) phones[LoginProvider.Google] = google;", Folder.Read("SignInFeature.cs"));
            StringAssert.IsMatch(@"isHere\(\) \{\s*return false;", Folder.Read(Folder.JavaOff));
            StringAssert.IsMatch(@"isHere\(\) \{\s*return true;", Folder.Read(Folder.Java));
            var said = PhoneAnswers.Read(Regex.Match(Folder.Read(Folder.JavaOff), "return \"(.*?)\";").Groups[1].Value);
            Assert.AreEqual(SignInEnd.NotAvailable, new PaperDesk().EndOf(said).End, "also for whoever opens it all the same");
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
                Run("javac", new[] { "-Xlint:all", "-Werror", "--release", "11", "-d", classes + "/off", Path.Combine(Folder.Path, Folder.JavaOff), Path.Combine(Native("java"), "android/app/Activity.java"), Path.Combine(Native("java"), "android/content/Context.java") });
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
