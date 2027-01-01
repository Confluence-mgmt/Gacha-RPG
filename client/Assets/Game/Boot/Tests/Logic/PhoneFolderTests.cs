using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using NUnit.Framework;

namespace Game.Boot.Tests
{
    /// <summary>Where the app keeps its files: the private folder, what older versions left in the public one, and a phone that was restored.</summary>
    public sealed class PhoneFolderTests
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        /// <summary>One of each kind that versions before T-100 wrote.</summary>
        private static readonly string[] OldFiles =
        {
            "account.txt", "arena-taps/a.taps", "battle-speed.txt", "battle-speed.txt.new", "comfort.json", "comfort.json.new", "cut-ins.json", "cut-ins.json.new", "cut-ins/times.json", "pulls/1.pull", "pulls/2.pull",
            "result/a.result", "start/age-band.txt", "start/deletion.txt.new", "story/a.txt", "taps/a/b.taps", "waiting/1.request",
        };

        private readonly List<string> _said = new List<string>();
        private string _phone = "", _old = "", _folder = "";
        private FakeServer _server = null!;
        private FakeSecretStore _store = null!;
        private PlayerAgeBand? _band;

        [SetUp]
        public void NewPhone()
        {
            LoginWindows.Use(null); // no window for a sign-in on this phone, so a new one makes a guest at once. The editor has its stand-ins: FirstStartTests
            SignIn.Leave();
            _said.Clear();
            _band = null;
            _phone = Path.Combine(Path.GetTempPath(), "game-folder-" + Guid.NewGuid().ToString("N"));
            (_old, _folder) = (Path.Combine(_phone, "public"), Path.Combine(_phone, "private/kept"));
            Directory.CreateDirectory(_old);
            (_server, _store) = (new FakeServer(), new FakeSecretStore());
            _server.Read("IPrivacyService/GetPrivacy", Privacy).Change<AnswerAgeRequest, PrivacyInfo>("IPrivacyService/AnswerAge", _ =>
            {
                _band = PlayerAgeBand.Adult;
                return Privacy();
            });
        }

        [TearDown]
        public void Clean()
        {
            SignIn.Leave();
            Directory.Delete(_phone, true);
        }

        // Criterion 1

        /// <summary>Over the native parts and what they are built with: only a phone shows the folder itself, and tools/phone/check_app.py looks at the finished file.</summary>
        [Test]
        public void OnePlaceNamesTheFolder()
        {
            var client = Path.Combine(Repo, "client");
            var place = File.ReadAllText(Path.Combine(client, "Assets/Game/App/PhoneFolder.cs"));
            StringAssert.Contains("AndroidApplication.currentContext.Call<AndroidJavaObject>(\"getNoBackupFilesDir\")", place);
            var apple = Regex.Replace(File.ReadAllText(Path.Combine(client, "Assets/Plugins/PhoneFolder/PhoneFolder.mm")), "//.*", "");
            StringAssert.Contains("NSSearchPathForDirectoriesInDomains(NSApplicationSupportDirectory, NSUserDomainMask, YES)", apple);
            StringAssert.Contains("if (![folder setResourceValue:@YES forKey:NSURLIsExcludedFromBackupKey error:nil]) return NULL;", apple);
            var called = Regex.Match(place, @"static extern string\? (\w+)\(").Groups[1].Value;
            StringAssert.Contains("const char *" + called + "(void)", apple.Substring(apple.IndexOf("extern \"C\"", StringComparison.Ordinal)));

            // The rest of what a phone would copy: nothing at all.
            var library = Path.Combine(client, "Assets/Plugins/PhoneFolder/PhoneFolder.androidlib/src/main");
            var app = XDocument.Load(Path.Combine(library, "AndroidManifest.xml")).Root!.Elements().Single();
            Assert.AreEqual(("application", "false"), (app.Name.LocalName, app.Attribute(Android + "allowBackup")?.Value));
            var rules = app.Attribute(Android + "dataExtractionRules")!.Value;
            StringAssert.StartsWith("@xml/", rules);
            var parts = XDocument.Load(Path.Combine(library, "res", rules.Substring(1) + ".xml")).Root!.Elements().ToArray();
            Assert.AreEqual(new[] { "cloud-backup", "device-transfer" }, parts.Select(p => p.Name.LocalName).ToArray());
            var places = new[] { "database", "device_database", "device_file", "device_root", "device_sharedpref", "external", "file", "root", "sharedpref" };
            foreach (var part in parts)
            {
                Assert.AreEqual(places, part.Elements("exclude").Where(e => e.Attribute("path")!.Value == ".").Select(e => e.Attribute("domain")!.Value).OrderBy(d => d, StringComparer.Ordinal).ToArray());
                Assert.AreEqual(places.Length, part.Elements().Count());
            }
        }

