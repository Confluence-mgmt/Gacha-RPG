# The app

Unity 6000.3.31f1, URP with the 2D renderer, portrait only, iOS 16 and Android 10 or newer.

## What no Unity has confirmed yet

**This project has never been opened in Unity.** Unity refused the founder's Personal licence on GitHub's machine on 2026-12-25
("Found 0 entitlement groups and 0 free entitlements", exit 198). Its files were written by hand from Unity's documentation.

| Proved by `dotnet` in `scripts/check.d/50-client.sh` | Written, but never run |
|---|---|
| The plain C# compiles as netstandard2.1 and C# 9, its tests pass | `ClientBuildCheck.Compiles`: every file with `using UnityEngine` or `UnityEditor` |
| `.meta` files: none missing, left behind or doubled | `SceneTests.FourScenesLoad` and `PortraitAndSafeArea` |
| Four scenes, in the build list, each with the `SceneFrame` | `SceneTests.FeatureRegistersItself`: that Unity calls a `Register` method |
| `Game.Sim`, `Game.Config`, `Game.Contracts` and `Game.Strings`: links to the one source, no copy | That Unity compiles them, and that `SharedCodeTests` gives the same result there |
| Settings in the text files: portrait, versions, ARM64, IL2CPP, Force Text. Every package pinned | `ProjectSetup`, which also has to make the URP asset. `ClientBuild` for iOS and Android |
| The grammar of all C# files, those for Unity too, but not the names they use from Unity | `ci/licence.sh`, `ci/unity-tests.sh`, `client.yml`. Only the download of the editor (`ci/install-unity.sh`) really ran |

The first time Unity opens it: `bash client/ci/prepare.sh`, open the project, menu Game > Apply project settings, run the tests,
commit what Unity wrote (`Assets/Settings`, `Packages/packages-lock.json`, the rest of `ProjectSettings`).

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

## What is never committed

`ci/prepare.sh` brings in the NuGet libraries (`NuGet/Game.Client.NuGet.csproj`) and the links to `/sim` and `/shared`. A new
package: one line there, and its version in `Directory.Packages.props`. A new Unity package: `Packages/manifest.json`.

## The Unity job

`.github/workflows/client.yml` runs only for main: once for each new number in `ci/run-number.txt`, or by hand. So each login is one
reviewed commit. It uses the serial from the founder's own Personal licence file (`ci/serial.py`, ruling R32). **At most three
attempts in all.** Stop at once when Unity asks for a code or a captcha, or says that the account is locked.

Its log is public. `ci/redact.py` takes the login out of it in every form that we know a log to use: for JSON (three deep), XML,
addresses, base64 (also twice, and of UTF-16), hex, over two lines, with colours in it. In doubt it hides. What it does **not** find:

- a value with an empty line, a time or a line number in the middle;
- a value packed any other way: written for JSON or XML first and then as base64, hex of UTF-16, zip, a hash, backwards;
- a part of a password. Half a serial it does find;
- a value it was not told, without the look of a login: a word, or a random text of under 40 characters, like `kp4qr`.

A login value of under 4 characters stops it, and then nothing of the log is shown.
