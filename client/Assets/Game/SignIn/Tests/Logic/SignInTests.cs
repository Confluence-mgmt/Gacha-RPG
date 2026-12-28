using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Contracts;
using NUnit.Framework;

namespace Game.PhoneSignIn.Tests
{
    public sealed class SignInTests
    {
        private const string Client = "123-abc.apps.googleusercontent.com";

        // Criterion 1

        [Test]
        public void StandInStaysOut()
        {
            // The whole file is for the editor, without an "else" that would let something of it out.
            var file = Folder.Read("Phone/EditorOnlySignIn.cs").Trim();
            StringAssert.StartsWith("#if UNITY_EDITOR\n", file);
            StringAssert.EndsWith("\n#endif", file);
            Assert.AreEqual(2, Regex.Matches(file, @"^\s*#", RegexOptions.Multiline).Count);

            // The feature makes it for the editor only, and in a build only the real ones.
            var feature = Folder.Read("SignInFeature.cs");
            StringAssert.IsMatch(@"#if UNITY_EDITOR\n[^\n#]*new EditorOnlySignIn\(provider\);\n#elif UNITY_ANDROID\n", feature);
            foreach (var path in Folder.Code().Where(p => !p.EndsWith("EditorOnlySignIn.cs", StringComparison.Ordinal)))
                Assert.AreEqual(path.EndsWith("SignInFeature.cs", StringComparison.Ordinal) ? 1 : 0, Regex.Matches(File.ReadAllText(path), @"\bEditorOnlySignIn\b").Count, path);

            // The stand-ins of the tests lie in an assembly that no build has.
            StringAssert.Contains("\"UNITY_INCLUDE_TESTS\"", Folder.Read("Tests/Game.SignIn.Tests.asmdef"));
            foreach (var path in Folder.Code()) StringAssert.DoesNotContain("PaperPhone", File.ReadAllText(path), path);
        }

        [Test]
        public void OneWayForBoth()
        {
            foreach (var provider in new[] { LoginProvider.Apple, LoginProvider.Google })
            {
                var desk = new PaperDesk();
                Assert.IsTrue(desk.Windows.IsAvailable(provider));
                var phone = provider == LoginProvider.Apple ? desk.Apple : desk.Google;
                var asked = desk.Ask(provider);
                Assert.AreEqual((1, true), (phone.Nonces.Count, desk.Windows.IsOpen));
                desk.Pass(5);
                Assert.IsFalse(asked.IsCompleted);
                phone.Says = PhoneSays.Token(PaperDesk.Token, "code");
                desk.Pass(1);
                Assert.AreEqual(SignInEnd.Done, PaperDesk.Said(asked).End);
                Assert.AreEqual((provider, PaperDesk.Token, "code"), (PaperDesk.Said(asked).Proof!.Provider, PaperDesk.Said(asked).Proof!.Token, PaperDesk.Said(asked).AppleCode));
                Assert.AreEqual((1, false), (phone.Closed, desk.Windows.IsOpen), "the token is gone from the native part");
            }
        }

        [Test]
        public void WithoutSettingsItIsPlainlyNotThere()
        {
            var none = SignInSettings.Read(Folder.Read("Resources/sign-in-settings.json"));
            Assert.AreEqual(("", "", false), (none.GoogleServerClientId, none.GoogleIphoneClientId, none.AppleIsSetUp), "no account exists yet");
            var windows = new SignInWindows(new Dictionary<LoginProvider, ISignInPhone>(), () => true, () => TimeSpan.Zero);
            foreach (var provider in new[] { LoginProvider.Apple, LoginProvider.Google, LoginProvider.None, (LoginProvider)9 })
            {
                Assert.IsFalse(windows.IsAvailable(provider));
                Assert.AreEqual(SignInEnd.NotAvailable, PaperDesk.Said(windows.AskAsync(provider, PaperDesk.Number(), PaperDesk.ServerNow)).End);
            }
            windows.Tick();
            windows.Cancel();
        }