        /// <summary>Without a build.gradle of its own Unity looks for the manifest in another folder, and Gradle builds without it and says nothing.</summary>
        [Test]
        public void EachLibraryBringsItsManifest()
        {
            var client = Path.Combine(Repo, "client");
            var settings = File.ReadAllText(Path.Combine(client, "ProjectSettings/ProjectSettings.asset"));
            var libraries = Directory.GetDirectories(Path.Combine(client, "Assets"), "*.androidlib", SearchOption.AllDirectories);
            Assert.AreEqual(4, libraries.Length);
            foreach (var library in libraries)
            {
                Assert.IsTrue(File.Exists(Path.Combine(library, "src/main/AndroidManifest.xml")), library);
                var gradle = Regex.Replace(File.ReadAllText(Path.Combine(library, "build.gradle")), "//.*", "");
                StringAssert.Contains("apply plugin: 'com.android.library'", gradle);
                StringAssert.IsMatch("namespace \"com\\.game\\.\\w+\"", gradle);
                StringAssert.DoesNotContain("srcFile", gradle, "then Gradle looks in src/main");
                Assert.AreEqual(Regex.Match(settings, @"AndroidMinSdkVersion: (\d+)").Groups[1].Value, Regex.Match(gradle, @"minSdk (\d+)").Groups[1].Value);
                Assert.AreEqual(Regex.Match(settings, @"AndroidTargetSdkVersion: (\d+)").Groups[1].Value, Regex.Match(gradle, @"compileSdk (\d+)").Groups[1].Value);
            }
        }

        // Criterion 3

        /// <summary>It does not say one, asking it throws, or nothing can be made there. The player gets into the game, and nothing is put into the public folder instead.</summary>
        [Test]
        public async Task AFolderThatIsNotThere([Values("none", "a fault", "in the way")] string how)
        {
            File.WriteAllText(Path.Combine(_phone, "file"), "in the way");
            var folder = PrivateFolder.Open(() => how == "none" ? null : how == "a fault" ? throw new InvalidOperationException("from Java") : Path.Combine(_phone, "file/kept"), _old, _said.Add);
            Assert.IsNotEmpty(_said);
            Assert.AreEqual(how == "in the way" ? Path.Combine(_phone, "file/kept") : PrivateFolder.Nowhere, folder);
            Guid? player = null;
            for (var start = 0; start < 2; start++)
            {
                var flow = App(folder);
                await flow.RunAsync();
                if (start == 0)
                {
                    Assert.AreEqual(StartStep.AgeQuestion, flow.Step);
                    await AnswerAsync(flow);
                }
                Assert.AreEqual(StartStep.Ready, flow.Step);
                Assert.AreEqual(player ??= flow.State!.PlayerId, flow.State!.PlayerId, "the secret lies elsewhere, and it is the account");
            }
            Assert.AreEqual(1, _server.Players);
            Assert.IsFalse(Directory.Exists(folder));
            Assert.IsEmpty(FilesOf(_old));
        }

        // Criterion 4

        /// <summary>The secret came along or stayed (iOS), the files did not: they are in no backup.</summary>
        [Test]
        public async Task AfterARestore()
        {
            var flow = App(Open());
            await flow.RunAsync();
            await AnswerAsync(flow);
            var player = flow.State!.PlayerId;
            CollectionAssert.IsNotEmpty(FilesOf(_folder));

            Directory.Delete(_folder, true);
            flow = App(Open());
            await flow.RunAsync();
            Assert.AreEqual((StartStep.Ready, player, 1), (flow.Step, flow.State!.PlayerId, _server.Players), "the same account, and no question");
            Assert.AreEqual(1, _server.Calls.Count(c => c == "AnswerAge"));
            Assert.AreEqual(new[] { "account.txt", PrivateFolder.Moved, "start/age-band.txt" }, FilesOf(_folder), "and the phone knows again what the server knows");
        }

