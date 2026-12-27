# The judges of pictures, and their exam

Finds bad hands, eyes and limbs before a person sees the picture (`docs/ART_NORTH_STAR.md`, step 5), and tests how well it finds them.

## Where it stands

**Not passed. No word of a judge counts for hands, eyes or limbs yet: the person is the only judge of them.** Only the two script checks below stand on their own.

### Exam 1, 27 December 2026: NOT passed

18 fresh judges, seed 914032. Everything is in `exams/1`; `run.sh score --kept exams/1` counts it again.

| Kind of fault | Found | Planted | False alarms |
|---|---|---|---|
| Gaze (told apart: NOT passed) | 4 | 6 | 1 |
| Colour of the eyes (by script) | 4 | 4 | 0 |
| A finger more or less | 7 | 7 | 0 |
| Hand too large | 4 | 4 | 0 |
| Knee painted away | 2 | 3 | 0 |
| Part on the other side | 3 | 3 | 0 |
| Forearm too long | 0 | 3 | 1 |
| **All** | **24** | **30** | **2 of 32** |
| Refused by the person (`key_u04b`, `key_u04c`: hands too large, R86) | 2 | 2 | |

The four `showcase_super` and `showcase_true_3`, asked along and not counted, all got a "no" too.

Weak in exam 1, and it makes the result look better than it is: four hands and two forearms were enlarged after we had compared them with the rules. The limits for the rims of the faults were set after measuring them.

### What was changed after it, and what was not

- **Forearm.** Forearm against upper arm does not measure it: two observers of the same sound arm were 11 of 100 apart on average, 23 at most, because the elbow under cloth is guessed. The whole arm was 3 apart on average, 10 at most (nine arms). So now the whole arm is read, enlarged, by two observers, against the arm of the mannequin; over 12 of 100 is a no. A forearm must be more than a quarter too long to be found.
- **Gaze.** `f01` was hardly moved: 11 to 16 of 100, and sound eyes read up to 11. `f02` and the false alarm came from the limits and from the word for where the eye looks; that word no longer decides. The new limit (16, or 35 for a face turned far away) comes from 16 sound faces of which none is asked about its eyes in exam 2. On the readings of exam 1 it would have found 5 of 6 without a false alarm. That is hindsight and proves nothing.
- **The iris by script** was tried twice, by its shape and by its colour. Both were up to 14 of 100 off, observers repeat within about 2. So the observers still read it.
- **Knee.** `f22` was a weak fault: folds run into the greave as if painted so, and a person would hardly see it. It still counts as missed. Question and rule stay, because a real knee under cloth is shown by nothing but folds.

### Exam 2: not held yet

30 new faults, 32 sound pictures. Questions, rules and limits were committed first (`cff7d244`), the arms were marked next, and only then the first fault was planted. Each was sized by looking at it, enlarged and at the size of the whole figure. None was compared with the rule for its size.

Known before it is held: the script finds three sound faces with two eye colours (`key_b2_giant`, `key_b3`, `key_b4b`). Their irises are eight pixels wide and really differ, one greener, one bluer. These are three false alarms of the six allowed. We left them in. For the same reason the three planted colours in these faces (`g08` to `g10`) prove nothing: the script says no with or without them.

Passed is: 28 of 30 found, both refused ones for the right reason, at most 6 false alarms in 32. Even 30 of 30 only shows that more than 88 of 100 are found. **If gaze or forearms fail again, we stop there: the person and the mannequin guard them, and this page says so.**

## Commands

