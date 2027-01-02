# The app

Unity 6000.3.31f1, URP with the 2D renderer, portrait only, iOS 16 and Android 10 or newer.

## What the real runs showed

On 2026-12-25 Unity 6000.3.31f1 opened this project on GitHub's machine twice. Both times it took the licence and gave it back. The
first run had one red test, the second none: 2 in edit mode, 27 in play mode. What Unity wrote in the second one is committed.

| Proved in Unity | Still open |
|---|---|
| Everything compiles, `Game.Sim`, `Game.Config`, `Game.Contracts` and `Game.Strings` too: `ClientBuildCheck.Compiles` | `ClientBuild.Android`: its first run is the first start of `phone.yml` (`tools/phone/README.md`). `ClientBuild.Ios`: never run |
| The four scenes load, Boot and Home too: `SceneTests.FourScenesLoad` | A phone: IL2CPP, frame rate, touch. How it looks: the pictures of every run, drawn by a computer |
| `ProjectSetup` ran and made the URP assets. Portrait, versions, ARM64, Force Text: `PortraitOnlyOnTheRightPhones` | Whether a run with the committed files changes them again: the log of the next run names each file ("not as in the repo") |
| Unity calls a `Register` method: `SceneTests.FeatureRegistersItself` | |
| The safe area on three screens, in the Battle scene: `SceneTests.PortraitAndSafeArea` | |
| The sim gives the same result as in `dotnet`: `SharedCodeTests` | |

`dotnet` checks on every push, in `scripts/check.d/50-client.sh`: the plain C# and its tests, the `.meta` files, the build list, the
settings in the text files, pinned packages, the links to the one source, and the grammar of the C# for Unity, but not Unity's names.

**To commit after a run:** the job hands over what Unity wrote as `from-unity`, a download at the bottom of the run's page, for three
days, also when a test was red: `Assets/Settings`, the two files that URP makes in `Assets`, `Packages/packages-lock.json`, all of
`ProjectSettings` and the two test reports. Compare it with the repo, commit it without `Build/`. **Everybody can download it**, so
`ci/handover.py` takes only these paths and looks through each file for the login, the licence and ids of the account. One find stops
it all. The log also names what else Unity changed. `ProjectSettings/PackageManager.policy` stays out, here and in the repo: Unity
scrambles it, so nobody can say what is in it, and makes it anew.

On a computer with Unity: `bash client/ci/prepare.sh`, open the project, menu Game > Apply project settings, run the tests.

`Game.Config` is linked in too. Newtonsoft.Json fills it through reflection, so `Assets/link.xml` tells IL2CPP to keep it. Whether
that is enough shows only on a phone.

## Add a feature

Only new files, in your own folder. Say the feature is called Comfort:

```
Assets/Game/Comfort/Game.Comfort.asmdef          "references": ["Game.App", "UnityEngine.UI"]
Assets/Game/Comfort/ComfortFeature.cs            makes itself known, see below
Assets/Game/Comfort/Logic/...                    plain C#, no UnityEngine: dotnet compiles and tests it too
Assets/Game/Comfort/Tests/Game.Comfort.Tests.asmdef
Assets/Game/Comfort/Tests/Logic/...              NUnit tests of the plain C#, run by dotnet and by Unity
```

```csharp
public sealed class ComfortFeature : IFeature
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register() => Features.Add(new ComfortFeature());

    public string Id => "Comfort";
    public int Order => 0;

    public void OnScene(SceneFrame frame)
    {
        if (frame.SceneName == SceneNames.Home) { /* build it in frame.Safe (uGUI) or frame.Menu (UI Toolkit) */ }
    }
}
```

- Never list it anywhere, never edit a scene: the scenes hold only the `SceneFrame`.
- Everything goes into `frame.Safe` or `frame.Menu`: both stay clear of the notch and the home bar. `frame.Background` does not.
- In a fresh work folder first `bash client/ci/prepare.sh`: it makes `Assets/Plugins`, and `meta.py check` is red without it.
- `python3 -I client/ci/meta.py fix` makes the `.meta` files. Commit them, `Comfort.meta` beside the folder too.
- `scripts/turn.sh dotnet test client/Dotnet/Tests` after `bash client/ci/prepare.sh`.
- Both sides of `Assert.AreEqual` with tuples need the same kinds of numbers: Unity's NUnit never finds `(1, 2)` and `(1L, 2)` the same. `Dotnet/Tests/Assert.cs`
  compares them as Unity does, so such a test is red here too. It does not see: `Within` on tuples, `Has.Property(...).EqualTo(tuple)`,
  `IsNotEmpty(null)`, `IsOrdered` with nulls, `AllItemsAreUnique` and `Assert.That(() => tuple, ...)`. There the two can still differ.
  What this NUnit does not have at all, such as `[NonParallelizable]` or `Assert.Multiple`, is red in `AssemblyWallsTests`, which compiles against NUnit 3.5.
  And a variable of the type `ActualValueDelegate<int>` in `Assert.That` is always red here: it is compared itself and not what it returns. Write the lambda there.