        /// <summary>Another phone: neither the secret nor the files. It is a new phone, so a new guest, and no word of an account that it never had.</summary>
        [Test]
        public async Task ANewPhoneStartsClean()
        {
            await App(Open()).RunAsync();
            Directory.Delete(_folder, true);
            _store.Secret = null;
            var flow = App(Open());
            await flow.RunAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 2), (flow.Step, _server.Players));
        }

        /// <summary>A backup that an older version made still brings its files. The note in there is what says that the account is elsewhere.</summary>
        [Test]
        public async Task ABackupOfAnOlderVersionMakesNoSecondAccount()
        {
            Put(_old, "account.txt", Guid.NewGuid().ToString());
            var flow = App(Open());
            await flow.RunAsync();
            Assert.AreEqual((StartStep.SecretLost, 0), (flow.Step, _server.Players), "the player is asked");
        }

        // The files of older versions

        [Test]
        public void OldFilesMoveOnce()
        {
            FillOld();
            Put(_old, "il2cpp/of-unity.dat", "not ours");
            Assert.AreEqual(_folder, Open());
            WholeInTheNew();
            Assert.AreEqual(new[] { "il2cpp/of-unity.dat" }, FilesOf(_old), "only ours");
            Assert.AreEqual(new[] { "il2cpp" }, Directory.GetDirectories(_old).Select(d => Path.GetFileName(d)).ToArray());
            Assert.IsEmpty(_said);

            // On Android others may have a way into that folder. What turns up there later is not taken.
            Put(_old, "waiting/2.request", "from somebody else");
            File.Delete(Path.Combine(_folder, "pulls/1.pull"));
            Put(_old, "pulls/1.pull", "from somebody else");
            Open();
            CollectionAssert.DoesNotContain(FilesOf(_folder), "waiting/2.request");
            CollectionAssert.DoesNotContain(FilesOf(_folder), "pulls/1.pull");
            Assert.AreEqual(new[] { "il2cpp/of-unity.dat" }, FilesOf(_old));
        }

        /// <summary>The app is killed before each single old file goes, and again at each start after that. In between every file is whole in one of the two places.</summary>
        [Test]
        public void KilledInTheMiddle()
        {
            FillOld();
            var kills = 0;
            for (var done = false; !done; kills++)
            {
                Assert.Less(kills, 100);
                var left = 1;
                try
                {
                    PrivateFolder.Open(() => _folder, _old, _said.Add, file =>
                    {
                        if (left-- == 0) throw new Killed();
                        File.Delete(file);
                    });
                    done = true;
                }
                catch (Killed) { }
                foreach (var file in OldFiles)
                    Assert.IsTrue(new[] { _old, _folder }.Any(f => File.Exists(Path.Combine(f, file)) && File.ReadAllText(Path.Combine(f, file)) == Content(file)), file);
            }
            Assert.Greater(kills, OldFiles.Length / 2);
            WholeInTheNew();
            Assert.IsEmpty(FilesOf(_old));
            Assert.IsEmpty(_said);
        }

        /// <summary>It is killed while it copies: half a file lies there under another name. It never counts, and the next start copies it anew.</summary>
        [Test]
        public void KilledWhileItCopies()
        {
            FillOld();
            foreach (var file in OldFiles) Put(_folder, file + ".moving", "half, and longer than the whole one ever was: " + new string('x', 200));
            Open();
            WholeInTheNew();
            Assert.IsEmpty(FilesOf(_old));
        }

        /// <summary>What has its right name in the new folder may be newer, so it stays.</summary>
        [Test]
        public void ANewerFileStays()
        {
            FillOld();
            Put(_folder, "comfort.json", "newer");
            Open();
            Assert.AreEqual("newer", File.ReadAllText(Path.Combine(_folder, "comfort.json")));
            Assert.IsEmpty(FilesOf(_old));
        }

        /// <summary>No room for one of them: it waits where it is, the others go, and a later start brings it.</summary>
        [Test]
        public void OneThatCannotMoveWaits()
        {
            FillOld();
            Put(_folder, "taps", "in the way");
            Open();
            Assert.AreEqual(new[] { "taps/a/b.taps" }, FilesOf(_old));
            Assert.IsNotEmpty(_said);
            foreach (var line in _said) StringAssert.DoesNotContain("taps", line, "no name of a file: it may hold the id of a player");
            File.Delete(Path.Combine(_folder, "taps"));
            Open();
            WholeInTheNew();
            Assert.IsEmpty(FilesOf(_old));
        }

        /// <summary>The phone does not let go of the old ones. What the app has thrown away since then does not come back.</summary>
        [Test]
        public void WhatDoesNotGoDoesNotComeBack()
        {
            FillOld();
            PrivateFolder.Open(() => _folder, _old, _said.Add, _ => throw new IOException());
            WholeInTheNew();
            File.Delete(Path.Combine(_folder, "pulls/1.pull"));
            Open();
            CollectionAssert.DoesNotContain(FilesOf(_folder), "pulls/1.pull");
            Assert.IsEmpty(FilesOf(_old));
        }

        [Test]
        public void ThePhoneDoesNotSayWhereTheOldOnesAre()
        {
            Assert.AreEqual(_folder, PrivateFolder.Open(() => _folder, "", _said.Add));
            Assert.IsEmpty(FilesOf(_folder), "it may say so next time");
            FillOld();
            Assert.AreEqual(_old, PrivateFolder.Open(() => _old, _old, _said.Add), "in the editor both are one");
            Assert.AreEqual(OldFiles, FilesOf(_old));
            Assert.IsEmpty(PrivateFolder.OldOfTheAccount(_old, _old), "Boot has these places already, and the note of a deletion must outlive them");
            Assert.IsEmpty(PrivateFolder.OldOfTheAccount(_folder, ""));
        }

        // Criterion 5

        /// <summary>The account is deleted while some of it still lies in the old folder: it goes from there too, and what belongs to the phone stays.</summary>
        [Test]
        public async Task OldFilesGoWithTheAccount()
        {
            await App(Open()).RunAsync();
            FillOld();
            var notes = new PhoneNotes(Path.Combine(_folder, "start"), _said.Add, PrivateFolder.OldOfTheAccount(_folder, _old));
            Assert.IsTrue(notes.ForgetAccount());
            Assert.AreEqual(OldFiles.Where(f => Regex.IsMatch(f, @"^(battle-speed|comfort|cut-ins\.json)")).ToArray(), FilesOf(_old));
        }

        // Together with T-098: a deletion while something will not move or go

        /// <summary>Every name that anybody puts after the folder is on the one list, and the list has no other. Whoever asks for the folder in a new way says here how.</summary>
        [Test]
        public void EveryPlaceIsOnTheList()
        {
            var game = Path.Combine(Repo, "client/Assets/Game");
            string Text(string file) => File.ReadAllText(Path.Combine(game, file));
            var named = new HashSet<string>();
            foreach (var file in Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/") && Path.GetFileName(f) != "PhoneFolder.cs"))
                foreach (Match use in Regex.Matches(Regex.Replace(File.ReadAllText(file), "//.*", ""), @"PhoneFolder\.Path\b([^)]*)"))
                {
                    var name = Regex.Match(use.Groups[1].Value, "^, \"([^\"]+)\"$");
                    if (name.Success) named.Add(name.Groups[1].Value);
                    else CollectionAssert.Contains(new[] { "BootFeature.cs", "SummonFeature.cs", "OverlayScreen.cs" }, Path.GetFileName(file));
                }
            foreach (Match name in Regex.Matches(Text("Boot/BootFeature.cs"), "Path\\.Combine\\(folder, \"([^\"]+)\"\\)")) named.Add(name.Groups[1].Value);
            named.Add(Regex.Match(Text("SummonScreens/Logic/SummonPlaces.cs"), "Path\\.Combine\\(data, \"([^\"]+)\"\\)").Groups[1].Value);
            named.Add(Regex.Match(Text("BattleOverlay/OverlayScreen.cs"), "SpeedFile = \"([^\"]+)\"").Groups[1].Value);
            named.Add(Regex.Match(Text("Impact/Logic/SeenCutIns.cs"), "GetDirectoryName\\(file\\)!, \"([^\"]+)\"").Groups[1].Value);
            CollectionAssert.AreEquivalent(named, PrivateFolder.OfThePhone.Where(n => !n.EndsWith(".new", StringComparison.Ordinal)).Concat(PrivateFolder.OfTheAccount));
            StringAssert.Contains("AccountPlaces.AddMemory(\"PhoneFolder\", band => PrivateFolder.AccountIsGone(Path, Old, Report, band))", Text("App/PhoneFolder.cs"));
        }

        /// <summary>By the time of a file PhoneNotes knows at the next start what is left of a deleted account.</summary>
        [Test]
        public void LeftoversAreKnownAfterTheMove()
        {
            Put(_old, "result/a.result", "of the deleted one");
            File.SetLastWriteTimeUtc(Path.Combine(_old, "result/a.result"), new DateTime(2026, 12, 1, 2, 3, 4, DateTimeKind.Utc).AddTicks(1234567));
            // An older version noted it, with the file still in the old folder.
            string[] places = { Path.Combine(_old, "result") };
            var notes = new PhoneNotes(Path.Combine(_old, "start"), _said.Add, _ => throw new IOException(), places);
            Assert.IsFalse(notes.ForgetAccount());
            notes.LeaveTheRest();
            Open();
            Assert.IsTrue(File.Exists(Path.Combine(_folder, "result/a.result")));
            _ = new PhoneNotes(Path.Combine(_folder, "start"), _said.Add, Path.Combine(_folder, "result"));
            Assert.IsFalse(File.Exists(Path.Combine(_folder, "result/a.result")));
        }

        /// <summary>Some of it cannot be copied and does not go either, and the account is deleted. The next starts bring back what is the phone's, and nothing of the account.</summary>
        [Test]
        public void ADeletedAccountDoesNotComeBack()
        {
            FillOld();
            foreach (var file in new[] { "account.txt", "comfort.json", "waiting" }) InTheWay(file);
            PrivateFolder.Open(() => _folder, _old, _said.Add, _ => throw new IOException());
            foreach (var file in new[] { "account.txt", "comfort.json", "waiting" }) OutOfTheWay(file);
            foreach (var name in PrivateFolder.OfTheAccount)
                if (Directory.Exists(Path.Combine(_folder, name))) Directory.Delete(Path.Combine(_folder, name), true);
                else File.Delete(Path.Combine(_folder, name));

            PrivateFolder.AccountIsGone(_folder, _old, _said.Add);
            PrivateFolder.AccountIsGone(_folder, _old, _said.Add);
            for (var start = 0; start < 2; start++)
            {
                Open();
                Assert.AreEqual(OldFiles.Where(IsThePhones).Append(PrivateFolder.Moved).OrderBy(f => f, StringComparer.Ordinal).ToArray(), FilesOf(_folder));
                Assert.AreEqual(Content("comfort.json"), File.ReadAllText(Path.Combine(_folder, "comfort.json")));
                Assert.IsEmpty(FilesOf(_old));
            }
        }

        /// <summary>The account is deleted while the storage with its old files is away. They do not come back with it, whatever that folder is called.</summary>
        [Test]
        public void ADeletionCountsForEveryOldFolder([Values(false, true)] bool nameless)
        {
            var away = Path.Combine(_phone, "away");
            Directory.CreateDirectory(away);
            PrivateFolder.Open(() => _folder, away, _said.Add);
            PrivateFolder.AccountIsGone(_folder, nameless ? "" : away, _said.Add);
            FillOld(); // the real one is back
            Open();
            Assert.AreEqual(OldFiles.Where(IsThePhones).Append(PrivateFolder.Moved).OrderBy(f => f, StringComparer.Ordinal).ToArray(), FilesOf(_folder));
            Assert.IsEmpty(FilesOf(_old));
        }

        /// <summary>The key is lost and the player begins anew. That is no deletion: an age band that has not moved yet stays where it is, and still comes.</summary>
        [Test]
        public void ALostKeyKeepsABandThatHasNotMoved()
        {
            Directory.CreateDirectory(_folder);
            foreach (var file in new[] { "start/age-band.txt", "start/deletion.txt", "pulls/1.pull" }) Put(_old, file, Content(file));
            PhoneNotes Notes() => new PhoneNotes(Path.Combine(_folder, "start"), _said.Add, PrivateFolder.OldOfTheAccount(_folder, _old));
            AccountPlaces.AddMemory("PhoneFolder", band => PrivateFolder.AccountIsGone(_folder, _old, _said.Add, band)); // PhoneFolder.Register
            try
            {
                var notes = Notes();
                Assert.IsTrue(notes.ForgetAccount(false));
                Assert.AreEqual(new[] { "start/age-band.txt" }, FilesOf(_old));
                notes.LeaveTheRest();
                _ = Notes();
                Assert.AreEqual(new[] { "start/age-band.txt" }, FilesOf(_old), "it is no leftover either");
                Put(_old, "pulls/1.pull", "would not go");
                Open();
                Assert.AreEqual(Content("start/age-band.txt"), File.ReadAllText(Path.Combine(_folder, "start/age-band.txt")));
                CollectionAssert.DoesNotContain(FilesOf(_folder), "pulls/1.pull");

                // A deletion does take it.
                File.Delete(Path.Combine(_folder, PrivateFolder.Moved));
                File.Delete(Path.Combine(_folder, "start/age-band.txt"));
                Put(_old, "start/age-band.txt", "of the deleted one");
                Assert.IsTrue(Notes().ForgetAccount());
                Put(_old, "start/age-band.txt", "would not go");
                Open();
                CollectionAssert.DoesNotContain(FilesOf(_folder), "start/age-band.txt");
            }
            finally { AccountPlaces.AddMemory("PhoneFolder", () => { }); }
        }

        /// <summary>account.txt could not be moved, and the key is lost: the phone still knows that there was an account, and whose. After a deletion it does not.</summary>
        [Test]
        public async Task TheOldNoteOfThePlayerCounts()
        {
            var player = Guid.NewGuid();
            Directory.CreateDirectory(_folder);
            InTheWay("account.txt");
            Put(_old, "account.txt", player.ToString());
            Open();
            Assert.AreEqual(new[] { "account.txt" }, FilesOf(_old));
            OutOfTheWay("account.txt");
            DeviceAccount Account() => new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }, () => PrivateFolder.OldAccountNote(_folder, _old, _said.Add));
            Assert.AreEqual((SecretState.Lost, player), (Account().Open().State, Account().KnownPlayer!.Value));
            Assert.IsFalse(Account().IsNew());

            PrivateFolder.AccountIsGone(_folder, _old, _said.Add);
            Assert.IsNull(Account().KnownPlayer);
            Assert.IsTrue(Account().IsNew());

            // The new account has a note of its own, and that one counts.
            File.Delete(Path.Combine(_folder, PrivateFolder.Moved));
            var next = Guid.NewGuid();
            Account().Remember(next);
            Assert.AreEqual(next, Account().KnownPlayer);
            StringAssert.Contains("PhoneFolder.OldAccountNote", File.ReadAllText(Path.Combine(Repo, "client/Assets/Game/Net/GameNet.cs")));
            await Task.CompletedTask;
        }

        /// <summary>The app ended in the middle of a line of moved-in.txt. The next one is not glued to it.</summary>
        [Test]
        public void AHalfLineSpoilsNoOther()
        {
            Put(_folder, PrivateFolder.Moved, "acco");
            PrivateFolder.AccountIsGone(_folder, _old, _said.Add);
            FillOld();
            Open();
            Assert.AreEqual(OldFiles.Where(IsThePhones).Append(PrivateFolder.Moved).OrderBy(f => f, StringComparer.Ordinal).ToArray(), FilesOf(_folder));
            CollectionAssert.Contains(File.ReadAllLines(Path.Combine(_folder, PrivateFolder.Moved)), "account");
        }

        [Test]
        public void ADeletionMakesNoFolderWhereThereIsNone()
        {
            PrivateFolder.AccountIsGone(PrivateFolder.Nowhere, _old, _said.Add);
            PrivateFolder.AccountIsGone(_old, _old, _said.Add);
            PrivateFolder.AccountIsGone(_folder, "", _said.Add);
            Assert.IsEmpty(_said);
            Assert.IsEmpty(FilesOf(_old));
        }

        /// <summary>No half of an account.txt stays where no deletion finds it: not when a copy fails, and not when the app ended in it and the old one is gone.</summary>
        [Test]
        public void NoHalfFileStays()
        {
            FillOld();
            InTheWay("account.txt"); // the copy is made, and cannot get its right name
            Open();
            Assert.IsEmpty(FilesOf(_folder).Where(f => f.EndsWith(".moving", StringComparison.Ordinal)));
            Assert.IsTrue(File.Exists(Path.Combine(_old, "account.txt")));

            Put(_folder, "account.txt.moving", "half");
            Put(_folder, "start/age-band.txt.moving", "half");
            File.Delete(Path.Combine(_old, "account.txt"));
            Open();
            Assert.IsEmpty(FilesOf(_folder).Where(f => f.EndsWith(".moving", StringComparison.Ordinal)));
        }

        /// <summary>The storage is away at the first start: Unity names another folder, or one that is not there. The real old files still come when it is back.</summary>
        [Test]
        public void AnotherOldFolderAtTheFirstStart([Values(false, true)] bool sameName)
        {
            FillOld();
            var away = Path.Combine(_phone, "away");
            if (sameName) Directory.Move(_old, away);
            else Directory.CreateDirectory(away);
            PrivateFolder.Open(() => _folder, sameName ? _old : away, _said.Add);
            if (sameName) Directory.Move(away, _old);
            Open();
            foreach (var file in OldFiles) Assert.AreEqual(Content(file), File.ReadAllText(Path.Combine(_folder, file)), file);
            Assert.IsEmpty(FilesOf(_old));
        }

        /// <summary>With an update iOS gives the folder of the app another number. It is still the same folder.</summary>
        [Test]
        public void AnUpdateOnIosIsNoOtherFolder()
        {
            string At(Guid id) => Path.Combine(_phone, id.ToString().ToUpperInvariant(), "Documents");
            var (before, after) = (At(Guid.NewGuid()), At(Guid.NewGuid()));
            Put(before, "pulls/1.pull", "all of it");
            PrivateFolder.Open(() => _folder, before, _said.Add, _ => throw new IOException());
            File.Delete(Path.Combine(_folder, "pulls/1.pull"));
            Directory.Move(Path.GetDirectoryName(before)!, Path.GetDirectoryName(after)!);
            PrivateFolder.Open(() => _folder, after, _said.Add);
            CollectionAssert.DoesNotContain(FilesOf(_folder), "pulls/1.pull");
            Assert.IsEmpty(FilesOf(after));
        }

        private static bool IsThePhones(string file) => PrivateFolder.OfThePhone.Contains(file);

        /// <summary>A folder with something in it has the name of the file, or a file that of the folder: nothing can be put there.</summary>
        private void InTheWay(string name)
        {
            if (name.Contains(".")) Directory.CreateDirectory(Path.Combine(_folder, name, "in the way"));
            else Put(_folder, name, "in the way");
        }

        private void OutOfTheWay(string name)
        {
            if (name.Contains(".")) Directory.Delete(Path.Combine(_folder, name), true);
            else File.Delete(Path.Combine(_folder, name));
        }

        private sealed class Killed : Exception { }

        private static string Repo
        {
            get
            {
                var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
                while (folder != null && !File.Exists(Path.Combine(folder.FullName, "strings", "text.en.json"))) folder = folder.Parent;
                return folder!.FullName;
            }
        }

        private static string Content(string file) => "all of " + file;

        private void FillOld()
        {
            foreach (var file in OldFiles) Put(_old, file, Content(file));
        }

        private void WholeInTheNew()
        {
            Assert.AreEqual(OldFiles.Append(PrivateFolder.Moved).OrderBy(f => f, StringComparer.Ordinal).ToArray(), FilesOf(_folder));
            foreach (var file in OldFiles) Assert.AreEqual(Content(file), File.ReadAllText(Path.Combine(_folder, file)), file);
        }

        private string Open() => PrivateFolder.Open(() => _folder, _old, _said.Add);

        private static void Put(string folder, string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file))!);
            File.WriteAllText(Path.Combine(folder, file), text);
        }

        private static string[] FilesOf(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => f.Substring(folder.Length + 1).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToArray();

        private PrivacyInfo Privacy() => new PrivacyInfo { NowMs = _server.TimeMs, AgeAnswered = _band != null, Band = _band };

        /// <summary>The app is started: with its files in this folder, and nothing in memory.</summary>
        private StartFlow App(string folder)
        {
            var server = _server.Connect(new WaitingRequests(Path.Combine(folder, "waiting"), "1.0", () => _server.TimeMs, _ => { }));
            return new StartFlow(new DeviceAccount(_store, Path.Combine(folder, "account.txt"), _ => { }), server, e => throw new AssertionException(e.ToString()), new PhoneNotes(Path.Combine(folder, "start"), _ => { }), () => _server.TimeMs);
        }

        private static async Task AnswerAsync(StartFlow flow)
        {
            foreach (var tap in new[] { "month-5", "next", "year-1", "year-9", "year-9", "year-8", "next", "send" }) await flow.TapAgeAsync(tap);
        }
    }
}