        [TestCase("{\"googleServerClientId\":\"" + Client + "\",\"googleIphoneClientId\":\"\",\"appleIsSetUp\":true}", null)]
        [TestCase("", "not JSON")]
        [TestCase("[]", "not JSON")]
        [TestCase("{\"googleServerClientId\":\"\",\"googleIphoneClientId\":\"\"}", "'appleIsSetUp' must be")]
        [TestCase("{\"googleServerClientId\":\"\",\"googleIphoneClientId\":\"\",\"appleIsSetUp\":\"yes\"}", "'appleIsSetUp' must be")]
        [TestCase("{\"googleServerClientId\":1,\"googleIphoneClientId\":\"\",\"appleIsSetUp\":true}", "'googleServerClientId' is missing")]
        [TestCase("{\"googleServerClientId\":\"example.com\",\"googleIphoneClientId\":\"\",\"appleIsSetUp\":true}", "no client id")]
        [TestCase("{\"googleServerClientId\":\"\",\"googleIphoneClientId\":\"" + Client + "\\n\",\"appleIsSetUp\":true}", "no client id")]
        [TestCase("{\"googleServerClientId\":\"\",\"googleIphoneClientId\":\"\",\"appleIsSetUp\":true,\"clientSecret\":\"hidden\"}", "A secret does not belong")]
        public void SettingsAreCheckedBeforeABuild(string json, string? fault)
        {
            if (fault == null)
            {
                var good = SignInSettings.Read(json);
                Assert.AreEqual((Client, "", true), (good.GoogleServerClientId, good.GoogleIphoneClientId, good.AppleIsSetUp));
                return;
            }
            var said = Assert.Throws<FormatException>(() => SignInSettings.Read(json))!.Message;
            StringAssert.Contains(fault, said);
            StringAssert.DoesNotContain("hidden", said);
        }

        // Criterion 2

        [Test]
        public void EveryEnd()
        {
            var desk = new PaperDesk();
            // What the native parts say.
            foreach (var (word, end) in new[]
            {
                ("cancelled", SignInEnd.Cancelled), ("no-account", SignInEnd.NoAccount), ("no-network", SignInEnd.NoNetwork),
                ("not-available:X", SignInEnd.NotAvailable), ("failed:Y", SignInEnd.Failed), ("token:" + PaperDesk.Token, SignInEnd.Done),
                // Nonsense
                ("", SignInEnd.Failed), ("Token:" + PaperDesk.Token, SignInEnd.Failed), ("token:", SignInEnd.Failed), ("token", SignInEnd.Failed), ("token:a.b", SignInEnd.Failed),
                ("token:a.b.c.d", SignInEnd.Failed), ("token:a.b.c\n", SignInEnd.Failed), ("token:a.b." + new string('c', PhoneAnswers.LongestToken), SignInEnd.Failed), ("\0", SignInEnd.Failed),
            })
            {
                var answer = desk.EndOf(PhoneAnswers.Read(word));
                Assert.AreEqual(end, answer.End, word);
                Assert.AreEqual(end == SignInEnd.Done, answer.Proof != null, word);
                Assert.IsFalse(desk.Windows.IsOpen, word);
            }
            Assert.AreEqual(SignInEnd.Failed, desk.EndOf(PhoneAnswers.Read(null)).End);
            Assert.AreEqual(SignInEnd.Failed, desk.EndOf(PhoneSays.Token("not a token")).End, "a phone that does not check it itself");
            Assert.AreEqual(SignInEnd.Failed, desk.EndOf(PhoneSays.Ended(SignInEnd.Done, null!)).End);

            // Without a network the makers name all sorts of reasons. A tap on "cancel" stays one.
            desk.Online = false;
            foreach (var (end, told) in new[] { (SignInEnd.Failed, SignInEnd.NoNetwork), (SignInEnd.NoAccount, SignInEnd.NoNetwork), (SignInEnd.Cancelled, SignInEnd.Cancelled), (SignInEnd.NotAvailable, SignInEnd.NotAvailable) })
                Assert.AreEqual(told, desk.EndOf(PhoneSays.Ended(end, "")).End);
        }

