# HandOver: a file for the player

"Get my data" makes a file at the server (`server/Game.Server/Privacy/README.md`), and the player has a right to a copy that is really theirs. So the
phone's own window asks where to put it. Nothing of it stays in the app.

```csharp
var whose = files.Player;                                      // before the file is loaded
var end = await files.GiveAsync("my-data.json", bytes, whose); // Kept, Cancelled, NoRoom or Failed. It never throws
```

- `FileHandOver` (Logic) has the rules: private folder, window, gone again. `HandOverFeature.Files` is the one of the app, null where nobody can ask.
- `IPhoneWindow` is the phone: `Phone/AndroidWindow.cs`, `Phone/AppleWindow.cs`, a stand-in for the editor, and `PaperWindow` in the tests of `MenuPages`.
- The native parts lie in `Assets/Plugins/HandOver`.

## Where the file lies, and when it goes

| | Android | iOS |
|---|---|---|
| Folder | `getNoBackupFilesDir()/export` | `Library/Caches/export` |
| Who can read it | this app only | this app only |
| Backup | never | never |
| Window | `ACTION_CREATE_DOCUMENT`: the app writes into the place that the player chose | `UIDocumentPickerViewController`: Apple moves the file there |

**Never `persistentDataPath`:** on Android that is a public folder, on iOS it is `Documents`, which is in the backup.
**Not the share sheet on iOS:** it has "Copy", and then the data lies on the clipboard for every app. From the place that they chose, players send the file on themselves.

It is written only when all parts are there and the page still stands there. It goes when the window is closed, whatever came of it, when somebody else or
nobody is signed in, at every start of the app, and with a deleted account (`Game.App.AccountPlaces`, so Boot tries again until it is gone).

## The app ends while the window is open

- **iOS**, or the player sweeps the game away: the window goes too, and nothing was put anywhere. The next start clears up. The server keeps the file, "Load it again".
- **Android takes the memory** of a game that lies behind another window, which is common. That window belongs to `HandOverActivity`, not to Unity. Android makes
  it anew by itself and brings it the answer, so the file still arrives, and it then deletes the private one. If the end comes in the middle of writing, it begins again from the front.
- What could not be written whole is taken away again from the place of the player, if the place lets us.

## The makers' pages

Looked up on 2026-12-26.

| What | Where |
|---|---|
| Android's window, and that the right to write lasts until the phone is restarted | https://developer.android.com/training/data-storage/shared/documents-files |
| `getNoBackupFilesDir` is in no backup | https://developer.android.com/identity/data/autobackup |
| `exported`, themes, an activity that is made anew | https://developer.android.com/guide/topics/manifest/activity-element, https://developer.android.com/guide/components/activities/activity-lifecycle |
| Apple's window. It moves, and "Don't copy the document if you can avoid it" | https://developer.apple.com/documentation/uikit/uidocumentpickerviewcontroller |
| Its answers, which come once the file is at its new place | https://developer.apple.com/documentation/uikit/uidocumentpickerdelegate |
| `Library/Caches` is in no backup, `Documents` is | https://developer.apple.com/library/archive/documentation/FileManagement/Conceptual/FileSystemProgrammingGuide/FileSystemOverview/FileSystemOverview.html |
| A folder `.androidlib`, with its own manifest and without a `build.gradle` | https://docs.unity3d.com/6000.3/Documentation/Manual/android-library-plugin-create.html |
| Unity looks for no plug-ins inside of it. The `.meta` files in there are only for our own check | https://docs.unity3d.com/6000.3/Documentation/Manual/plug-in-inspector.html |
| `persistentDataPath` is public on Android | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-persistentDataPath.html |

## To try on real phones

`dotnet` proves the rules, not the windows. On an Android and an iOS phone, each once: keep, cancel, swipe the window away, Drive or iCloud as the place, a full
phone, the game ended while the window is open (Android: developer options, "Don't keep activities", and `adb shell am kill` after going to the home screen), and that the folder is gone afterwards.
