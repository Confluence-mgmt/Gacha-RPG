using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// client/ci/redact.py, which every line of Unity goes through before the public sees it. Key-shaped values are put together
    /// here, never written out: our own scan reads every old commit (R34).
    /// </summary>
    public sealed class PublicLogTests
    {
        private static readonly string Password = string.Concat("pq&7", "\"z<K", "/w\\9");
        private static readonly string Serial = string.Join("-", "F4", "AB12", "CD34", "EF56", "GH78", "JK90");
        private static readonly string Mail = "some.one" + "@" + "example.com";
        private static readonly string Token = string.Concat(Enumerable.Repeat("aB3dE6gH", 7));

        /// <summary>Shapes alone: nobody told the filter these values.</summary>
        [Test]
        public void HidesWhatLooksLikeALogin()
        {
            foreach (var (text, hidden) in new[]
            {
                ($"Serial {Serial} is in use", "CD34"),
                ($"Serial {Serial.ToLowerInvariant()} is in use", "cd34"),
                ($"Serial {Serial.Replace("-", "")} is in use", "CD34"),
                ($"Serial {Serial.Replace("-", "").ToLowerInvariant()}.", "cd34"),
                ($"Serial {Serial[..^4]}XXXX", "CD34"),
                ($"Serial_{Serial}_", "CD34"),
                ($"Serial {Base64(Serial)}", Base64(Serial)[8..20]),
                ($"Serial {Base64("\u0001\0\0\0" + Serial)}", Base64("\u0001\0\0\0" + Serial)[8..20]),
                ($"Token {Token}. Next", "aB3dE6gH"),
                ($"Token {Token}", "aB3dE6gH"),
                ($"Token {Token}\nnext line", "aB3dE6gH"),
                ($"Token {Token}/x.cs", "aB3dE6gH"),
                ("Token " + string.Join("-", "correct", "horse", "battery", "staple", "window", "garden"), "battery"),
                ($"Token Assets/{Token}.cs", "aB3dE6gH"),
                ("Token " + "eyJ" + "hbGciOiJIUz" + ".short.part", "hbGci"),
                ("Token Bearer " + "abc.def", "abc.def"),
                ($"Mail {Mail} is wrong", "example"),
                ($"Mail {Mail.Replace("@", "%40")} is wrong", "example"),
                ("Unity -username someone -batchmode", "someone"),
                ("Unity -password \"two words\" -batchmode", "words"),
                ("Unity -password=" + "short -batchmode", "short"),
                ("Machine Id: 0123abcd rejected", "0123abcd"),
                ("Machine <MachineID Value=\"0123abcd\" />", "0123abcd"),
                ("User \"userId\": \"kpqr\"", "kpqr"),
            })
            {
                var shown = Redact(text, new Dictionary<string, string>());
                StringAssert.DoesNotContain(hidden, shown, text.Split(' ', '_')[0]);
                StringAssert.StartsWith(text.Split(' ', '_')[0], shown);
            }
        }

        /// <summary>
        /// Unity prints the first ten characters of its session token, seen in the first real run. Too short for the other rules.
        /// </summary>
        [Test]
        public void HidesAnAccessToken()
        {
            foreach (var start in new[] { "aB3dE6gH" + "iJ", "aBcdEfgh" + "Ij", "Abcdefgh" + "ij", "4711471147", "x-" + "aB3dE6" })
            {
                foreach (var before in new[]
                {
                    "access token ", "Access Token: ", "access token:", "access token = ", "access_token=", "accessToken=", "access-token ", "\"access_token\": \"",
                    "'accessToken' : '", "access token is ", "access token '", "access token (", "access token\t",
                })
                {
                    var shown = Redact($"[Licensing::Module] Successfully updated the {before}{start}... and more", new Dictionary<string, string>());
                    StringAssert.DoesNotContain(start[..4], shown, before);
                    StringAssert.StartsWith("[Licensing::Module] Successfully updated the ", shown);
                    StringAssert.EndsWith(" and more", shown);
                }
            }
        }

        /// <summary>Random text must never pass for the name of a test. The same tokens in every run: the seed is fixed.</summary>
        [TestCase("abcdefghijklmnopqrstuvwxyz234567", 0)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567", 0)]
        [TestCase("0123456789abcdef", 0)]
        [TestCase("0123456789ABCDEF", 0)]
        [TestCase("abcdefghijklmnopqrstuvwxyz0123456789", 0)]
        [TestCase("abcdefghijklmnopqrstuvwxyz", 0)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 0)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/", 0)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_", 0)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", 0)]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz", 0, Description = "without digits: nearest to a name")]
        public void HidesRandomTokens(string alphabet, int allowed)
        {
            var random = new Random(6);
            var tokens = Enumerable.Range(0, 900).Select(i =>
                string.Concat(Enumerable.Range(0, new[] { 40, 44, 64 }[i % 3]).Select(_ => alphabet[random.Next(alphabet.Length)]))).ToArray();
            var starts = new[] { "Token ", "Token Assets/Game/", "Token Game.App.Tests." };
            var shown = Redact(string.Join("\n", tokens.Select((t, i) => starts[i / 3 % 3] + t)), new Dictionary<string, string>()).Split('\n');
            var seen = tokens.Where((t, i) => shown[i].Contains(t[10..30])).ToArray();
            Assert.LessOrEqual(seen.Length, allowed, string.Join("\n", seen.Take(5)));
        }

        /// <summary>A password with a dash is searched for without it too, in any letter case.</summary>
        [Test]
        public void HidesAKnownValueWithoutItsDashes()
        {
            var word = "hunter" + "2";
            foreach (var text in new[] { word + word, (word + word).ToUpperInvariant(), word.ToUpperInvariant() + "-" + word, Base64(word + word) })
                Assert.AreEqual("Word (secret).", Redact($"Word {text}.", Login(word + "-" + word)));
        }

        [Test]
        public void HidesAValueThatLooksLikeAColour()
        {
            foreach (var value in new[] { "\\e[31mkpqr", "kp\\x1b[0mqr", "\\033[1;2m" })
                Assert.AreEqual("[ (secret) ]", Redact($"[ {value} ]", Login(value)));
        }

        /// <summary>Hiding three characters everywhere would hide the log, and showing them is worse.</summary>
        [Test]
        public void RefusesAValueThatIsTooShort()
        {
            var (code, shown) = ClientFolder.Python("redact.py", "a line with xyz in it", Login("xyz"));
            Assert.AreNotEqual(0, code);
            StringAssert.Contains("UNITY_PASSWORD", shown);
            StringAssert.DoesNotContain("xyz", shown);
        }

        /// <summary>Values the filter knows, in every way a log can write them.</summary>
        [Test]
        public void HidesTheLoginInEveryDisguise()
        {
            foreach (var value in new[] { Password, Serial, Mail, "k7&w" })
            {
                var all = Disguises(value).ToArray();
                var shown = Redact(string.Join("\n||\n", all.Select(d => $"[ {d.Text} ]")), Login(value)).Split("\n||\n");
                Assert.AreEqual(all.Length, shown.Length);
                for (var i = 0; i < all.Length; i++)
                    Assert.That(shown[i], Is.EqualTo("[ (secret) ]").Or.EqualTo("[ (hidden) ]"), $"{all[i].Way} of a value with {value.Length} characters");
            }
        }

        private static IEnumerable<(string Way, string Text)> Disguises(string value)
        {
            string Each(Func<char, string> write) => string.Concat(value.Select(write));
            var half = value.Length / 2;
            yield return ("the value", value);
            yield return ("other case", value.ToLowerInvariant());
            yield return ("address", Uri.EscapeDataString(value));
            yield return ("address, twice", Uri.EscapeDataString(Uri.EscapeDataString(value)));
            yield return ("XML", System.Security.SecurityElement.Escape(value)!);
            yield return ("XML, twice", System.Security.SecurityElement.Escape(System.Security.SecurityElement.Escape(value))!);
            yield return ("XML numbers", Each(c => $"&#{(int)c};"));
            yield return ("XML hex", Each(c => $"&#x{(int)c:X};"));
            yield return ("JSON", System.Text.Json.JsonSerializer.Serialize(value).Trim('"'));
            yield return ("JSON in JSON", System.Text.Json.JsonSerializer.Serialize(System.Text.Json.JsonSerializer.Serialize(value).Trim('"')).Trim('"'));
            var json = value;
            for (var deep = 0; deep < 3; deep++) json = json.Replace("\\", "\\\\").Replace("\"", "\\\"");
            yield return ("JSON, three deep", json);
            json = value;
            for (var deep = 0; deep < 3; deep++) json = System.Text.Json.JsonSerializer.Serialize(json).Trim('"');
            yield return ("JSON, three deep, with numbers", json);
            yield return ("base64 twice", Base64(Base64(value)));
            yield return ("base64 of UTF-16", Convert.ToBase64String(Encoding.Unicode.GetBytes(value)));
            yield return ("base64 of UTF-16, the other way round", Convert.ToBase64String(Encoding.BigEndianUnicode.GetBytes(value)));
            yield return ("hex", Convert.ToHexString(Encoding.UTF8.GetBytes(value)));
            yield return ("hex, small", Convert.ToHexString(Encoding.UTF8.GetBytes(value)).ToLowerInvariant());
            yield return ("hex with dashes", BitConverter.ToString(Encoding.UTF8.GetBytes(value)));
            yield return ("hex escapes", Each(c => $"\\x{(int)c:x2}"));
            yield return ("two lines, Windows twice", value.Insert(half, "\r\r\n"));
            yield return ("JSON, all", Each(c => $"\\u{(int)c:x4}"));
            yield return ("base64", Base64(value));
            yield return ("base64 for addresses", Base64(value).Replace('+', '-').Replace('/', '_').TrimEnd('='));
            yield return ("base64 in two lines", Base64(value).Insert(4, "\n"));
            for (var at = 1; at < value.Length; at++) yield return ($"two lines at {at}", value.Insert(at, "\n"));
            yield return ("two lines, moved in", value.Insert(half, "\r\n    "));
            yield return ("colour", value.Insert(half, "\u001b[0;31m"));
            yield return ("colour after each", Each(c => c + "\u001b[0m"));
            yield return ("colour, written out", value.Insert(half, "\\u001b[31m"));
            yield return ("invisible", value.Insert(half, "\u200b"));
        }

        [Test]
        public void HidesBase64InsideOfMore()
        {
            foreach (var value in new[] { Password, Serial, Mail })
            {
                foreach (var before in new[] { "", "x", "xy", "xyz:" })
                {
                    var packed = Base64(before + value + ":tail");
                    var inside = packed[(before.Length * 4 / 3 + 3)..(before.Length * 4 / 3 + 8)];
                    StringAssert.DoesNotContain(inside, Redact($"[ {packed} ]", Login(value)), $"{before.Length} before {value.Length}");
                }
            }
        }

        [Test]
        public void ShowsWhatIsWrong()
        {
            var lines = new List<string>
            {
                "Assets/Game/App/Tests/Logic/SharedCodeTests.cs(12,3): error CS0103: The name 'Foo' does not exist in the current context",
                "Assets/Game/App/A.cs(1,2): error CS0103: The name 'userId' does not exist in the current context",
                "error CS1061: 'Session' does not contain a definition for 'machineId' and no accessible method",
                "/home/runner/work/Gacha-RPG/Gacha-RPG/client/Assets/Game/App/Tests/Logic/SafeAreaMathTests.cs:line 21",
                "Library/PackageCache/com.unity.inputsystem@1.20.2/InputSystem/Plugins/UI/InputSystemUIInputModule.cs(3,4): warning CS0618",
                "Failed Game.App.Tests.SceneTests.PortraitAndSafeArea(\"Home\") on 1080 x 2340",
                "  Expected: 0.1f +/- 0.001f  But was: 0.25f",
                "[Licensing::Client] Successfully updated the access token",
                "[Licensing::Client] Error: the access token is missing",
                "Access token expired. Failed to refresh access token: Unauthorized",
                "access token was not found, access token isn't valid, no access token",
                "ACCESS TOKEN IS MISSING",
                "Error: Code 404 while processing request (status: Found 0 entitlement groups)",
            };
            // The tests that Unity runs: only their names can be in its log. The long ones below keep this strict while there are few.
            var names = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin|Library)[\\/]") && f.EndsWith("Tests.cs", StringComparison.Ordinal))
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"public [\w<>. ]*?(\w+)\(").Select(m => Path.GetFileNameWithoutExtension(f) + "." + m.Groups[1].Value))
                .Distinct().OrderByDescending(n => n.Length).Take(60).ToArray();
            Assert.Greater(names.Length, 8);
            names = names.Concat(new[]
            {
                "ShopBookTests.AShortenedEventStillPaysWhatWasEntered", "MissionTests.ARetiredMissionShowsOnlyWhileItsRewardWaits",
                "FriendBookTests.SomebodyWhoIsBlockedGetsTheSameAnswers", "WholeBattleTests.PassivesOfEnemiesEndWithTheirWave",
                "GaugeTests.APassiveThatLostToATimedOnePaysAgainAfterAFall", "GuildRulesTests.DeadInvitationsCountWhileTheInviterIsHere",
                "StartTests.OnlyABackgroundJobMayDeclareThatItWrites", "EquipRulesTests.AnotherUnitsItemIsTakenOnlyWhenThePlayerAgreed",
            }).ToArray();
            lines.AddRange(names.SelectMany(n => new[] { "Failed Game.Sim.Tests." + n, "Failed Game.Sim.Tests.Outer+" + n, "at " + n.Replace('.', '/') }));
            lines.Add("Failed A.ARefreshedLoserMustAlsoBeatTheForeverOneThatWaits");
            var shown = Redact(string.Join("\n", lines), Login(Serial)).Split('\n');
            Assert.AreEqual(lines, shown, "a name that the filter takes for random text: see words() in client/ci/redact.py");
        }

        /// <summary>One line without an end. Python alone needs a tenth of a second to start; the limit is the ticket's.</summary>
        [Test]
        public void AMegabyteInOneLineTakesLessThanASecond()
        {
            foreach (var piece in new[] { "x", "aB3-@.%&\\", "\\", "&amp;", "a@", "-F4", "\u001b[", "userid ", "eyJ-" })
            {
                var line = "start " + string.Concat(Enumerable.Repeat(piece, 1_000_000 / piece.Length));
                var login = new Dictionary<string, string> { ["UNITY_PASSWORD"] = Password, ["UNITY_SERIAL"] = Serial, ["UNITY_EMAIL"] = Mail };
                // The best of three: how long the filter needs, not how busy the machine is.
                var best = Enumerable.Range(0, 3).Min(_ =>
                {
                    var clock = Stopwatch.StartNew();
                    Assert.Less(Redact(line, login).Length, 5000, piece);
                    return clock.Elapsed.TotalSeconds;
                });
                Assert.Less(best, 1, piece);
            }
        }

        [Test]
        public void ACutLeavesNoHalfValue()
        {
            for (var before = 3960; before <= 4000; before += 4)
            {
                var shown = Redact(new string('.', before) + Password + new string('.', 500), Login(Password));
                StringAssert.DoesNotContain(Password[..3], shown);
                StringAssert.EndsWith(" (cut)", shown);
            }
        }

        private static string Base64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

        private static Dictionary<string, string> Login(string value) => new Dictionary<string, string> { ["UNITY_PASSWORD"] = value };

        private static string Redact(string text, Dictionary<string, string> login)
        {
            var (code, shown) = ClientFolder.Python("redact.py", text, login);
            Assert.AreEqual(0, code, shown);
            return shown;
        }
    }
}