- Unity calls every `Register` before the first test, dotnet never does. So what a `Register` leaves in a static field is in Unity's tests and not here. For the windows of Apple and Google
  `Dotnet/Tests/AsInTheEditor.cs` does it here too: a test that starts the app says `LoginWindows.Use(null)`, or brings `PaperLogins`.
- dotnet builds all features as one assembly, Unity one per `.asmdef`. `Dotnet/Tests/AssemblyWallsTests.cs` therefore compiles every
  `.asmdef` of `Assets` by itself: an `internal` of another one, or a type of one that is not under `references`, is red with file, line and
  what to do. In the `Logic` folders it reports every error of the compiler, against .NET Standard 2.1 as in Unity. In the files that need Unity it reports only what is surely ours,
  and these stay unseen until Unity runs: wrong names of Unity or of its packages, a missing `UnityEngine.UI` or `Unity.*` under
  `references`, a line where the type of ours comes out of a call of Unity (`GetComponent<X>().Hidden`), and code under `#if` for a phone
  or a player, because it looks through the editor's eyes.

## Talk to the server

`await GameNet.Server.Service<IDailyService>().Open(request)`, from the main thread, with `Game.Net` in the asmdef. Every service
in `Game.Contracts` works at once. The connection does the rest: the session, a new login when it is over, and for a request that
changes something it keeps the bytes in a file and repeats exactly these until there is an answer, for one day at most. What still
goes wrong comes as `RpcException`: `ServerFaults.Of` says what it means for the app.

**The address** is in `Assets/Game/Net/Resources/app-settings.json`: `server`, and `store` for the Update button. A build for players
writes its own before it starts. No secret goes in there. `http` is refused, except for this machine and the house (10.x, 172.16-31.x,
192.168.x), and only a development build and a test build know that exception at all: `AppSettings.cs`, `Net/Editor/SettingsBeforeTheBuild.cs`. A build for the store refuses it at the build and again on the phone.
A test build looks for the server of a tester at home, `http://10.0.2.2:28211`, and lets the player type another address: `Net/Logic/HouseServer.cs`, `tools/playtest/README.md`. For
`ClientBuild.Ios` that is `-development`; `ClientBuild.Android` gets the address with `-server` and puts the file back afterwards (`BuildInfo/Logic/BuildOrder.cs`). Committed is `http://localhost:5000`: on a phone nobody is there, so it shows "No connection".

**The device secret** is the whole account, and only the phone has it: iOS Keychain (`Net/Plugins/DeviceSecret.mm`), Android Keystore
(`Net/Plugins/DeviceSecretStore.java`). In the editor a stand-in keeps it in `Library`. It cannot get into an app.

| What happens | What the player sees |
|---|---|
| New phone, with a backup or without | A new guest: no backup has a file of the app |
| The same iPhone, restored from a backup | The old account when the Keychain came along, and nothing is asked twice. Else a new guest |
| App deleted and installed again | iOS: the old account, as iOS keeps the Keychain. Android: a new guest |
| The phone does not open the storage now | "Please try again". After three tries also "This does not help", which leads to the question below |
| Android has lost the key | "Your account is not on this phone", with its number. Try again, or start a new account. The old file is kept. Before Android 13 a broken key looks like the row above |

