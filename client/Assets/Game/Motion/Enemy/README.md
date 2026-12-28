# The enemy takes part

Whoever has an `enemy_parts.json` stands, winds up, strikes, reels, sinks to his knee and goes down in his own drawings. Whoever has none stays a plain shape.
`Logic/Enemy/EnemyShow` says how he stands in each picture, this folder only draws it. The numbers are those of film 7 (`tools/motion/play.py`: `giant_state`, `draw_giant`): change both.

## Give an enemy his drawings (T-033)

`tools/art/post/run.sh motion <hero> --parts ...` writes a folder `enemy`: `enemy_parts.json` and `motion_enemy_*.png`. Put them into `Assets/Art/Units/<any>/Resources/Motion/<id>/`.
No list names them. `<id>` is the row of `config/enemies.json`, or the row without its last word: `en_fire_giant` serves `en_fire_giant_advanced`, `en_bell_warden` serves `_l15` and `_l35`.

- **The import is still missing.** `UnitFolder.IsAtlas` and `UnitTextures` know `atlas_*` and `motion_drawings_*`. `motion_enemy_*` needs the same row (ASTC 6x6, bilinear, no mipmaps, **no power of two**): otherwise Unity
  scales the picture, the size no longer fits the list, and he stays a plain shape with a message in the log.
- **`Body` is still that of a stand-in**: 364 high and 537 wide, the giant's drawing is about 733 and 744. Numbers, light and bars aim at the middle of 364, so at his hips.
- He looks to the right in his drawings. A hero looks to the left.

## Which drawing

| Rank | What | From |
|---|---|---|
| 1 | On his knee: beaten (he slumps and fades) or broken | `Unit.Alive`, `Break.IsBroken` |
| 2 | Fist up, the warning, from the last orb to the great blow and on until its hit. No blow takes it away | `Break.Orbs`, `ActionSlot.BossAttack` |
| 3 | On his knee: stunned | `Figure.IsHelpless` |
| 4 | His own blow: fist up, down 1.5 ticks before the hit, held 13 ticks, also when it beats the party | `Unit.Action` |
| 5 | What others do to him: the strongest of knee, sinking, reeling, struck | the lines `enemy` of the sheets |

- **Never from one held drawing to another**: `EnemyDrawings.Next` puts `struck` or `sink` between, each at least in one picture. `windup` is what lies before `punch`, as in the film.
- **Once struck he takes it to its end**, although whoever struck him walks home long before (his knee in `super_arts` comes .8 s after the last blow). Cut off before the last hit: over in .2 s.
- **Without a sheet** (nine of ten heroes today) a blow that is at least 40% of its ability has him reel for .6 s and lean. A plain attack only throws him.
- **Leaning** is the widest of all lines, never their sum. The throw of a blow comes on top, and so does `Figure.AsideX` of Impact.
- **Hit-stop** holds how he takes a blow (`Clock.Time - Figure.Late`), never what he does himself: else his fist came after the damage.
- **On the glass**: he stands up to 160 units lower than his row when his tallest drawing would lose its head at the top. At an edge he winds up aside, so that the raised fist is seen and the
  one that comes down too. From there he strikes, and only afterwards he goes back: his blow never leads him away from whom he strikes.
- **`Figure.Drawn`** is that way aside, up to 370 units. So `Fight.PlaceSeen` is where he stands, and numbers, light and rim go along. His lunge, leaning and jolts are not in it: light that follows each jolt moves over
  the places of the last gate, and that refuses it six times as often.

## Dark at a blow

**Struck by whoever plays a score sheet he is made dark by Impact** (`StruckShow`, T-161), with the rim. Here only the blows of heroes without a sheet do it (nine of ten today), and it ends at once when one with a sheet
strikes him: both together would be 71% in place of .46. `EnemyShot.Dark` is on the body already. It asks the last gate as `LightSheet.Enemies`; when that says no he stays as he was. Many quick blows are one dark. "Fewer
flashes": none. "Less shaking": no throw, no trembling, he still leans and shows his drawings.

Measured in 40 s with four heroes who tap Arts without a pause, the worst there is: the gate held the light on a target back in 10 pictures (4 without him), it never went away entirely, and the dark behind an Arts stood still in 37.
His outline over the field of `BattleStage` (R91, without effects): at worst 75% by 10 in CIE Lab and 66% by 5 in lightness, while dark 88% and 70%.

```csharp
var enemies = frame.GetComponent<MotionScreen>().Enemies;    // after BattleScreen.WhenReady
if (enemies?.Of(i) is { } shot) { }                          // null: no drawings. Ask anew in each picture. His soles: Fight.Place, X to the right and Lower further down
```

`dotnet test client/Dotnet/Tests --filter FullyQualifiedName~EnemyTests`