```
tools/art/judge/run.sh parts <picture> --out <folder> [--boxes boxes.json]       eyes, hands, legs enlarged beside showcase_arts_2
tools/art/judge/run.sh hue <picture> [--card 118] [--boxes boxes.json]           hue of the two eyes, against each other and the card
tools/art/judge/run.sh outside <before> <after> --box X Y WIDE HIGH | --mask m.png     what a repair changed outside its spot
tools/art/judge/run.sh plant --out <folder> [--only g01 g12]                     the planted faults, each beside its sound twin
tools/art/judge/run.sh prove                                                     plants all again, compares with planted.json
tools/art/judge/run.sh exam --out <folder> --key <file elsewhere> --seed <n>     a new shuffled exam
tools/art/judge/run.sh score --key <file> --answers <folder> [--rows]            what came out
tools/art/judge/run.sh score --key <file> --answers <folder> --keep exams/<n>    the same, and keeps the exam in small form
tools/art/judge/run.sh score --kept exams/<n>                                    scores a kept exam again, by its own rules
tools/art/judge/run.sh --test                                                    the tests
```

`<picture>` is a file, or the name of a picture of ours (`key_b`). They are in Git LFS: `git lfs pull --include 'art-src/units/u01/still/*/level-0-1/generated.png'`. `hue` and `outside` end with 1 for a "no", every command with 2 when something is missing.

**Boxes** of a new picture are written by hand, x and y from the top left, in pixels. `parts.json` holds those of our pictures:

```
{"eyes": {"left": {"box": [x, y, wide, high], "iris": [x, y, radius_x, radius_y]}, "right": {...}},
 "hand": {"left": [x, y, wide, high]}, "leg": {"right": [x, y, wide, high]},
 "arm": {"left": [[shoulder x, y], [elbow x, y], [wrist x, y]]}}
```

The three joints of `arm` are those of the **mannequin** the picture was painted over, not of the picture.

Left and right are always those of the picture.

## Holding an exam

1. `exam`, with the key in a place no observer is shown.
2. A **fresh** `judge` for each folder `observer-..`: its message is `words.txt`, word for word, and nothing else. Two at a time at most.
3. Each reply goes, as it came, into `<answers>/observer-01.txt` and so on. An observer that did not answer is asked again as a new one. An answer nobody likes is not.
4. `score --keep exams/<n>`. The table goes above, with the date, the model and the seed, also when it is bad.

**Fair, and checked by `test_the_exam_is_fair`:** questions (`questions.md`) and deciding rules (`rules.json`) are one file each and are not touched once the first observer has begun. The ten pictures the questions were written with, and all their relatives, never count; five of them are asked along, reported apart. So is the open hand of `key_u08`, which was painted with five fingers beside the thumb and is no planted fault. An arm goes to two observers. Nobody sees two pictures of one family, so never both twins, and no two eyes of one face. Names tell nothing. "Found" needs the right rule at the right part.

**After a failed exam** questions may be improved, but then the 30 faults are used up: new ones are planted, and both results stay written here. Hold it again after every change of model, words or cutting.

## The planted faults

`faults.json` holds how each is made: pieces of the same picture are moved, stretched, swollen or covered, and tinted (`artjudge/paint.py`). No copies are stored. All 30 were looked at enlarged beside their twins, by the one who planted them.

## What this cannot show

- **Planted is not painted.** A model that paints makes stranger faults than a script. Only two refused pictures count, both for the same reason, so the exam says little about real faults of other kinds.
- **An arm in the exam has no mannequin.** Our own marks in the untouched picture stand in for it. A painted arm strays further from its mannequin than a planted one from its twin, so real false alarms may be more. We also knew how the observers of exam 1 had read some of these arms when we marked them.
- Without a mannequin nothing here measures an arm.
- Three or four of a kind say little about that kind alone.
- The four eye colours are found by the script, not by an observer. The script needs the iris to be marked, and very dark, very pale or tiny eyes fool it: `key_b4`, pale eyes only ten pixels wide, comes out as a false "no".
- The sound pictures are sound by our eye. The person has not looked at each part.
- A wrist bent too far is asked, but no rule reads it yet.
- Crossing legs, a sole towards us, an idle open hand are asked and listed for each figure, but count for neither side: they are rules for showcase pictures, and the exam uses key art.