**What the app keeps on the phone** lies in `Game.App.PhoneFolder.Path`, and nobody else names a folder (`ProjectRulesTests.NobodyElseNamesTheFolder`): on Android
`getNoBackupFilesDir()/kept`, on iOS `Library/Application Support/kept`, marked as left out of the backup. Never Unity's `persistentDataPath`: that one is
[public](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-persistentDataPath.html). What older versions left there moves over at the first start, file by file (`App/Logic/PrivateFolder.cs`).
A phone without the folder plays on as a full one does. `Assets/Plugins/PhoneFolder` tells Android that nothing of the app is copied, neither
[to Google nor to a new phone](https://developer.android.com/identity/data/autobackup).

**A library for Android** (`.androidlib`) needs a `build.gradle` of its own. Without one Unity takes its `libTemplate.gradle`, which looks for the manifest and `res` beside it and not in `src/main`, and Gradle
leaves both out without a word. `PhoneFolderTests.EachLibraryBringsItsManifest` wants the file, and `tools/phone/check_app.py` looks for what the libraries bring in the finished `.apk` and `.aab`.

**The words** come from `/strings`: `text.en.json`, `names.en.json` and one file per feature in `strings/text` and `strings/names`. The
editor reads the files there, and `App/Editor/WordsIntoTheBuild.cs` takes them into a build. **A screen of the menus**:
`Assets/Game/Menu/README.md`.

Without Unity: `Net/Tests/Logic` and `Boot/Tests/Logic` with a stand-in for the network, and `Dotnet/ServerTests` with the real server
(`scripts/check.d/45-client-server.sh`).

## What is never committed

`ci/prepare.sh` brings in the NuGet libraries (`NuGet/Game.Client.NuGet.csproj`) and the links to `/sim` and `/shared`. A new
package: one line there, and its version in `Directory.Packages.props`. A new Unity package: `Packages/manifest.json`.

## The Unity job

`.github/workflows/client.yml` runs by itself after every merge into main that changes something Unity reads: `client/` without its
`.md` files, the folders that `ci/link_shared.py` links in, and what builds them. Its `paths` list says it, and a test keeps that
complete. Server, notes, tickets, `config/` start none. Each run tests all of main. It also starts by hand on main. Never for a pull
request, another branch or a copy of the repo. One at a time, none is cut off, and of those that wait only the newest stays.
A red run is repaired before the next change to the app is merged. Edit mode is
one call of Unity, play mode one for each test assembly, so that one red assembly hides no other. Only the five that need no scene share a call (`together` in `ci/unity-tests.sh`). A call has 4 minutes, a normal one takes less than one.
A call that needed more than three quarters of its time
says so on the page of the run, also when it is green: a group that grows is cut off on the first slow machine, and that looks like a hang. `Game.Impact.Tests` had 232 of its 240 s in run 52288265456.
When a test hangs, the log has the stacks of all threads and the C# methods of the main one (`ci/stacks.sh`, with gdb), the name of the test
(`Assets/Editor/Tests/SaysWhichTest.cs`) and the last 150 lines. Then the others run again without it, three times at most, and the run is red.
A call that still begins tests when its time is up is slow and does not hang: it starts only once more, and then the next suite has its turn (T-269: Impact cost 17 minutes that way in each of two runs).
A crash names the last test that began and shows the first frames of its stack. **The last lines of the step for the tests, of the pictures and of the measuring say how many suites ran to their end, how many
tests passed of how many, and name each suite that did not finish.** One red suite in the list of results is not one fault: read those lines.
Unity itself can hang before the first test (run 52031110486): the main thread waited for ever on its way into the empty scene of the test runner.
Mono had stopped the other threads to clean up its memory, and Unity's own cleaning up was just then asking Mono for something. `unity-tests.sh` sees that after 2 minutes, writes the stacks and starts
it once more, with a yellow warning on the page of the run. Only a second time is red.
Unity's own build program can break off before the first test too (run 52478111395: "Internal build system error. Request cancelled while reading the binlog.", 3 s after the start, no report,
while 45 other calls of that run were well). Why is not known, and nothing public has these words. It starts once more in the same way, and the log then says what else was alive and how much memory and disk
were left. **When you see that warning, read those lines:** a `bee_backend` or `dotnet` that is older than the call, or no room, would be a cause that can be cured. Other words, a test that had begun, a report or an `error CS` are red at once.
When the download of Unity breaks off or stands still for a minute, `ci/install-unity.sh` begins it again, three times at most (run 52049587418).

### Pictures of every screen

After all tests the job runs `ci/unity-tests.sh pictures`: the play mode tests of the category `Pictures`, for which Unity draws. The step before leaves them out.
Every registered screen on small phone, tall phone and tablet, with its words and without, two moments of the test fight too. No other call draws.
A new screen needs one line in its own tests: `Assets/Game/UiKit/README.md`, Pictures.

**See them:** download `pictures` at the bottom of the run's page (kept for 14 days) and open `index.html` in it. Or, with the number of the run:

