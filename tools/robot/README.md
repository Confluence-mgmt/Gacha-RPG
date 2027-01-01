# The robot that plays the real app

For whoever tests the game or builds this. The app here is the real one: the same scenes, pictures, sounds and code as the test build for phones, made by Unity for 64-bit Linux.
It needs no Unity and no licence to run.

## Where the app comes from

- **Start:** GitHub, Actions, robot, Run workflow, branch main. Never while another Unity run waits: of those that wait, GitHub keeps only the newest. `.github/workflows/robot.yml`.
- **What comes out:** `game-linux` at the bottom of the run's page, for 14 days. `game.x86_64` starts it. GitHub's zip forgets that it is a program: `chmod +x game.x86_64`.
- **What the build needs:** nothing beside Unity's Linux editor. That editor brings the Linux player with Mono (`Editor/Data/PlaybackEngines/LinuxStandaloneSupport`, looked up in 6000.3.31f1). Unity's
  [release list](https://services.api.unity.com/unity/editor/release/v1/releases?version=6000.3.31f1&platform=LINUX) offers only IL2CPP and the server kind as extra parts, and we take neither. So there are no new terms to accept.
- **How it signs in:** by the scripts, the guard and the queue of `phone.yml`, word for word (`RobotJobTests`). A refused sign-in in one of the three jobs stops them all: `client/README.md`.
- **The search for keys:** `check_game.py` reads every file with the search of `tools/phone/check_app.py` before anything is handed over. Only a file that is byte for byte one of Unity's own may hold what looks like a key. The login is looked for in those too.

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

## Not proven yet

Written on 1 January 2027, before the first run on main. Nobody can start the workflow before it is there. So these are still open: that Unity makes the app, how long that takes, how large it is, and that it starts on a machine without a graphics card.
Proven without Unity: the workflow and the script with a pretend Unity, the search with a made-up app, and that all the code of the app compiles for the Linux player against the libraries of Unity 6000.3.31f1.