        [Test]
        public void NeverAHang()
        {
            // The phone never says anything: the one-time number is over at some time.
            var desk = new PaperDesk();
            var asked = desk.Ask();
            desk.Pass(599);
            Assert.IsFalse(asked.IsCompleted);
            desk.Pass(1);
            Assert.AreEqual(SignInEnd.TooLate, PaperDesk.Said(asked).End);
            Assert.AreEqual(1, desk.Google.Closed);

            // A server that says nonsense about its number.
            foreach (var ends in new[] { long.MaxValue, PaperDesk.ServerNow.AddYears(5).ToUnixTimeMilliseconds() })
            {
                asked = desk.Ask(number: new SignInNumber { Number = "n", Nonce = new string('0', 64), EndsAtMs = ends });
                desk.Pass(SignInWindows.Longest.TotalSeconds);
                Assert.AreEqual(SignInEnd.TooLate, PaperDesk.Said(asked).End);
            }
            var opened = desk.Google.Nonces.Count;
            foreach (var ends in new[] { 0, long.MinValue, PaperDesk.ServerNow.ToUnixTimeMilliseconds() })
                Assert.AreEqual(SignInEnd.TooLate, PaperDesk.Said(desk.Ask(number: new SignInNumber { Number = "n", Nonce = new string('0', 64), EndsAtMs = ends })).End);
            Assert.AreEqual(opened, desk.Google.Nonces.Count, "no window for a number that is over");

            // A phone that nobody can ask whether its window is still there gives up earlier.
            desk.Google.Patience = TimeSpan.FromMinutes(3);
            asked = desk.Ask();
            desk.Pass(179);
            Assert.IsFalse(asked.IsCompleted);
            desk.Pass(1);
            Assert.AreEqual(SignInEnd.TooLate, PaperDesk.Said(asked).End);
            desk.Google.Patience = TimeSpan.FromHours(1);
            StringAssert.Contains("Patience => TimeSpan.FromMinutes(3);", Folder.Read("Phone/AppleSignIn.cs"));

            // What only a phone runs: Google's window takes the focus from the game, and the trade of the code gives up too.
            StringAssert.Contains("GameIsInFront => Application.isFocused;", Folder.Read("Phone/AndroidGoogle.cs"));
            StringAssert.IsMatch(@"\btimeout = 20,", Folder.Read("Phone/AppleSignIn.cs"));

            // The window is gone without a word: the game is in front all the time.
            asked = desk.Ask();
            desk.Google.GameIsInFront = true;
            desk.Pass(1);
            desk.Pass(29);
            Assert.IsFalse(asked.IsCompleted);
            desk.Google.GameIsInFront = false; // Google's window is there after all
            desk.Pass(300);
            desk.Google.GameIsInFront = true;
            desk.Pass(1);
            desk.Pass(29);
            Assert.IsFalse(asked.IsCompleted, "counted anew");
            desk.Pass(1);
            Assert.AreEqual(SignInEnd.Failed, PaperDesk.Said(asked).End);

            // The native part throws, wherever it likes.
            desk.Google.GameIsInFront = false;
            desk.Google.OpenThrows = new InvalidOperationException("someone@example.com");
            desk.Google.CloseThrows = new InvalidOperationException();
            Assert.AreEqual("Failed: InvalidOperationException", PaperDesk.Said(desk.Ask()).ToString());
            Assert.IsFalse(desk.Windows.IsOpen);
            desk.Google.OpenThrows = null;
            asked = desk.Ask();
            desk.Google.LookThrows = new ArgumentException();
            desk.Pass(0);
            Assert.AreEqual(SignInEnd.Failed, PaperDesk.Said(asked).End);
            desk.Google.LookThrows = null;

            // The page is left, and asks again in the same breath.
            Task<SignInAnswer>? again = null;
            asked = desk.Ask();
            _ = asked.ContinueWith(_ => again = desk.Ask(), TaskContinuationOptions.ExecuteSynchronously);
            desk.Windows.Cancel();
            Assert.AreEqual(SignInEnd.Cancelled, PaperDesk.Said(asked).End);
            Assert.IsFalse(again!.IsCompleted);
            Assert.AreEqual(SignInEnd.Cancelled, PaperDesk.Said(desk.Ask(LoginProvider.Apple)).End, "one at a time");
            Assert.AreEqual(0, desk.Apple.Nonces.Count);
            Assert.IsFalse(again.IsCompleted, "the second one does not disturb the first");
        }

