# The game on Android: how to install the test version

For the person who tries it. No programming, about ten minutes the first time.

This page is about the app. **To play the whole game** you also need the game server on your Windows computer, a second file from the same day: `tools/playtest/README.md`. Start that one first.
Without it the app offers one fight and nothing more.

## 1. Get the file

1. Open the page of the finished run on GitHub: **Actions**, then **phone** on the left, then the newest one with a green tick. You must be signed in to GitHub.
2. At the bottom, under **Artifacts**, click **game-apk**. A file `game-apk.zip` arrives. It is there for 7 days; after that a new run makes a new one.
3. Unpack the zip (double click on a Mac, right click and "Extract all" on Windows). Inside is **game.apk**. That is the game.

`game-aab` is the kind of file that Google Play wants. No phone can install it. You do not need it.

## 2a. In BlueStacks

The game needs **Android 10 or newer** and the processor type **ARM 64-bit**. The usual instance of BlueStacks is often older, so make a new one:

1. Open BlueStacks 5, then the **Multi-instance Manager** (the sign with the stacked windows at the side).
2. **Instance**, then **Fresh instance**. Choose **Android 13**, or Android 11 if your BlueStacks still offers it. Not Nougat (7) and not Pie (9): they are too old.
3. In the settings of the new instance choose for **ABI setting** an entry with **ARM 64-bit** (also written ARM64 or arm64-v8a). "ARM 32-bit" alone is not enough. If there is a choice of the picture size, take **Portrait**, 1080 x 1920. Then **Create**, and wait until it is loaded.
   (The names of these buttons come from BlueStacks' help pages, in excerpts only. In your version one may be called a little differently.)
   Is there no ARM 64-bit in the list? Create the instance with what there is, start it, and look in its own settings (the cog wheel) under **Advanced** for the ABI setting. If it is not
   there either, take the other Android version, or a newer BlueStacks.
4. **Start** the new instance.
5. Click **Install APK** at the side (an Android sign with a plus) and choose **game.apk**. Dragging the file onto the window does the same.
6. The game stands on the home screen of BlueStacks as **Fragments of Infinity**. Click it.

If the picture stays black or looks wrong: settings of the instance, **Graphics**, change the renderer (OpenGL, Vulkan or DirectX), restart it.
If it says "App not installed": the ABI setting is not ARM 64-bit, or an older test version is still there (see 4).

Unity, which the game is made with, does not promise that it runs in such a program. BlueStacks is good for the look, the menus and the way it plays. How fast it is, how warm the
phone gets, the battery and the feeling of the finger can only be judged on a real phone.

## 2b. On an Android phone

Android 10 or newer. An old or a borrowed phone is fine.

1. Bring **game.apk** onto the phone: with a cable, or send it to yourself, or open the GitHub page on the phone.
2. Tap the file on the phone (app **Files**, folder **Downloads**).
3. The phone asks whether this app may install others. Tap **Settings**, switch on **Allow from this source**, go back.
4. **Install**. If Play Protect warns that it does not know the developer: **More details**, then **Install anyway**. That is right for a file that comes from no store. Do it only for
   the file that you took from our own GitHub page.
5. **Open**.

Afterwards you can switch off "Allow from this source" again.

## 3. What you see

1. For a moment Unity's own sign, then the start screen with the name of the game.
2. **With the game server** (its window says READY): the game asks for a month and a year of birth, and then it begins. In BlueStacks it finds the server by itself.
3. **"No connection"**: it does not find the server. On a phone that is right the first time. Tap **Server address** at the bottom. For BlueStacks on the same computer there is a button. For a phone type the number that the
   window of the server shows, such as 192.168.1.20. The game keeps it. More: `tools/playtest/README.md`, 5.
4. **Play a fight** at the bottom needs no server and no account: a team of four with Kaeda in front, three waves, a Fire Giant at the end. **The figures are plain shapes** in this
   version, also Kaeda: her painted figure comes into the app with a later one. **Leave** brings you back to the start screen.
5. Small in the corner at the bottom left: version, **number of the build** and commit, such as `v0.1.0 · 12 · 1a2b3c4d`. Say this line when something is wrong.

## 4. A newer version

Each run signs its file with a new throwaway key, so Android takes it for another maker's and refuses to put it over the old one. **Delete the old test version first**, then install the
new one. **The new one begins with a new player**, because the key to the old one was in the old app. **Gifts** (`tools/playtest/README.md`, 4) gives the new player everything at once.

The test version is an app of its own (`dev.gacharpg.test`). It can lie beside the real game later.

---

# For whoever builds it

- **Start:** GitHub, Actions, phone, Run workflow, branch main. Leave the field for the server empty: then the app looks for the server of `tools/playtest` on the computer that BlueStacks runs on. Start `playtest` on the same commit too, so that the two fit together. Never while another Unity run waits: of those that wait, GitHub keeps only the newest.
- **What it does:** `install-android.sh` puts Unity's Android part and the JDK, SDK and NDK from `android-parts.txt` (each with its checksum) into the Unity that `client/ci/install-unity.sh` brings.
  `client/ci/unity-tests.sh phone` builds. `check_app.py` unpacks both files, searches them for keys, looks at what Google asks, and whether the manifests of our own libraries are in them (no backup, the window for saving a file). Only then they are handed over.
- **Google's terms:** Unity's list names Google's licence terms for the SDK and NDK (https://developer.android.com/studio/terms). Whoever installs these parts agrees to them.
- **The key:** Android's debug key, made by Unity on GitHub's machine and gone with it. The `.aab` has the same one, so Google Play refuses it. The key for the store is made once and never lost: the person's decision (T-008).
- **The id for the store** is empty in `BuildOrder.StoreId`, and a build for the store stops there. It can never change after the first player has the game.
- **The number** is that of the run in GitHub's list of `phone`. It starts again at 1 if the file `phone.yml` gets another name: then add to it.
- **Another Unity:** `android-parts.txt` anew from Unity's list, whose address stands in it.
- **After a refused sign-in** nothing starts any more, here and in `client`: `client/README.md`.
- **The texts of our own program** lie in `global-metadata.dat`, one behind the other with nothing between them. `check_app.py` reads the table in that file and shows the search each text by itself,
  and then once more the file as it lies there. It knows version 39 of the file (Unity 6000.3). Another Unity may write another version: then the check stops and names it, and `PARTS` and `VERSION` have to be looked up again.
- **A find** is said with the rule, a word like "key" before it, its length, its kinds of letters and the start of its SHA-256, never with its value. A text that you suspect can be compared:
  `printf %s 'the text' | sha256sum`. There is no hash when the value could be guessed from it: for passwords, for what is not clearly made by chance, and for everything while a value of the login is in the app.
- **"only across texts"** is a find that is there only because several texts lie side by side. The log says for each of them whether everybody can read it (Unity's own files, a package, our own repo) and where.
  **It is let through, and the log says so**, when it is the rule `generic-api-key`, every one of its texts stands whole in Unity's own files (also its packages `com.unity.*`) or in our repo, none of our own has 16 signs in a row with a digit among them, as a key would,
  and no value of the login is in the app. Everything else stops. All public, but one from another maker's package, and looked at: then an entry in `NEIGHBOURS` in `check_app.py`, with its reason.
  "NOT FOUND in anything public" means that somebody has to find out where that text comes from.
- **What the search cannot see:** a bare value with no word such as "key" or "token" near it, unless keys of its kind have a form of their own. Nor a key without any digit, or with fewer than 16 signs, that lies bare in our own repo:
  behind a harmless "... Key:" it is let through, with a line in the log. The check of the repo has to find that one.
- **`com.unity.*` is trusted by the name of its folder** in `client/Library/PackageCache`, which the job takes from GitHub's cache. Never put a package of our own or a changed one there under such a name.
- **A find that is none:** look at it on a machine of your own first. Then an entry in `.gitleaks.toml` with its reason.

Sources, looked up on 28 December 2026: [Android versions of BlueStacks](https://support.bluestacks.com/hc/articles/360058931031), [Android 13 in it](https://support.bluestacks.com/hc/articles/34110431525261),
[its ABI setting](https://support.bluestacks.com/hc/articles/360058929011), [an instance with ARM](https://support.bluestacks.com/hc/en-us/articles/4405621765645-Solution-for-Mirrativ-crashing-on-BlueStacks-5),
[how to install a file](https://support.bluestacks.com/hc/articles/360057712191),
[what Google Play asks of new apps](https://support.google.com/googleplay/android-developer/answer/11926878).
