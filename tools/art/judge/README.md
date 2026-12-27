# The judges of pictures, and their exam

Finds bad hands, eyes and limbs before a person sees the picture (`docs/ART_NORTH_STAR.md`, step 5), and tests how well it finds them.

## Where it stands

**The exam has not been held yet. Until it is passed, no word of a judge counts for hands, eyes or limbs: the person is the only judge of them.** Only the two script checks below stand on their own.

| Kind of fault | Found | Planted | False alarms | |
|---|---|---|---|---|
| Gaze (told apart) | - | 6 | - | not held |
| Colour of the eyes (by script) | - | 4 | - | not held |
| A finger more or less | - | 7 | - | not held |
| Hand too large | - | 4 | - | not held |
| Knee painted away | - | 3 | - | not held |
| Part on the other side | - | 3 | - | not held |
| Forearm too long | - | 3 | - | not held |
| Refused by the person (`key_u04b`, `key_u04c`: hands too large, R86) | - | 2 | | not held |

Passed is: 28 of 30 found, both refused ones for the right reason, at most 6 false alarms in 32 sound pictures. Even 30 of 30 only shows that more than 88 of 100 are found. If gaze or hands fail, that is written here, and the person stays the only judge of them.

## Commands

```
tools/art/judge/run.sh parts <picture> --out <folder> [--boxes boxes.json]       eyes, hands, legs enlarged beside showcase_arts_2
tools/art/judge/run.sh hue <picture> [--card 118] [--boxes boxes.json]           hue of the two eyes, against each other and the card
tools/art/judge/run.sh outside <before> <after> --box X Y WIDE HIGH | --mask m.png     what a repair changed outside its spot
tools/art/judge/run.sh plant --out <folder> [--only f01 f12]                     the planted faults, each beside its sound twin
tools/art/judge/run.sh prove                                                     plants all again, compares with planted.json
tools/art/judge/run.sh exam --out <folder> --key <file elsewhere> --seed <n>     a new shuffled exam
tools/art/judge/run.sh score --key <file> --answers <folder> [--rows]            what came out
tools/art/judge/run.sh --test                                                    the tests
```

`<picture>` is a file, or the name of a picture of ours (`key_b`). They are in Git LFS: `git lfs pull --include 'art-src/units/u01/still/*/level-0-1/generated.png'`. `hue` and `outside` end with 1 for a "no", every command with 2 when something is missing.

**Boxes** of a new picture are written by hand, x and y from the top left, in pixels. `parts.json` holds those of our pictures:

```
{"eyes": {"left": {"box": [x, y, wide, high], "iris": [x, y, radius_x, radius_y]}, "right": {...}},
 "hand": {"left": [x, y, wide, high]}, "leg": {"right": [x, y, wide, high]}}
```

Left and right are always those of the picture.

## Holding an exam

1. `exam`, with the key in a place no observer is shown.
2. A **fresh** `judge` for each folder `observer-..`: its message is `words.txt`, word for word, and nothing else. Two at a time at most.
3. Each reply goes, as it came, into `<answers>/observer-01.txt` and so on. An observer that did not answer is asked again as a new one. An answer nobody likes is not.
4. `score`. The table goes above, with the date, the model and the seed, also when it is bad.

**Fair, and checked by `test_the_exam_is_fair`:** questions (`questions.md`) and deciding rules (`rules.json`) are one file each and are not touched once the first observer has begun. The ten pictures the questions were written with, and all their relatives, never count; five of them are asked along, reported apart. Nobody sees two pictures of one family, so never both twins, and no two eyes of one face. Names tell nothing. "Found" needs the right rule at the right part.

**After a failed exam** questions may be improved, but then the 30 faults are used up: new ones are planted, and both results stay written here. Hold it again after every change of model, words or cutting.

## The planted faults

`faults.json` holds how each is made: pieces of the same picture are moved, stretched, swollen or covered, and tinted (`artjudge/paint.py`). No copies are stored. All 30 were looked at enlarged beside their twins, by the one who planted them.

## What this cannot show

- **Planted is not painted.** A model that paints makes stranger faults than a script. Only two refused pictures count, both for the same reason, so the exam says little about real faults of other kinds.
- Three or four of a kind say little about that kind alone.
- The four eye colours are found by the script, not by an observer. The script needs the iris to be marked, and very dark, very pale or tiny eyes fool it: `key_b4`, pale eyes only ten pixels wide, comes out as a false "no".
- The sound pictures are sound by our eye. The person has not looked at each part.
- A wrist bent too far is asked, but no rule reads it yet.
- Crossing legs, a sole towards us, an idle open hand are asked and listed for each figure, but count for neither side: they are rules for showcase pictures, and the exam uses key art.
