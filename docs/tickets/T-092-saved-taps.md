## T-092 A closed app goes on with the same fight

**User:** When my phone dies in the middle of a fight, I go on where I was, and nobody gets the same fight twice by closing the app

**Lane:** parallel

**Read:** This file, `server/Game.Server/Battles/README.md` (what the app keeps, what the server counts), `client/Assets/Game/Results/README.md`, `client/Assets/Game/BattleView/README.md`, how the simulation takes taps

**Borrows:** How deterministic games keep a replay: the taps with their tick, added to a file as they happen

**Owns:** `client/Assets/Game/Resume/`

**Stays out of:** the server, the simulation, the look of the fight

**Blocked by:** T-078, T-023

**Done when:**
1. Every tap and each change of auto is on the phone before the fight goes on more than half a second, without a hitch: a frame of the fight writes nothing to the disk by itself → `ResumeTests.EveryTapIsKept`
2. "Go on" plays the saved taps at once without showing them, and the fight stands where it stood, hash for hash → `ResumeTests.StandsWhereItStood`, over many seeds and each moment of a fight, also in a cut-in and between two battles
3. The app closed just before a defeat brings the same defeat after "Go on" → `ResumeTests.NoSecondTry`, red before
4. A half written, broken or foreign file, another config or another version of the app: the player is told that this fight cannot go on, and may give it up. Never a fight that differs from what the server will count → `ResumeTests.BrokenFiles`
5. Catching up on the longest fight takes less than 2 seconds on a slow phone, measured in passes of the simulation → `ResumeTests.IsQuick`
6. The files of old fights go away → `ResumeTests.LeavesNothing`

**Must-hold:** 1, 2, 3, 4

**Notes:** Found in the review of T-078 part 2. The server's README always said that the app keeps the taps, but the app begins the same fight anew: honest players lose their progress, and everybody can try the same dice again before a defeat. A few lines in `BattleOverlay` and `Quests` hand over the taps and the saved ones: list them in the report. A fight together does not need this, the server runs it. Strict review (R11).
