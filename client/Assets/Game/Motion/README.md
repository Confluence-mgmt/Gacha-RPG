# Motion: the score sheet of an ability, on the clock of the fight

Reads the `motion.json` of a unit and says in each picture which second of which sheet is to be seen, and which of its lines. It draws nothing and
changes nothing in the fight. The format: `docs/MOTION.md`, "The data of an ability". Only the packer (`tools/art/post`) changes it.

## Use it

```csharp
var u01 = MotionSheets.Read(json, "u01");                    // once, before the fight. FormatException says in words what is wrong, and where
var show = new MotionShow(fight, config, id => id == "u01" ? u01 : null, Debug.LogWarning);   // config: the one the fight was made from. null: a unit without sheets

// In each picture, after fight.Pass. Of and Leaving take the place in fight.Figures.
var play = show.Of(i);                                       // null: no sheet, it stands or walks as Figure.Pose says
if (play != null)
{
    var seconds = play.SecondsAt(fight.Figures[i].Late);     // the body, held back by a hit-stop
    var at = play.Sheet.BodyAt(seconds);                     // Body[at] counts, and he comes from Body[at - 1]
    var pictures = play.Sheet.Body[at].Drawing?.Of(play.Sheet.WeaponAt(seconds));     // null: he is not to be seen
    foreach (var line in play.Sheet.Effects)
        if (play.Shows(line, out var age)) Paint(line, age, play.TargetOf(line), play.Strength);
}
var old = show.Leaving(i);                                   // the same for what still flies of the action before: Strength falls to 0 in .2 s

show.Stop();                                                 // when the screen goes
```

| Question | Answer |
|---|---|
| Is this line to be seen? | `play.Shows(line, out age)`, for effects, enemy, lean, camera, dark and flood alike. Never look at `At` yourself: a line that waits for a hit comes with it, already as old as it should be, and never after a miss, nor without the gift it shows |
| Who is "enemy"? | `play.TargetOf(line)`, a place in `fight.Figures`. When several are struck: `play.Struck(line.Hit, i)` for each |
| Something sinks back longer than the file says? | `play.Shows(line, out age, longer: .45f)` |
| Two actions at once? | At most: one that is played and one that burns out. The body belongs to `Of` alone |
| Keep a `SheetPlay`? | No. It is used again for the next action. Lines, sheets and drawings may be kept |
| Garbage? | Reading makes some, once. Asking makes none, nor does following the fight |

## How the time runs

- **The start and each hit lie on their tick of the sim**, and all between two of them is stretched evenly. The moment is that of `fight.Ticked`, so the blow is
  seen with its number, its shake and its sound. After the last hit a second is a second (at 2x half of one).
- **Up to the last hit the sim alone says how far the sheet is.** When no tick comes (pause, call, cut-in, the way to the next battle, a server that is late), it stands, just before the
  next blow at most. Afterwards nothing is left that might not happen, so the tail runs on with `fight.Clock.Time`, also when the fight is over.
- **Skipped ticks and a fight that is joined in its middle** come out right, because everything is reckoned from the state and the events of the sim. When it is joined, nobody knows what
  earlier hits did: their lines stay away.
- **Cut off** (stunned, fallen, another action, the end of the fight): the body goes at once, what had begun burns out, nothing new comes.
- **The tail gives way** to a new action, a stun or a fall at once, to walking, to being struck and to the victory from `tail` on. `ko` and `victory` stay in their last drawing.
- **Whoever fights at arm's length walks home as soon as the sim is done** (`play.IsFinished`), and that is before `tail`: the feet already move while the sheet still
  shows the held blow. Whoever draws the body keeps its place until `tail` and then lets it catch up.
- **On the way to the next battle** a sheet with blows still to come stands for up to three seconds, because the sim strikes the next enemy with them.
- **A miss** and a hit on somebody immune have no lines, as in `Impact`. The body swings all the same.
- **Struck and fallen (`hit`, `ko`) begin with the drawing after `start`** when it comes within one tick: the line at `start` is still the stance before the blow, and a hit-stop
  would hold him in it. So he shows `hurt` in the very picture of the blow. Each blow begins it anew, but not within 7.5 ticks of the last one.
- **`gives`** shows only when the ability brought somebody something, in the tick of its last hit or, without hits, at the second `gives` of the action, which lies on the tick of the sim
  as a single hit would. A burn that was resisted, a heal for somebody who was whole, a gift to a full gauge: not seen.

### How it knows that something was given

The sim has no word for it, so `Gifts.cs` compares the events and the state of that tick with the effects of the ability, by kind and by who gets them. An older heal of the same hero that
pays in that tick is no gift, nor is an ailment that ends by itself. If two heroes cleanse the same one in the same tick, both show it. **Refused in words, and then the ability has no sheet**,
only when a line says `gives` and the ability

| Brings | Why |
|---|---|
| nothing besides damage, or only what it costs | there is nothing to show |
| something before the last hit (R92) | until T-156 is merged that is so for every ability with several hits |
| a shorter cooldown; break damage beside that of the hit; gauge for the weakest; gauge or a heal each second without an end; a heal or gauge at once that comes only sometimes; two heals at once, one of them for the weakest | no event, or one that looks the same comes from elsewhere |

No ability of the config is among the last row today.

## Against the config

`sheets.FaultsAgainst(config)` compares each ability with the config, as the sim gets it: another ability (`for`), another number of hits, a `gives` that nobody could tell, or a sheet that would run faster than 1.6 or slower than .6 times. Empty: all
of it fits. In a fight `MotionShow` asks the very same, `say` hears it, and only that action has no sheet.
**Until T-156 is merged the shipped config has one hit for each ability**, so `skill`, `arts`, `true_arts` and `super_arts` of u01 have no sheet in a real fight yet. The tests here bring a config of their own.

## Tests

`dotnet test client/Dotnet/Tests --filter FullyQualifiedName~Game.Motion`. `Tests/Sheets~/u01.json` is a copy of the file that T-158 wrote; `broken.json` beside it holds what the
reader must refuse. The packer of T-158 reads the same list and never writes any of it. Unity passes over the folder.
