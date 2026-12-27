using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The real client/ci/licence.sh and serial.py with a pretend Unity and a made-up serial. What it prints is public. A line that
    /// begins with ::add-mask:: is an order to GitHub's machine, which hides the value there and in everything after it.
    /// </summary>
    public sealed class LicenceTests
    {
        private const string Mask = "::add-mask::";
        private const string Mail = "somebody@example.com";
        private static readonly string Password = new string('n', 14);

        /// <summary>Put together here, so that no text in the repo looks like a serial.</summary>
        private static readonly string Serial = "F4-" + string.Join("-", "AB12", "CD34", "EF56", "GH78", "JK90");

        private static readonly string Packed = Convert.ToBase64String(new byte[] { 1, 0, 0, 0 }.Concat(Encoding.ASCII.GetBytes(Serial)).ToArray());

        private static readonly string Licence =
            $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><root>\n  <License id=\"Terms\">\n    <MachineID Value=\"machine-of-nobody\"/>\n" +
            $"    <SerialHash Value=\"hash-of-nobody\"/>\n    <DeveloperData Value=\"{Packed}\"/>\n    <SerialMasked Value=\"{Serial[..^4]}XXXX\"/>\n  </License>\n</root>\n";

        [TestCase("take", true)]
        [TestCase("take", false)]
        [TestCase("return", true)]
        [TestCase("return", false)]
        public void UnityGetsTheSerialAndTheLogDoesNot(string what, bool fromFile)
        {
            var run = Run(what, fromFile ? Licence : "", fromFile ? "" : Serial);
            Assert.AreEqual(0, run.Code, run.Shown);
            StringAssert.Contains($"licence: {what} ok", run.Shown);
            StringAssert.Contains(what == "take" ? $"-serial {Serial} " : "-returnlicense ", run.Arguments);
            StringAssert.Contains("license", run.Shown, "the lines about the licence are what we need to see");
            foreach (var hidden in new[] { Serial, Serial.Replace("-", ""), Serial[..12], Packed, Mail, Password, "hash-of-nobody", "machine-of-nobody" })
                StringAssert.DoesNotContain(hidden, run.Shown);
        }

        /// <summary>GitHub must know them before Unity prints its first line.</summary>
        [Test]
        public void EveryFormIsMaskedFirst()
        {
            var run = Run("take", Licence, "");
            var masks = run.Lines.TakeWhile(l => l.StartsWith(Mask, StringComparison.Ordinal)).Select(l => l[Mask.Length..]).ToArray();
            Assert.AreEqual(masks.Length, run.Lines.Count(l => l.Contains(Mask)));
            foreach (var form in new[] { Serial, Serial.Replace("-", ""), Serial[..^5], Serial[..^4] + "XXXX", Packed, "hash-of-nobody", "machine-of-nobody" })
                CollectionAssert.Contains(masks, form);
        }

        [TestCase("no licence file")]
        [TestCase("<root><DeveloperData Value=\"" + "AQAA" + "AG5vbmU=" + "\"/></root>")]
        [TestCase("<root/>")]
        [TestCase("")]
        public void WithoutASerialNobodyLogsIn(string licence)
        {
            var run = Run("take", licence, "");
            Assert.AreEqual(9, run.Code);
            Assert.AreEqual("", run.Arguments, "Unity was started");
        }

        [TestCase("take")]
        [TestCase("return")]
        public void ARefusalIsRedAndTriedOnce(string what)
        {
            var run = Run(what, Licence, "", unity: 198);
            Assert.AreEqual(9, run.Code);
            Assert.AreEqual(1, run.Arguments.Split('\n').Count(l => l != ""));
            StringAssert.Contains($"licence: {what} FAILED, Unity ended with 198", run.Shown);
        }

        /// <summary>Unity ends well, but does not say what it says in every good run: a code, a captcha, anything new. That counts as refused.</summary>
        [TestCase("take", "please enter the 6 digit code")]
        [TestCase("take", "Successfully returned the entitlement license")]
        [TestCase("return", "Successfully activated the entitlement license")]
        [TestCase("return", "")]
        public void AnEndNobodyUnderstandsIsRed(string what, string says)
        {
            var run = Run(what, Licence, "", says: says);
            Assert.AreEqual(9, run.Code, run.Shown);
            StringAssert.Contains($"licence: {what} FAILED, Unity ended well but", run.Shown);
        }

        /// <summary>Giving back needs the login too, so after a refusal it would be one more try.</summary>
        [TestCase("failure", false, 0)]
        [TestCase("failure", true, 1)]
        [TestCase("success", false, 1)]
        [TestCase("success", true, 1)]
        [TestCase("cancelled", false, 1)]
        public void AfterARefusalNobodyLogsInAgain(string taken, bool licenceIsThere, int calls)
        {
            var run = Run("return", Licence, "", taken: taken, licenceIsThere: licenceIsThere);
            Assert.AreEqual(0, run.Code, run.Shown);
            Assert.AreEqual(calls, run.Arguments.Split('\n').Count(l => l != ""));
        }

        /// <summary>The sign-in itself was red. Whether it took a licence all the same, its log says, and only when it surely did not nobody signs in again.</summary>
        [TestCase(198, "no such word", 1)]
        [TestCase(198, "[Licensing::Module] Successfully activated the entitlement license", 2)]
        [TestCase(0, "please enter the 6 digit code", 1)]
        [TestCase(137, "no such word", 2)]
        public void ARedSignInIsGivenBackInDoubt(int unity, string says, int calls)
        {
            var run = Run("take return", Licence, "", unity: unity, taken: "failure", licenceIsThere: false, says: says);
            Assert.AreEqual(calls, run.Arguments.Split('\n').Count(l => l != ""), run.Shown);
            Assert.IsEmpty(run.Left);
        }

        /// <summary>An order ends with its line, so the second line would be public.</summary>
        [Test]
        public void EveryLineOfAValueIsMasked()
        {
            var strange = "first-half%0A&#10;second-half";
            var run = Run("take", Licence.Replace("machine-of-nobody", strange), "");
            CollectionAssert.IsSubsetOf(new[] { Mask + "first-half%250A", Mask + "second-half" }, run.Lines);
            StringAssert.DoesNotContain("second-half", run.Shown);
        }

        [Test]
        public void ACrashedFilterIsRedAndShowsNothing()
        {
            var run = Run("take", Licence, "", filter: "import sys\nprint('license half a line')\nsys.exit(3)");
            Assert.AreEqual(9, run.Code);
            StringAssert.DoesNotContain("half a line", run.Shown);
        }

        /// <summary>
        /// What is left of a stopped run: GitHub gives 5 minutes for all of it. A normal sign-in needs 16 s, and so does giving back. Whoever changes a
        /// number here counts again: too short, and the licence is taken after it was given back. Too long, and nobody gives it back.
        /// </summary>
        [Test]
        public void TheTimesFit()
        {
            var script = ClientFolder.Read("ci/licence.sh");
            int[] Numbers(string pattern) => Regex.Matches(script, pattern).Select(m => int.Parse(m.Groups[1].Value)).ToArray();
            CollectionAssert.AreEqual(new[] { 60 }, Numbers(@"\$\{SIGN_IN_LIMIT:-(\d+)\}"));
            StringAssert.DoesNotContain("SIGN_IN_LIMIT", ClientFolder.Read("../.github/workflows/client.yml"));
            var ends = Numbers("wait_for \"\\$unity\" (\\d+)");
            CollectionAssert.AreEqual(new[] { 10, 10 }, ends);
            StringAssert.Contains("wait_for() { for _ in $(seq $(($2 * 5))); do", script);
            StringAssert.Contains("|| return 0; sleep 0.2; done; }", script, "five times a fifth of a second");
            const int GitHub = 300, Normal = 16;
            Assert.LessOrEqual(60 + ends.Sum() + 5 * Normal, GitHub - 60);
        }

        /// <summary>What is ended is the Unity of this job: another one on the machine is not waited for and goes on, also one that signs in.</summary>
        [Test]
        public void OnlyThisUnity()
        {
            var temp = Directory.CreateTempSubdirectory("client-only-").FullName;
            try
            {
                foreach (var folder in new[] { "/ci", "/unity/Editor", "/other/Editor", "/home", "/tmp" }) Directory.CreateDirectory(temp + folder);
                foreach (var file in new[] { "licence.sh", "serial.py", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), $"{temp}/ci/{file}");
                File.WriteAllText(temp + "/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                foreach (var one in new[] { "unity", "other" }) File.WriteAllText($"{temp}/{one}/Editor/Unity", "#!/usr/bin/env bash\nfor _ in $(seq 300); do sleep 0.2; done\n");
                File.WriteAllText(temp + "/both.sh", $@"chmod +x {temp}/*/Editor/Unity
{temp}/other/Editor/Unity -serial nobody & other=$!
{temp}/unity/Editor/Unity -runTests & own=$!
sleep 1
TAKEN=failure bash {temp}/ci/licence.sh return
for one in other own; do kill -0 ${{!one}} 2> /dev/null && echo $one lives || echo $one ended; done
kill $other
");
                var run = ClientFolder.Run("bash", "", new() { ["HOME"] = temp + "/home", ["TMPDIR"] = temp + "/tmp", ["SIGN_IN_LIMIT"] = "1" }, temp + "/both.sh");
                StringAssert.DoesNotContain("the sign-in still runs", run.Text);
                StringAssert.Contains("licence: a Unity still runs and is ended\n", run.Text);
                StringAssert.Contains("other lives\nown ended\n", run.Text);
            }
            finally { Directory.Delete(temp, true); }
        }

        /// <summary>The log of the sign-in names the login and stays on the machine for a while. The machine itself would let everybody read it.</summary>
        [Test]
        public void NobodyElseReadsTheLogOfTheSignIn() => Assert.AreEqual("700 600", Run("take", Licence, "").Modes);

        [Test]
        public void NothingStaysBehind() => Assert.IsEmpty(Run("take", Licence, "").Left);

        private static (int Code, string Shown, string[] Lines, string Arguments, string[] Left, string Modes) Run(
            string what, string licence, string serial, int unity = 0, string? filter = null, string taken = "success", bool licenceIsThere = true, string? says = null)
        {
            var temp = Directory.CreateTempSubdirectory("client-licence-").FullName;
            try
            {
                foreach (var folder in new[] { "/ci", "/unity/Editor", "/home", "/tmp" }) Directory.CreateDirectory(temp + folder);
                foreach (var file in new[] { "licence.sh", "serial.py", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), $"{temp}/ci/{file}");
                var own = temp + "/home/.local/share/unity3d/Unity";
                Directory.CreateDirectory(own);
                if (licenceIsThere) File.WriteAllText(own + "/Unity_lic.ulf", "");
                if (filter != null) File.WriteAllText(temp + "/ci/redact.py", filter);
                File.WriteAllText(temp + "/ci/versions.sh", $"UNITY_ROOT={temp}/unity\n");
                File.WriteAllText(temp + "/unity/Editor/Unity", $@"#!/usr/bin/env bash
echo ""$*"" >> {temp}/arguments
echo ""printed license {Serial}""
while [ $# -gt 0 ]; do case $1 in -logFile) log=$2;; esac; shift; done
cat > ""$log"" <<'L'
COMMAND LINE ARGUMENTS: license -serial {Serial} -username {Mail} -password {Password}
[Licensing] license {Serial[..^4]}XXXX of {Mail}, {Packed}
[Licensing] license machineId: machine-of-nobody
[Licensing] license is fine
{says ?? (what == "take" ? "[Licensing::Client] Successfully activated ULF license" : "[Licensing::Client] Successfully returned ULF license")}
L
echo $(stat -c %a ""$(dirname ""$log"")"" ""$log"") > {temp}/modes
exit {unity}
");
                ClientFolder.Run("chmod", "", null, "+x", temp + "/unity/Editor/Unity");
                var run = ClientFolder.Run("bash", "", new()
                {
                    ["UNITY_LICENSE"] = licence,
                    ["UNITY_SERIAL"] = serial,
                    ["UNITY_EMAIL"] = Mail,
                    ["UNITY_PASSWORD"] = Password,
                    ["TAKEN"] = taken,
                    ["HOME"] = temp + "/home",
                    ["TMPDIR"] = temp + "/tmp",
                }, "-c", $"umask 022; code=0; for step in {what}; do bash {temp}/ci/licence.sh $step || code=$?; done; exit $code");
                var lines = run.Text.Split('\n');
                var arguments = File.Exists(temp + "/arguments") ? File.ReadAllText(temp + "/arguments") : "";
                return (run.Code, string.Join("\n", lines.Where(l => !l.StartsWith(Mask, StringComparison.Ordinal))), lines, arguments, Directory.GetFileSystemEntries(temp + "/tmp").Concat(what == "take" ? Array.Empty<string>() : Directory.GetFileSystemEntries(temp + "/home", ".unity-*")).Concat(Directory.GetFiles(temp + "/home", "log", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })).ToArray(),
                    File.Exists(temp + "/modes") ? File.ReadAllText(temp + "/modes").Trim() : "");
            }
            finally { Directory.Delete(temp, true); }
        }
    }
}
