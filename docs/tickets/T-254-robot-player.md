## T-254 The real app is played from the first tap, filmed and heard

**User:** What I would stumble over, a robot and testers have seen and heard before me, in the same app that I get

**Lane:** serial

**Read:** This file, `client/README.md` ("The Unity job"), `tools/phone/README.md`, `tools/playtest/README.md`, rulings R8, R24, R32, R53, R100

**Borrows:** Unity's own Linux player, `Time.captureFramerate` and `AudioRenderer`, the Input System's own touch screen, Xvfb and Mesa as in `client/ci/unity-tests.sh`, ffmpeg, PulseAudio; the licence scripts, the guard and the search for keys of `phone.yml`

**Owns:** `.github/workflows/robot.yml` `tools/robot/` `client/Assets/Game/Robot/` `client/Assets/Editor/ClientBuild.cs` `client/Assets/Game/BuildInfo/Logic/BuildOrder.cs` `client/Assets/Game/Net/Phone/` `client/ci/unity-tests.sh` `client/ci/sign_in.py` `client/Dotnet/Tests/RobotJobTests.cs`

**Stays out of:** the game's rules, pages and sounds (what the robot finds becomes tickets), `client.yml`, `phone.yml`, any new licence terms, any purchase

**Blocked by:** none

**Done when:**
1. One start by hand on main makes `game-linux`: the same scenes and code as the phone's test build, for 64-bit Linux, by the same licence scripts, guard and queue as `phone.yml`, searched for keys before the hand-over -> `RobotJobTests`, `tools/robot/test_robot.py`
2. `tools/robot/play.sh` starts PostgreSQL, our real server and the app on a plain machine without graphics or sound card, plays, and leaves a folder: a film with sound in true game time, a picture for each step, the log of the app, one line for each tap with time and page
3. The film does not depend on the machine: fixed steps of game time, and a flash with a beep in the film proves that sound and picture stay together -> `test_robot.py`
4. It plays by a script of steps, or step by step for an agent who sees only pictures. Each tap, hold and swipe goes through Unity's input, never past it
5. The hooks are in this build alone, never in the phone's test build or the shops' -> `RobotBuildTests`
6. A page where nothing leads on or back for 10 s of game time turns the run red, with its picture and its name. Cut words, and buttons outside the screen or under another thing, are told where the kit knows them -> `DeadEndTests`
7. The first script goes from a fresh install over the age question, the first fight with its three lessons, story, starter, free summon, team, 1-1, growing, 1-2 and 1-3 to Home, at 1080x1920, 900x1600, 1080x2400 and on a tablet

**Must-hold:** 1, 2, 4

**Notes:** The founder played the third test files on 1 January 2027: stuck in the tutorial, the sound horrible, the Arts swipe bad, things out of step. Nobody of us had seen it, because we judged still pictures, code and films of our own painter. Two parts: first the workflow and the build, which can go into main alone, because nothing of the rest can be tried before a run on main has made the first `game-linux`. Then the robot.
What a film of this kind can never show is written in `tools/robot/README.md`: real speed, the heat and the touch of a phone, and what waits for a real clock.
