# Play the whole game on your Windows computer

For the person who tries it. No programming, no account, nothing that costs. About 20 minutes the first time, one minute after that.

You need two things, and both have to be from the same day:

- **game-for-windows**: the game server. It keeps your player, your heroes and everything you win. It runs only on your computer.
- **game-apk**: the game itself, for BlueStacks or an Android phone.

## 1. Get both

1. Open the page of the project on GitHub and sign in. Click **Actions**.
2. On the left click **playtest**, then the newest line that has a green tick **and** the words branch **main**. Other lines are only trials of ours and have no file for you. At the bottom, under **Artifacts**, click **game-for-windows**. A zip file arrives.
3. On the left click **phone**, then the newest line with a green tick and branch **main**, and at the bottom **game-apk**.

They are there for 7 days. After that somebody has to make new ones.

## 2. Start the server

1. Right click on **game-for-windows.zip**, then **Extract all**. Do not open the files inside the zip itself.
2. In the new folder double click **Start**.
3. Windows may say that it protected your PC, or that the publisher is not known. That is right for a program that is in no store. Click **More info**, then **Run anyway**, or **Run**. Do it only for files from our own GitHub page.
4. Windows may ask whether the program may use the network. **Only BlueStacks:** the answer does not matter, close it. **A phone in your house too:** allow it for PRIVATE networks. Never for public ones.
5. Wait for **READY**. The first time takes a minute. Leave this window open while you play.

## 3. Start the game

1. Install **game.apk** in BlueStacks: `tools/phone/README.md` has every click. In short: an instance with Android 13 and ARM 64-bit, then **Install APK**.
2. Open the game. It finds the server by itself.
3. It asks for a month and a year of birth. Then the first fight begins. Your progress is kept from there on.

**On a phone** it cannot find the server by itself. Tap **Server address** and type the number that the window shows for a phone. The phone has to be in the same Wi-Fi as the computer.

**A newer app means a new player.** Android takes each test version for another maker's, so the old app has to be deleted first, and the key to your player goes with it. The server keeps the old player, but no app can open it any more.
Double click **Gifts** after the first start, and the new player has everything at once. A newer game-for-windows alone changes nothing: your player stays.

## 4. The other files

| Double click | What happens |
|---|---|
| **Gifts** | The newest player gets crystals, gold, energy, materials, Waking Embers and all heroes that this version has. In the game open **Gifts** (the mail) and take them. It also gets the player rank that opens everything: Arena, guild, raids and the rest are open at once. Only the story is still yours to play. As often as you like |
| **Stop** | Ends the server. Closing its window does the same. Everything is saved, and tomorrow **Start** goes on from there |
| **Start over** | A new game with a new player. It asks first. The old one is not deleted, see 6 |

Buying with real money is closed: the page with crystals says that nothing can be bought. Use **Gifts**.

## 5. When it does not work

| What you see | What to do |
|---|---|
| The game says **No connection** | Is the window with READY open? If yes: tap **Server address** in the game. First try **BlueStacks on this computer** (10.0.2.2). Then type the other numbers that the window shows, one after the other. The game keeps the one that works |
| The window shows a number with `:28212` or the like at its end | Another program has the usual door. Type all of it into the game, with the `:28212` |
| The game says that **the game and the server are of different versions** | Get both files again, from the same day, and install the new game |
| The window says that a part of Windows is missing | Open https://aka.ms/vs/17/release/vc_redist.x64.exe, which is from Microsoft, install it, and double click **Start** again. Most computers with games have it already |
| "Your saved game is from a newer version" | You started an older zip. Take the newest one. Nothing was changed |
| "The database has ended by itself" | Double click **Start** again. What you had won is saved |
| "The folder postgres is missing", or a black window that goes away at once | You opened the file inside the zip. **Extract all** first |
| The phone finds nothing, BlueStacks does | The Windows firewall. Start menu, "Allow an app through Windows Firewall", and tick **Private** for Game.Playtest |
| Something else | Double click **Start** again. If that does not help, say what the window says, and send the file `server.log` (see 6) |

## 6. Where your game is kept

Press the Windows key and R, type `%LOCALAPPDATA%\GamePlaytest`, press Enter. A newer zip goes on with the same game, so you can delete the old folder of the zip.
After **Start over** the old games lie there as `world-until-...`. You can delete those. Do not delete anything else while the server runs.
To get rid of all of it: **Stop**, then delete the folder GamePlaytest and the folder of the zip. Nothing was installed.

`database-key.txt` is a password that this computer made for itself. Do not send it to anybody. The files `server.log` and `database.log` do not hold it.

---

# For whoever builds it

- **Start:** GitHub, Actions, playtest, Run workflow, branch main. It takes about five minutes and is not in Unity's queue. A pull request that touches `tools/playtest` only tries it and hands nothing over: nobody may get code that is not on main.
- **App and server of one commit:** start `phone` and `playtest` on the same commit of main. The server says its commit in every answer (`game-commit`), and the test version of the app says so in words when it is another one.
- **What it does:** `make.py` runs on Linux: `dotnet publish -r win-x64 --self-contained`, the parts of Postgres 16 that a server needs (makers' package, pinned with its hash), the licence of each package, and the search for keys
  of `tools/phone/check_app.py`. Then `try_on_windows.py` plays on a Windows machine: a new player, a won story fight, gifts, a pull, a second Start, the next day, a program ended by force, a computer switched off, a port that is
  taken, a new game. Only then it is handed over.
- **The parts:** `Game.Playtest` starts Postgres, then the real server (`ServerApp`), both as this user. Stop, Gifts and "Start over" reach it through a named pipe that only the same user can open: `Door.cs`. `Game.Playtest.Robot` is the player
  of the tests.
- **Who can reach it:** the server listens on 127.0.0.1 and on the private addresses of the computer (RFC 1918), never on 0.0.0.0, and hangs up on callers from elsewhere: `House.cs`. The database listens on 127.0.0.1 with a password made at the
  first start.
- **The gifts** are an order like one of the admin page (`AdminJob`), with its line in `admin_log`. Energy cannot lie in a mail, so it goes through `ChangeHandler` with the server's own `EnergyBook`. In the same change goes the rank, as XP through `IPlayerRanks` like that of a won fight, and what a rank alone does not open (a raid also wants a hero who is awake) is written down as open through `PlayerProgress`. The code is in `Game.Playtest` and not in the
  server: `HouseTests.TheRealServerHasNoneOfIt`, `TheRealServerGivesARankForWinsOnly`, `NobodyCanAskForGiftsOverTheNetwork`. There is no admin page here.
- **Microsoft's `vcruntime140.dll` and `msvcp140.dll`** are not in the zip. Postgres needs them, and whoever passes them on accepts the licence terms of Visual Studio, which is the person's decision. `Postgres.Need` looks for them and says where to get them.
- **Postgres on Windows** cannot look whether a caller is still there (`client_connection_check_interval`), so this server does without it: `Database.cs`.
- **A newer Postgres 16:** address and hash in `make.py`. Look whether it asks for other libraries (`objdump -p`) and into its licence file. Never 17 with an old world: its files are others.
- **The address 10.0.2.2** is the computer behind [Android's own emulator](https://developer.android.com/studio/run/emulator-networking). BlueStacks does not write down its own; [people reach their computer there](https://www.b4x.com/android/forum/tags/bluestacks/)
  in most reports and not in all. So the app offers another one, and the window shows all it could be. Nobody of us has tried it in BlueStacks yet.
