# The app

Unity 6000.3.31f1, URP with the 2D renderer, portrait only, iOS 16 and Android 10 or newer.

## What the real runs showed

On 2026-12-25 Unity 6000.3.31f1 opened this project on GitHub's machine twice. Both times it took the licence and gave it back. The
first run had one red test, the second none: 2 in edit mode, 27 in play mode. What Unity wrote in the second one is committed.

| Proved in Unity | Still open |
|---|---|
| Everything compiles, `Game.Sim`, `Game.Config`, `Game.Contracts` and `Game.Strings` too: `ClientBuildCheck.Compiles` | `ClientBuild` for iOS and Android: never run. The job installs neither of the two build modules |
| The four scenes load, Boot and Home too: `SceneTests.FourScenesLoad` | A phone: IL2CPP, frame rate, touch, how it looks. The runs have no screen |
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
- `python3 -I client/ci/meta.py fix` makes the `.meta` files. Commit them, `Comfort.meta` beside the folder too.
- `scripts/turn.sh dotnet test client/Dotnet/Tests` after `bash client/ci/prepare.sh`.

## Talk to the server

`await GameNet.Server.Service<IDailyService>().Open(request)`, from the main thread, with `Game.Net` in the asmdef. Every service
in `Game.Contracts` works at once. The connection does the rest: the session, a new login when it is over, and for a request that
changes something it keeps the bytes in a file and repeats exactly these until there is an answer, for one day at most. What still
goes wrong comes as `RpcException`: `ServerFaults.Of` says what it means for the app.

**The address** is in `Assets/Game/Net/Resources/app-settings.json`: `server`, and `store` for the Update button. A build for players
writes its own before it starts. No secret goes in there. `http` is refused, except for this machine and the house (10.x, 172.16-31.x,
192.168.x), and a build that is not a development build refuses it altogether: `Net/Editor/SettingsBeforeTheBuild.cs`. For
`ClientBuild` that is `-development`. Committed is `http://localhost:5000`: on a phone nobody is there, so it shows "No connection".

**The device secret** is the whole account, and only the phone has it: iOS Keychain (`Net/Plugins/DeviceSecret.mm`), Android Keystore
(`Net/Plugins/DeviceSecretStore.java`). In the editor a stand-in keeps it in `Library`. It cannot get into an app.

| What happens | What the player sees |
|---|---|
| New phone, with a backup | "Your account is not on this phone", with its number. Try again, or start a new account |
| New phone without a backup | A new guest |
| App deleted and installed again | iOS: the old account, as iOS keeps the Keychain. Android: a new guest, or the question above when a backup came back |
| The phone does not open the storage now | "Please try again". After three tries also "This does not help", which leads to the question above |
| Android has lost the key | The same question as on a new phone. The old file is kept. Before Android 13 a broken key looks like the row above |

**The words** come from `/strings`. The editor reads the files there, and `Boot/Editor/TextsIntoTheBuild.cs` takes them into a build.

Without Unity: `Net/Tests/Logic` and `Boot/Tests/Logic` with a stand-in for the network, and `Dotnet/ServerTests` with the real server
(`scripts/check.d/45-client-server.sh`).

## What is never committed

`ci/prepare.sh` brings in the NuGet libraries (`NuGet/Game.Client.NuGet.csproj`) and the links to `/sim` and `/shared`. A new
package: one line there, and its version in `Directory.Packages.props`. A new Unity package: `Packages/manifest.json`.

## The Unity job

`.github/workflows/client.yml` runs only for main: once for each new number in `ci/run-number.txt`, or by hand. So each login is one
reviewed commit. It uses the serial from the founder's own Personal licence file (`ci/serial.py`, ruling R32). The founder allowed it
for the whole development (R53). Stop at once when Unity asks for a code or a captcha, or says that the account is locked.

Its log is public. `ci/redact.py` takes the login out of it in every form that we know a log to use: for JSON (three deep), XML,
addresses, base64 (also twice, and of UTF-16), hex, over two lines, with colours in it. In doubt it hides. What it does **not** find:

- a value with an empty line, a time or a line number in the middle;
- a value packed any other way: written for JSON or XML first and then as base64, hex of UTF-16, zip, a hash, backwards;
- a part of a password. Half a serial it does find;
- a value it was not told, without the look of a login: a word, or a random text of under 40 characters, like `kp4qr`. What follows
  "access token" it does hide, unless it is a plain word.

`ci/handover.py` looks for the same, but lets a long random text pass: Unity's files are full of ids and commits.

A login value of under 4 characters stops it, and then nothing of the log is shown.