        // Criterion 3

        [Test]
        public void NumberGoesThrough()
        {
            var number = PaperDesk.Number();
            var desk = new PaperDesk();
            foreach (var (provider, phone) in new[] { (LoginProvider.Apple, desk.Apple), (LoginProvider.Google, desk.Google) })
            {
                var asked = desk.Ask(provider, number);
                phone.Says = PhoneSays.Token(PaperDesk.Token);
                desk.Pass(1);
                Assert.AreEqual(new[] { number.Nonce }, phone.Nonces.ToArray(), "the hash, unchanged");
                Assert.AreEqual(number.Number, PaperDesk.Said(asked).Proof!.Number, "the number itself goes back to our server only");
            }
            // On the last step too: nobody hashes it again.
            Assert.AreEqual(number.Nonce, Query(Opened(number.Nonce, out _, out _))["nonce"]);
            StringAssert.Contains(".setNonce(nonce)", Folder.Read(Folder.Java));
            StringAssert.Contains("CallStatic(\"open\", AndroidApplication.currentActivity, _client, nonce)", Folder.Read("Phone/AndroidGoogle.cs"), "in the order of the next line");
            foreach (var java in new[] { Folder.Java, Folder.JavaOff }) StringAssert.Contains("void open(Activity from, String serverClientId, String nonce)", Folder.Read(java));
            StringAssert.Contains("request.nonce = [NSString stringWithUTF8String:nonce];", Folder.Read("Plugins/SignIn.mm"));

            // A number that would reach the maker instead of its hash, or none, opens nothing.
            foreach (var nonce in new[] { "", null, number.Number, new string('A', 64), new string('a', 63), new string('a', 64) + "\n" })
                Assert.AreEqual(SignInEnd.Failed, PaperDesk.Said(desk.Ask(number: new SignInNumber { Number = "n", Nonce = nonce!, EndsAtMs = number.EndsAtMs })).End);
            Assert.AreEqual(SignInEnd.Failed, PaperDesk.Said(desk.Ask(number: new SignInNumber { Number = "", Nonce = number.Nonce, EndsAtMs = number.EndsAtMs })).End);
            Assert.AreEqual(1, desk.Google.Nonces.Count);
        }

        // Criterion 4

        [Test]
        public void AsksForNothingMore()
        {
            var java = Folder.Bare(Folder.Java);
            StringAssert.DoesNotMatch(@"getId\(|getEmail|getDisplayName|getGivenName|getFamilyName|getPhone|getProfile|getUniqueId|setClaims|\bLog\.|System\.out|printStackTrace", java);
            StringAssert.Contains("getIdToken()", java);
            var apple = Folder.Bare("Plugins/SignIn.mm");
            StringAssert.Contains("request.requestedScopes = @[];", apple);
            StringAssert.DoesNotMatch(@"ASAuthorizationScope|fullName|\.email|\.user\b|realUserStatus|NSLog|os_log|printf", apple);
            Assert.AreEqual("openid", Query(Opened(new string('b', 64), out _, out _))["scope"]);

            // Nor does anything of it come into a log or a file.
            foreach (var path in Folder.Code())
                StringAssert.DoesNotMatch(@"Debug\.Log\(|PlayerPrefs|File\.Write|persistentDataPath", File.ReadAllText(path), path);
            var good = new PaperDesk().EndOf(PhoneSays.Token(PaperDesk.Token, "code"));
            Assert.AreEqual("Done", good.ToString());
            Assert.AreEqual("a reason that is not for the log", PhoneAnswers.Read("failed:someone@example.com is not here").Text);
            StringAssert.DoesNotContain("eyJ", PhoneAnswers.Read("tokn:eyJh.eyJz.c2ln").Text);
        }

