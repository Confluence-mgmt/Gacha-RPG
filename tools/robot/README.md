# The robot that plays the real app

For whoever tests the game or builds this. The app here is the real one: the same scenes, pictures, sounds and code as the test build for phones, made by Unity for 64-bit Linux.
It needs no Unity and no licence to run.

## Play it

On a plain Linux machine with four processors, such as a cloud session. It needs no graphics card and no sound card. The first time it installs what is missing (Ubuntu's own packages, PostgreSQL 16) and makes the server, which takes a minute.

```bash
bash scripts/setup.sh && export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet
id=$(gh api repos/Confluence-mgmt/Gacha-RPG/actions/runs/<run>/artifacts --jq '.artifacts[] | select(.name == "game-linux") | .id')
gh api repos/Confluence-mgmt/Gacha-RPG/actions/artifacts/$id/zip > /tmp/game.zip && unzip -q /tmp/game.zip -d /tmp/game-linux
bash tools/robot/play.sh /tmp/game-linux                  # the first session, at 1080x1920
bash tools/robot/play.sh /tmp/game-linux --hand mouse     # presses, rests and pulls slowly, as somebody with a mouse in BlueStacks. Play both
bash tools/robot/play.sh /tmp/game-linux --script first_fight --hand tap   # only the first fight, and only with taps. Also --hand thumb and --hand mouse
bash tools/robot/play.sh /tmp/game-linux --script long_session             # reads each page, skips nothing, and after 1-3 waits for hand.sh
bash tools/robot/play.sh /tmp/game-linux --size all       # at 1080x1920, 900x1600, 1080x2400 and on a tablet, one after the other
```

Each run is a fresh install with a new and empty server. It leaves a folder, and says where:

| File | What it is |
|---|---|
| `report.txt` | Read this first. GREEN or RED and why, how far sound and picture are apart, faults of the app, cut words and covered buttons |
| `film.mp4` | All of it with its sound, in the time of the game. A white picture with a beep stands at both ends: see below |
| `pictures/` | The glass before each tap, and at each moment of a fight |
| `taps.txt` | Each tap: when, where, on what, on which page, and where it led |
| `app.log`, `server.log` | What the app and the server said |
| `run.json`, `finds.txt` | What a rescue needs, written as the run goes |

Exit: 0 green, 1 red, 2 the machine was not ready, which says nothing about the app.

### When the machine goes out in the middle

A run that was cut off has no `film.mp4` and no `report.txt`. Both can still be made, because pictures, sound, taps and finds are written as the run goes. Only the last few seconds are lost:

```bash
bash tools/robot/play.sh --rescue /tmp/gacha-rpg-robot/runs/<time>/1080x1920
```

It refuses a run that still goes on or that came to its end, and touches nothing then. The report is always red and says CUT OFF. What stands below that is true all the same: the faults in the log, whether sound and picture fit at the first clap, and whether the game is heard.

### Step by step, seeing only what a player sees

```bash
bash tools/robot/play.sh /tmp/game-linux --by-hand &      # it waits for you, and the game stands still while you think
bash tools/robot/hand.sh look                             # a picture of what is there
bash tools/robot/hand.sh tap 540 1290                     # in points of that picture, from its top left
bash tools/robot/hand.sh swipe 130 1600 130 1400 150      # from, to, in so many milliseconds
bash tools/robot/hand.sh drag 130 1600 130 1400 600 900   # as with a mouse: rests for 600 ms, then goes for 900
bash tools/robot/hand.sh hold 130 1600 800
bash tools/robot/hand.sh two 130 1700 400 1700 66         # two fingers: the second comes 66 ms later, and they go together. Apps built before 2 January 2027 refuse it
bash tools/robot/hand.sh wait 2000                        # of the game's time
bash tools/robot/hand.sh end                              # now the film is made
```

Each gives back one picture and the time. It tells no name of a page and no list of buttons. To judge as a player, do not open `taps.txt` before the end.

### When is a run red

- **Dead end.** For 10 s of the game there is nothing that a finger reaches, and nothing goes on by itself: the app says so, on every page (`DeadEnd.cs`). Or the next step of the script does not come for 10 s, and each thing that a finger reaches was tapped without an answer.
  The report has the picture and the name of the page. When one of them does lead on it is no dead end: then the page or the script has changed, and the report says that.
- **Frozen.** The app makes no first picture within four minutes, or later gives no sign of life for 90 real seconds: its game thread is stuck, as in the fight of 1 January 2027 (#374). The report names page, second and order, the film goes up to that moment, and `app-output.log` may say where each thread stood. An app that is only slow goes on.
- **A fault in the log of the app**, a film whose sound and picture do not fit, or an app that ended by itself.
- **Told, and not red:** cut words, things on each other, buttons outside or under something. The real pages are measured by the same code as the pictures of every run (`client/ci/places.py`). What is known of them stands in `PlacesTests`.

### Another script

A file beside `first_session.py` with `play(p)`, and `--script <its name>`. `p.tap("Go")` waits for the button, makes a picture and taps its middle. `p.until(...)` waits, `p.do("swipe ...")` does anything else.

## How it works, and what the film proves

- **The finger** is a touch screen of Unity's own Input System. The robot only fills its queue, as the driver of a real one does, and from there on everything is the app: the same hit test, the same gestures. It calls nothing of the game (`RobotBuildTests.TheRobotOnlyTouchesAndLooks`).
- **Time.** Drawing with the processor is slow. So each picture is the same step of time, 1/30 s, however long it took. Unity has `captureDeltaTime` for that, but "captureDeltaTime does not have any affect on Time.unscaledTime", and our whole game lives by that one.
  So everything that moves asks `GameTime`, and a test keeps it so (`UnityCodeTests.OneClockForEverythingThatMoves`). Never quicker than life: a picture takes at least its 1/30 s.
- **Sound** comes from Unity's `AudioRenderer`: for each picture exactly as many samples as belong to it. So music, blows and pictures keep together whatever the machine does.
- **The proof** is made on the finished mp4, not on what we meant to write: the app shows a white picture and plays a beep at the same moment, at the start and at the end. `film.py` finds both and measures how far they are apart. More than 45 ms too early or 80 ms too late is red.
  People notice 45 ms too early and 125 ms too late ([ITU-R BT.1359-1](https://www.itu.int/rec/R-REC-BT.1359)).
- **Only in this app.** All of it stands behind `GAME_ROBOT`, a word that `BuildOrder` gives to `-as linux` alone. Neither the phones' test app nor the one for the stores has it: `RobotBuildTests` reads the code with the symbols of each build, and `tools/phone/check_app.py` looks for it in the finished files.

## What it can never show

- **Real speed.** Whether the game stutters, loads too long or gets hot. `report.txt` says how long the machine took, and that is the machine. A real phone is needed.
- **What lives by a real clock** runs on while the game stands still or is slow, so in the film it looks shorter than on a phone: the wait for an answer of the server, the time limit of a request, and how far a list glides on after a swipe (Unity moves it by its own clock). A list that is pushed and held is right.
- **How a real thumb feels:** a swipe here is a straight line, quick or slow. Whether it is easy to do, a person has to say.
- **How it sounds on the small speaker of a phone.** What the game plays, and when, is right. So somebody can listen to the film and judge the sounds themselves.

## Where the app comes from

- **Start:** GitHub, Actions, robot, Run workflow, branch main. Never while another Unity run waits: of those that wait, GitHub keeps only the newest. `.github/workflows/robot.yml`.
- **What comes out:** `game-linux` at the bottom of the run's page, for 14 days. `game.x86_64` starts it. GitHub's zip forgets that it is a program: `chmod +x game.x86_64`.
- **What the build needs:** nothing beside Unity's Linux editor. That editor brings the Linux player with Mono (`Editor/Data/PlaybackEngines/LinuxStandaloneSupport`, looked up in 6000.3.31f1). Unity's
  [release list](https://services.api.unity.com/unity/editor/release/v1/releases?version=6000.3.31f1&platform=LINUX) offers only IL2CPP and the server kind as extra parts, and we take neither. So there are no new terms to accept.
- **How it signs in:** by the scripts, the guard and the queue of `phone.yml`, word for word (`RobotJobTests`). A refused sign-in in one of the three jobs stops them all: `client/README.md`.
- **The search for keys:** `check_game.py` reads every file with the search of `tools/phone/check_app.py` before anything is handed over. Only a file that is byte for byte one of Unity's own may hold what looks like a key. The login is looked for in those too.
  In `.resS` and `.resource`, where Unity puts [only pictures, meshes, sound and films](https://docs.unity.com/en-us/engine/6000.3/manual/building-and-publishing/build-content-output), the four rules that only guess (a word, a sign, then anything) do not stop the hand-over:
  500 MB of random bytes had no such find, but the colors of our own public pictures have some (measured on 1 January 2027, `banner_c1_1.png`). The log names each one. A text that only has the name of such a file stops all the same: the file as a whole has to be raw (`is_raw`). All rules that know the form of a key, and the login in every form, count there as everywhere.
- **A find** says what lies around it, so that one sees at once whether somebody wrote it there: text, names or texts of a program, or raw data, with the share of readable signs. Never its value.

## What is different from the app on a phone

| Here | On a phone |
|---|---|
| Mono runs the code | IL2CPP does. A fault of IL2CPP, such as code that was stripped, does not show here |
| Mesa draws with the processor, OpenGL 4.5 | The graphics chip draws, Vulkan or OpenGL ES |
| Pictures are not packed | ASTC 6x6, which changes colors a little |
| The key of the account lies in an open file (`RobotSecretStore`) | Keychain or Keystore |
| No notch: the whole window is safe | The safe area is smaller |
| No window for saving a file, no sign-in with Apple or Google | Both are there |

What a computer has and a phone has not is set in `ClientBuild.Linux` and taken back afterwards: a window of any size, going on without the focus, OpenGL. A build for Linux that is no test build does not compile.

## Proven, and not yet

On 1 January 2027 the app of main `aea7e432` was played by this robot from a fresh install to Home at all four sizes, with film and sound, and by hand as far as 1-5. Films, pictures and what a player would find broken: branch `claude/T-254-first-play`, `docs/pictures/T-254/`.
It starts on a machine without a graphics card. One second of the game takes about 4 seconds there.
Not yet: an app in which the robot looks at a fight the moment it is put up. In that first app such a look ended the robot, which then looked like a frozen game. The app is repaired (`RobotEyes`, `RobotRunner`), and until the older ones are gone nobody looks for 5 s (`LOADS` in `player.py`).
