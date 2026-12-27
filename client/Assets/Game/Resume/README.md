# A closed app goes on with the same fight

A fight is its seed and its taps. The server gives the seed, this folder keeps the taps on the phone as they happen, and plays them again when the
player taps Go on. The way is that of replays in deterministic games and of the log of a database: only add, never change, a sum behind each block.

1. `FightKeeper` waits in the Battle scene until the fight is loaded. `OpenFights.Began` looks whether it is the server's (`QuestFight.Now`); the test fight is not kept.
2. `FightRecorder` hears each tick and hands taps, tick and hash to `TapWriter`. That one has a thread of its own, and only it touches the disk.
3. Go on in `Quests/OpenBattlePopUp` asks `OpenFights.GoOnAsync` (`QuestFight.GoOn`). `SavedFights` reads the file, `CatchUp` plays it beside the game, and the very
   fight that was played goes to the scene (`FightOrder`, standing). It begins in the pause.
4. The answer of the server takes the file away (`QuestFight.Over`), and so does the next fight of this player.

| What happens | What the player gets |
|---|---|
| The app was closed, also in a cut-in or between two battles | the fight at the same tick, with the same hash. A cut-in is not shown twice, the way to the next battle is |
| Closed when the party lay there already | the same defeat, and its result |
| Closed when it was won | the result (`Results/ResultKeeper`), or the last blow again when it was not kept yet |
| The file is cut in a block, changed, empty, of another fight, another player, another version of the app or another config | "This battle cannot go on", with Close and Give up. The server gives the energy back as always |
| The file is whole, and the sim comes to another hash at any mark | the same words |
| No file | the fight begins: its start was paid and the answer lost, or it was begun on another phone |
| The phone has no room | the fight goes on and the writer tries again each second. A failed write is cut off at once, so what is on the disk stays whole and a closed app goes on from there |
| The phone never had room for this fight, not even for its start | there is no file, so the fight begins anew |
| The file cannot be read now: the disk hung while he left the fight and the old writer still has it, or the system refuses | "Not ready yet", with Close and Try again |
| Nobody knows whether it was given up | the file stays |

## The file

`<app's folder>/taps/<player>-<token>.taps`, about 170 KB for ten minutes. It belongs to the account: `ResumeFeature` says so to `AccountPlaces`, and Boot takes the folder away with it.

- Blocks: length, content, sum (FNV-1a over this block and all before it). The first names the fight (`FightName`), and is written together with the mark of the start. Each other one is a mark: tick, hash, and the taps since the last mark.
- A mark comes at once with a tap and at the last blow, else every 3 ticks (`TapWriter.EveryTicks`). It reaches the system then, so it survives a killed app. An empty battery is another thing: `fsync`
  comes with each tap, with the pause of the app, and every 5 seconds beside that. Without taps the same ticks come out the same again, so little can be lost there.
- **A file that ends in the middle of a block is refused**, although a database would take what is before it. Whoever cuts a file would get an earlier moment that way.
  It needs a battery that dies in the few milliseconds of a write.
- Taps that wait while the clock is held are not in there: they have no tick yet. After Go on they are tapped again.

## Half a second

`FightRecorder.MostBehind`: when the disk is 15 ticks late, the fight is held (`Hold.Saving`) until it has caught up. A disk that answers within 200 ms at 2x is never seen. After two real seconds
(`LongestHoldMs`) the fight goes on all the same.
What the player sees then: the figures stand still, without a sign; a cut-in runs on. His taps wait and count afterwards.

Whoever plays a fight in a test much faster than a person has to let the writer come along: `Phone.Step` in the tests.

## How long it takes

`IsQuick`: the longest fight, 18,000 ticks, is 18,000 passes of the sim, each tick once, and no picture. That took 0.3 to 0.9 s here in a Debug build on a busy machine. The dearest fight that
the server knows (`Battles/README.md`) takes 120 to 160 ms on a fast machine and 330 ms on a slow one. A phone may be six times slower than that slow one before it takes 2 s. No real phone has measured it yet.

## What it does not hold

- Whoever deletes the file, or the app, begins the fight anew. So does whoever gives it up: the server gives the same seed again (`Battles/README.md`). A changed app can try at home anyway.
- An old whole copy of the file is accepted: whoever copies it away and puts it back later goes on from that earlier moment. Nothing on the phone alone can tell.
- `Continue` (spec 17.3): the file holds it, but nobody asks the server for it yet.