        // Criterion 6

        [Test]
        public void GoogleOnIphone()
        {
            var readme = Folder.Read("README.md");
            foreach (var part in new[] { "## Google on an iPhone", "10.1.0", "ASWebAuthenticationSession", "**The choice:" }) StringAssert.Contains(part, readme);

            var address = Opened(new string('c', 64), out var window, out var post);
            StringAssert.StartsWith("https://accounts.google.com/o/oauth2/v2/auth?", address);
            var asked = Query(address);
            Assert.AreEqual("com.googleusercontent.apps.123-abc", window.Scheme);
            Assert.AreEqual((Client, "com.googleusercontent.apps.123-abc:/oauth2redirect", "code", "S256"), (asked["client_id"], asked["redirect_uri"], asked["response_type"], asked["code_challenge_method"]));

            var phone = window.Phone;
            Assert.IsNull(phone.Look().End);
            window.Says = PhoneSays.Token($"{asked["redirect_uri"]}?state={asked["state"]}&code=4%2Fxy&scope=openid");
            Assert.IsNull(phone.Look().End, "now the code is traded");
            Assert.AreEqual("https://oauth2.googleapis.com/token", post.Address);
            var form = Query("?" + post.Form);
            Assert.AreEqual((Client, "4/xy", "authorization_code", asked["redirect_uri"]), (form["client_id"], form["code"], form["grant_type"], form["redirect_uri"]));
            Assert.IsFalse(form.ContainsKey("client_secret"));
            using (var sha = SHA256.Create())
                Assert.AreEqual(asked["code_challenge"], Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(form["code_verifier"]))).TrimEnd('=').Replace('+', '-').Replace('/', '_'));
            Assert.IsNull(phone.Look().End);
            Assert.AreEqual(1, post.Sent, "once");
            post.Says = PhoneSays.Token("{\"access_token\":\"x\",\"id_token\":\"" + PaperDesk.Token + "\"}");
            Assert.AreEqual((SignInEnd.Done, PaperDesk.Token), (phone.Look().End!.Value, phone.Look().Text));