```bash
id=$(gh api repos/Confluence-mgmt/Gacha-RPG/actions/runs/<run>/artifacts --jq '.artifacts[] | select(.name == "pictures") | .id')
gh api repos/Confluence-mgmt/Gacha-RPG/actions/artifacts/$id/zip > /tmp/pictures.zip && unzip -q /tmp/pictures.zip -d /tmp/pictures
```

| Step of the run | Red when | What the log says |
|---|---|---|
| Pictures of every screen | Ubuntu's packages, the X server or OpenGL are missing. Unity has no graphics device, a test is red or hangs | `pictures: ` and what is missing, or the test by its name |
| Measure the pictures | None were made, a size is missing, a file is more than a picture, Git would take one, or `tools/ui` finds a fault | Each fault with its screen, in `check.txt` and `index.html` of the download too |

**A red one turns the whole run red, from the first run on.** A warning would be read by nobody. It hides nothing: these are steps of their own
behind all other tests, whose step is green or red by itself, and the pictures are handed over all the same. Then `unity-state.sh` says "red",
and the list of steps says whether it is only the pictures.

- **How it draws:** Mesa's llvmpipe, which is OpenGL 4.5 on the processor, into Xvfb, and Unity with `-batchmode -force-glcore`
  ([Unity's options](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/command-line-arguments/editor)). Unity 6000.3 brings nothing of its own for
  this: `-nographics` makes no graphics device at all. Vulkan on the processor (lavapipe) was left out, because
  [others saw it crash](https://github.com/darrisbutcher/Nexium/pull/169) on GitHub's machines where OpenGL did not.
- **Traps, each answered in `UiKit/Tests/TestGlass.cs`:** `WaitForEndOfFrame` [never comes in batch mode](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/waitforendofframe).
  There is no game view, so the camera and the panels are told to draw. Shaders are made before the picture, not beside it. The camera's
  picture has one sample for each pixel like the pipeline, because Mesa refuses a mix. Reading back is `ReadPixels`, which waits, and not `AsyncGPUReadback`.
- **Without a graphics device** (every other call) no `RenderTexture` may be made: Unity reports `RenderTexture.Create failed`, and any error in the log
  turns a test red. A camera that draws into one all the same ends Unity with a segmentation fault (runs 53144817603 and 53160447976). So `StageGlass` lets nobody play there, `TestGlass` gives the canvas its size without one, and a menu of the kit keeps no picture atlas there
  (`ToolkitSurface.WithoutGraphics`). Only a test that makes pictures has the category `Pictures`. What a screen does is
  tested without it, in the step before, so a broken virtual screen hides only the pictures.
- **Every picture must load by its name**: a check in edit mode (`Assets/Editor/PicturesThere.cs`). For one that does not, it says what Unity made of the
  file and what it said about it. The settings call imports such a picture once more first, and tells: `project setup: pictures`.
  Pictures that are only pointers of Git LFS stop the job before Unity starts.
- **Nothing secret:** all pictures come from tests with made-up players. `ci/handover.py` looks through `layout.json` and `words.txt`, where all words
  of a picture stand, and lets only a PNG pass that has pixels and nothing else (`ci/png.py`). One find stops both downloads.
- **Words in a menu** are drawn in layers (`MenuLettering`), because half of an outline of UI Toolkit grows into the letter: in the first full pictures small
  words were nearly black. Where their ink lies, `layout.json` takes from the width that UI Toolkit itself measures, since pairs like "To" stand closer.
- **Time:** the first run with all pictures (51919935511, 26 December 2026) took 14 min 26 s: getting Unity 208 s, Unity's tests 334 s (each start of Unity costs
  about 14 s beside its tests, ten starts), the 102 pictures 212 s, measuring them 34 s, looking through them 25 s. The goal is under 12 minutes. Since then
  Unity is unpacked on all processors, and the pictures are packed two at a time. `pictures time:` in the log says what drawing and packing took. The
  largest saving that is left is one start of Unity for all play mode tests, about 100 s, but then one that crashes takes the others with it.
  The pictures share a start: assemblies are put together until twenty tests are in a call, five calls today. One start for all met its limit of 7
  minutes (run 51960538375), and one that crashes takes what is in its call with it. A call that hangs begins once more without the test that hung.
  After 27 minutes none starts any more: those left out are named and the run is red. After 40
  GitHub cuts the step off, and then the script ends its Unity before the licence goes back. For that the workflow starts it with `exec`.
- **What a picture costs** (from Unity's reports of the runs 52246800453 and 52250674340 of 28 December 2026, the same 333 pictures, before T-181):

  | Seconds | Quick machine | Slow machine | Slow, after T-181 (worked out, not yet measured) |
  |---|---|---|---|
  | X server | 9 | 23 | 23 |
  | Starts of Unity | 18, 247 in all | 18, 331 in all | 5, 95 in all |
  | Gallery of the kit | 115 | 177 | 180 |
  | 13 pictures of fights | 110 | 164 | 169 |
  | Pages of the menus | 63, 672 in all | 63, 864 in all | 65, 585 in all |
  | **All** | **1154** | **1558** | **1052**, planned before: 1617 |

  Walking to a page (load the scene, sign in, tap) cost more than drawing it, and it was done again for each size. Now each page is opened once and
  gets one glass after the other. A `KitScreen` builds itself anew on another glass, which it did for every picture before too: a page opens in
  the window. Everything else of the game stands still between the sizes. The menu looks at
  the glass once more without time passing (`ILooksAgain`), because some pages lay themselves out by its height. Fights are still opened for each size (`eachAnew`).
- **After T-181** (run 52299310318, a slow machine, 339 pictures): 1,098 s. X server 10, five starts of Unity 103, gallery 183, 13 fights 164, 65 pages 637. Of all tests 307 s went to drawing and
  57 to waiting for packed files; for the other 620 no line said what they were. Since then the letters and pictures of the look are kept for a whole call, the shapes of a fight are made once
  (they took about 2 s at each opening), one frame passes before a picture and not three, and what the camera sees is not drawn again only to hide the words of a menu. Worked out: 100 to 200 s
  less. The line `pictures time:` now also says how long pages took to open, until they stood, and to be written.
- **Where the seconds go** (run 52311207988, 342 pictures, 1,058 s, still without the change of PR 253; in brackets run 52299310318, 339 pictures, 1,097 s):

  | Seconds | |
  |---|---|
  | X server | 10 (10) |
  | Five starts of Unity | 92 (100): 16 to 21 each (18 to 22). The first page of a call takes about 5 more than the others |
  | Gallery of the kit, 35 pages | 173 (183): tall 77, small 44, tablet 52. About 28 of the tall one is what is made for the first time |
  | 13 pictures of fights | 159 (164): 12.3 each (12.6) |
  | 66 pages of the menus | 624 (636 for 65): 9.5 each (9.8) |

  Within all of these, 294 (307) went to drawing and 55 (57) to standing still until files were packed. One page in one size takes 0.6 s and 0.3 s more for each million
  pixels, worked out from the small and the tablet gallery. So the three sizes of a page are about 4 of its 9.5 s, and the way to the page is the rest.
- **After T-203** Unity no longer stands still while files are packed and written: that goes on beside the next size, and each test still waits for its own files and turns red
  with them (`Tests/Logic/Beside.cs` of the UiKit).
  Not taken: one opening of the gallery for all sizes saves two loads of a small scene, 3 s at most, and would come within 7 s of the three minutes that Unity gives a test.
- **With PR 253** (run 52335204487, green, 342 pictures): **634 s**. X server 9, five starts 77, gallery 98 (45, 27, 26), 13 fights 54 (4.2 each), 66 pages 395 (6.0 each). Within these: opening pages 128,
  until they stand 194, drawing 108, standing still for packed files 38, writing 35. **Part of that is the machine:** its settings step, the same work each time, took 103 s and not 144 as in
  run 52299310318. On such a slow machine a page would cost 8.4 s, a fight 5.8 and the gallery 137. The first page of a call still takes longer (9.3 s, the others 5.7).
- **What a next screen costs:** the prices stand at `NoPictureIsLeftOut`: those of run 52335204487, as they would be on a slow machine. It adds them up before the merge and says how many more pages
  there is room for. Each run prints its own, in its lines `pictures: measured`, also the first screen of a call, the way to a page and each size. What T-203 saves is in none of them yet.
- **No picture gets lost:** `ci/screens.txt` names every screen. A test compares it with what the tests ask for, and `ci/pictures.py` with what the run drew.
- **Places are measured before Unity too:** `PlacesTests` gives the pages of the preview to the same code of `tools/ui` (`ci/places.py`): overlaps, words in their boxes, tap areas, the safe
  area. Colors, and how wide Unity sets a word, only this run can say. What is known there stands in its list `Known`.
- **A look at the download:** `index.html` shows every screen in three sizes with its faults above it, `check.txt` has all faults as text. Beside each
  `picture.png` lies `bare.png`, the same without words, and `layout.json`, what should be where. For how it is meant: the preview of the same page
  (`Assets/Game/UiKit/README.md`).

A run that wrote something new, or changed a committed file, says so in its log ("not as in the repo") and stays green. The third one
wrote only `URPProjectSettings.asset`, which is committed now.

`scripts/unity-state.sh <merge commit>` says how it ended: not started, running, green, red or refused.

A run that somebody stops gives the licence back too. GitHub ends only the shell of a step, so `ci/licence.sh return` first waits up to a minute
for a sign-in that still runs, and ends whatever Unity is left. Only when the sign-in surely took nothing
is there no return: no licence file, and no word of one in its log, which stays on the machine until then. In doubt it gives back. After a stop during the sign-in or the
return the next run waits for step 2 below. After one between them, with the licence given back well, it goes on by itself.

It uses the serial from the founder's own Personal licence file (`ci/serial.py`, ruling R32), for the whole development (R53).

**After a refusal nothing signs in again**, here, in `phone.yml`, which makes the files for phones, and in `robot.yml`, which makes the app for Linux (`tools/robot/README.md`): it is one account, one licence and one queue. Each run first asks GitHub how the last sign-in ended (`ci/sign_in.py`). Only "taken and
given back, both well" lets it go on. Red, cut off or without an answer counts as refused: a code, a captcha, a wrong password, but
also a network that failed just then, or somebody who stopped the run in the middle of it. A run that ended in GitHub's own first
steps, or before the sign-in, does not count, if GitHub's list says so for certain. If it does not, the run counts as refused too,
although nothing signed in: its log then ends before "Take the licence". The way on is the same, with that as the reason. Then:

1. Tell the founder. They sign in on unity.com by hand and see whether the account is fine.
2. Put the number of the job, which the red log and `unity-state.sh` name, into `ci/sign-in-again.txt`, with the reason. Have it
   reviewed and merge it. That merge starts the next run. The line allows what comes after this one refusal, not after a later one.

Never delete a run: GitHub's list is the memory, and without any sign-in in it nothing goes on. Never press "Re-run" on any of the
first five in GitHub's list (`client` #1 to #5, 25 December 2026, up to 23:05 UTC): #1 and #2 were on a branch of T-006, #3 to #5 are
the three real ones on main, and none of them asks first. At 1,000 runs of one kind GitHub shows no more, and then every run stops
with these words: `ci/sign_in.py` needs a change by then.

Its log is public. `ci/redact.py` takes the login out of it in every form that we know a log to use: for JSON (three deep), XML,
addresses, base64 (also twice, and of UTF-16), hex, over two lines, with colours in it. In doubt it hides. What it does **not** find:

- a value with an empty line, a time or a line number in the middle;
- a value packed any other way: written for JSON or XML first and then as base64, hex of UTF-16, zip, a hash, backwards;
- a part of a password. Half a serial it does find;
- a value it was not told, without the look of a login: a word, or a random text of under 40 characters, like `kp4qr`. What follows
  "access token" it does hide, unless it is a plain word.

**The app's own pictures come through Git LFS**: a checkout alone holds 130 bytes of text for each. The job fetches those under `client/` and never those of
`art-src`, which Unity does not read (137 MB on 27 December 2026). What it fetched it keeps in GitHub's cache, under a key made of the asked pictures, so a
run fetches only what no run before has kept. Measured that day on fresh checkouts with the same commands: nothing kept 30.7 MB (191 pictures), the same
pictures kept 0 bytes, the pictures of the old look kept 30.2 MB. `git lfs prune` throws away what the commit no longer needs, so the cache does not grow.
A free account has 10 GiB of traffic and 10 GiB of storage a month, and what GitHub's own machines fetch counts
([GitHub](https://docs.github.com/en/billing/concepts/product-billing/git-lfs), looked up on 26 December 2026): about 350 runs without any cache. When it is
used up LFS stops for the rest of the month, and the job with it. The check for every push fetches none.

The job uses actions from GitHub alone, each by its full commit. A newer one is a change like any other.

`ci/handover.py` looks for the same, but lets a long random text pass: Unity's files are full of ids and commits. A find names its shape, line and test, never the
value. A test of ours can trip it: a value like `me@example.com` in a `TestCase` is part of the test's name, and so of Unity's report.
`HandoverTests.OurOwnTestsDoNotLookLikeALogin` finds that before the merge.

A login value of under 4 characters stops it, and then nothing of the log is shown.