            var before = (asked["state"], form["code_verifier"]);
            phone.Open(new string('c', 64));
            Assert.AreNotEqual(before.Item1, Query(window.Address)["state"], "new ones each time");
        }

        [TestCase("BACK?state=STATE&error=access_denied", SignInEnd.Cancelled)]
        [TestCase("BACK?state=STATE&error=invalid_request", SignInEnd.Failed)]
        [TestCase("BACK?state=other&code=1", SignInEnd.Failed)]
        [TestCase("BACK?code=1", SignInEnd.Failed)]
        [TestCase("BACK?state=STATE", SignInEnd.Failed)]
        [TestCase("BACK?state=STATE&code=", SignInEnd.Failed)]
        [TestCase("BACK?state=STATE&code=1&code=2", SignInEnd.Failed)]
        [TestCase("BACK", SignInEnd.Failed)]
        [TestCase("https://example.com/?state=STATE&code=1", SignInEnd.Failed)]
        [TestCase("", SignInEnd.Failed)]
        public void GoogleOnIphoneTakesOnlyItsOwnAnswer(string back, SignInEnd end)
        {
            var asked = Query(Opened(new string('c', 64), out var window, out var post));
            window.Says = PhoneSays.Token(back.Replace("BACK", asked["redirect_uri"]).Replace("STATE", asked["state"]));
            Assert.AreEqual(end, window.Phone.Look().End);
            Assert.AreEqual(0, post.Sent);
        }

        [TestCase("", SignInEnd.Failed)]
        [TestCase("<html>", SignInEnd.Failed)]
        [TestCase("[]", SignInEnd.Failed)]
        [TestCase("{\"error\":\"invalid_grant\"}", SignInEnd.Failed)]
        [TestCase("{\"id_token\":7}", SignInEnd.Failed)]
        [TestCase("{\"id_token\":\"a.b\"}", SignInEnd.Failed)]
        public void NonsenseInsteadOfAToken(string body, SignInEnd end)
        {
            var asked = Query(Opened(new string('c', 64), out var window, out var post));
            window.Says = PhoneSays.Token($"{asked["redirect_uri"]}?state={asked["state"]}&code=1");
            window.Phone.Look();
            post.Says = PhoneSays.Ended(SignInEnd.NoNetwork, "");
            Assert.AreEqual(SignInEnd.NoNetwork, window.Phone.Look().End);
            post.Says = PhoneSays.Token(body);
            Assert.AreEqual(end, window.Phone.Look().End);
        }

        private static string Opened(string nonce, out PaperWeb window, out PaperPost post)
        {
            (window, post) = (new PaperWeb(), new PaperPost());
            window.Phone = new GoogleOnIphone(Client, window, post);
            window.Phone.Open(nonce);
            return window.Address;
        }

        private static Dictionary<string, string> Query(string address) =>
            address.Substring(address.IndexOf('?') + 1).Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));

        private sealed class PaperWeb : IWebWindow
        {
            public GoogleOnIphone Phone = null!;
            public string Address = "", Scheme = "";
            public PhoneSays Says = PhoneSays.Open;

            public void Open(string address, string scheme) => (Address, Scheme) = (address, scheme);
            public PhoneSays Look() => Says;
            public void Close() => Says = PhoneSays.Open;
        }

        private sealed class PaperPost : IWebPost
        {
            public string Address = "", Form = "";
            public int Sent;
            public PhoneSays Says = PhoneSays.Open;

            public void Send(string address, string form) => (Address, Form, Sent) = (address, form, Sent + 1);
            public PhoneSays Look() => Says;
            public void Close() => Says = PhoneSays.Open;
        }
    }

    /// <summary>The files of this feature.</summary>
    internal static class Folder
    {
        public const string Library = "Plugins/GoogleSignIn.androidlib/";
        public const string Java = Library + "src/google/java/com/game/signin/GoogleSignIn.java";
        public const string JavaOff = Library + "src/off/java/com/game/signin/GoogleSignIn.java";

        public static string Path { get; } = Find();

        public static string Read(string file) => File.ReadAllText(System.IO.Path.Combine(Path, file)).Replace("\r", "");

        /// <summary>Without comments.</summary>
        public static string Bare(string file) => Regex.Replace(Read(file), @"/\*.*?\*/|//[^\n]*", "", RegexOptions.Singleline);

        /// <summary>All C# that is not a test.</summary>
        public static string[] Code() => Directory.GetFiles(Path, "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/")).ToArray();

        /// <summary>Unity runs the tests in the folder of the project, dotnet somewhere below it.</summary>
        private static string Find()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
                for (var at = new DirectoryInfo(start); at != null; at = at.Parent)
                    foreach (var client in new[] { at.FullName, System.IO.Path.Combine(at.FullName, "client") })
                        if (Directory.Exists(System.IO.Path.Combine(client, "Assets/Game/SignIn"))) return System.IO.Path.Combine(client, "Assets/Game/SignIn");
            throw new InvalidOperationException("no Assets/Game/SignIn above the tests");
        }
    }
}
