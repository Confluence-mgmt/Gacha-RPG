# The judges of pictures, and their exam

Finds bad hands, eyes and limbs before a person sees the picture (`docs/ART_NORTH_STAR.md`, step 5), and tests how well it finds them.

## Where it stands

**The exam is not passed. It was held twice, on 27 December 2026. There is no third one.**

- **A "no" of the judges refuses a picture, for every kind of fault. A "fine" of theirs never releases one.** Only the person's yes does.
- **What ends in "look" or "unclear" always goes to the person.** Only known words and finite numbers count; anything else an observer writes is "unclear".
- **Gaze:** a "no" of the judges refuses here too (1 false alarm in 20 sound pairs of eyes, 10 in each exam). Only the person can say "fine" to gaze.
- **Size of hands, length of forearms:** the measure is the numbers of the mannequin (T-171) and the person. In exam 2 the judges missed one of four in each, in exam 1 all three forearms.
- **Fingers, part on the other side:** all found in both exams. A useful sieve, still no release.
- **Knee:** 5 of 6 found, but the three of exam 2 prove little: a hard step across the shin gave them away.
- **Eye colour:** 8 of 8 found by the script, but three of them prove nothing: `g08` to `g10` lie in faces where it says "no" without a fault too.
- **These numbers are small:** three to seven faults of a kind in one exam. All found among so few says little about the next one.

| Kind of fault | Exam 1: found | False alarms, of the sound ones asked | Exam 2: found | False alarms, of the sound ones asked |
|---|---|---|---|---|
| Gaze (told apart, not passed) | 4 of 6 | 1 of 10 | 3 of 6 | 0 of 10 |
| Colour of the eyes (by script) | 4 of 4 | 0 of 10 | 4 of 4, three prove nothing | 3 of 10 |
| A finger more or less | 7 of 7 | 0 of 9 | 6 of 6 | 0 of 6 |
| Hand too large | 4 of 4 | 0 of 9 | 3 of 4 | 1 of 6 |
| Knee painted away | 2 of 3 | 0 of 4 | 3 of 3, prove little | 0 of 4 |
| Part on the other side | 3 of 3 | 0 of 9 | 3 of 3 | 0 of 6 |
| Forearm too long | 0 of 3 | 1 of 9 | 3 of 4 | 0 of 6 |
| **All** (needed: 28 of 30, at most 6 of 32) | **24 of 30** | **2 of 32** | **25 of 30** | **4 of 32** |
| Refused by the person (`key_u04b`, `key_u04c`: hands too large, R86) | 2 of 2 | | 2 of 2 | |
| Fresh agents of the kind `judge`, 27 December 2026; seed | 18, 914032 | | 30, 270926 | |
| **Result** | **not passed** | | **not passed** | |

Everything is in `exams/1` and `exams/2`: faults, questions, rules, key, answers. `run.sh score --kept exams/2` counts it again, by the rules of that exam. A test holds a fingerprint of both folders.

**How they were asked.** Each judge got one message and nothing else. In exam 2: "Open the file .../words.txt and do exactly what it says". In exam 1 it went on: "It is your whole task. Open nothing but that file and the pictures it names. Your final answer is only the JSON object it asks for." In exam 2 all were started within about half a minute, not two at a time. Seat 10 was replaced (below).

### Each miss and its cause

| Fault | What happened |
|---|---|
| `f01` gaze | Moved too little, 11 to 16 of 100. Sound eyes read up to 11 |
| `f02` gaze | Read 24 and 48 of 100. The limit was 25 then |
| `f22` knee | Folds running into the greave were taken for a knee. A weak fault: a person would hardly see it. It counts as missed |
| `f28` to `f30` forearm | The rule was wrong. It set forearm against upper arm and allowed up to 1.0; the longest of them read .93. A closer limit was no way out, because the elbow under cloth is guessed: two readings of one sound arm lay up to 23 of 100 apart |
| `g01` gaze | Read 59 and 75 of 100. The sound twin reads 59 and 47, so the iris had moved by 28 and still came out just under the limit of 16 |
| `g04` gaze | Read 60 and 82. The face counts as turned away, and there the limit is 35 |
| `g06` gaze | Read 54 and 69, also a turned face. The sound twin reads 54 and 35 |
| `g20` hand size | A fist round a handle. From wrist to furthest point it is short, so even enlarged 1.9 times it reads 1.04 of the face; the limit is 1.2. The measure does not fit fists |
| `g27` forearm | Read 1.07 of the measure. The observers read the sound twin as .93, so the first 7 of 100 only made up for the difference between their reading and our marks |

**Why gaze fails:** the rule compares where the iris sits in one eye and in the other. In sound faces seen from the side that is already up to 28 apart, so an iris that wanders the other way ends up looking normal. A narrower limit would refuse sound faces.

**The false alarms.** Exam 1: the gaze of `key_u02`, a turned face, and one forearm. Exam 2: the script called the tiny eyes of `key_b2_giant`, `key_b3` and `key_b4b` two-coloured, and the raised gloved hand of `key_u14` reads 1.20 of the face, a hair over the limit. `g17`, a found one, reads 1.21, as close.

### Weak points of the two exams

- Exam 1: four hands and two forearms were enlarged after comparing them with the rules, so its result looks better than it is. The limits for the rims of the faults were set after measuring them.
- Exam 2: the three alarms of the script were known before it was held. In those three faces the script says "no" with or without a fault, so `g08` to `g10` prove nothing.
- Exam 2: the knees `g21` to `g23` have a hard step across the shin that anybody can see, so an observer may have noticed our seam and not the missing knee. Knee 3 of 3 proves little. `g12` has a smudge where the finger was.
- Exam 2: the first judge for seat 10 refused to open the text file and saw no picture. A fresh one took the seat; its message had one more sentence: "You may open this text file; it names the pictures." No judge opened anything outside its folder (checked by script).
- `showcase_true_3`, not counted, got a "no" in exam 1 and a "fine" in exam 2, where only its whole figure was asked and not its two-coloured eyes. The four `showcase_super` got a "no" both times.

### What was changed

- **After exam 1**, before any fault of exam 2 was planted (`cff7d244`): the whole arm, enlarged, by two observers, against the mannequin; new limits for the gaze, from sound faces exam 2 does not ask about. Measuring the iris by script was tried twice and was up to 14 of 100 off, observers repeat within about 2.
- **After exam 2**, one thing: an iris **under 12 pixels** wide or high is now "look": the person decides, not "no" and not "fine". Of 21 marked faces whose eyes have one colour, four of the nine with irises up to 10 pixels got a false "no", none of the twelve from 12 pixels on. This releases nothing, but it finds less too: the four planted colours of exam 2 would also be "look" today. Exam 2 stays scored by the old rule. No other limit was touched.
- **After the review** of both: words and numbers of an observer are read strictly, and fewer than four fingers with something said to be in front is "unclear", no longer "fine". Not one answer of the two exams comes out differently.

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
tools/art/judge/run.sh score --kept exams/<n>                                    scores a kept exam again, by its own rules, from any folder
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

Only if judges, words or rules are ever made new. The 30 faults of `faults.json` are used up, so `exam` refuses until new ones are planted.

1. `exam`, with the key in a place no observer is shown.
2. A **fresh** `judge` for each folder `observer-..`: its message is "Open the file .../words.txt and do exactly what it says", and nothing else.
3. Each reply goes, as it came, into `<answers>/observer-01.txt` and so on. An observer that did not answer is asked again as a new one. An answer nobody likes is not. A path into the folder of another observer and a name that comes twice are refused. **Two bare names that were swapped (`1.png` for `2.png`) cannot be seen.**
4. `score --keep exams/<n>`. The table goes above, with the date, the kind of agent and the seed, also when it is bad.

**Fair, and checked by `test_the_exam_is_fair`:** questions (`questions.md`) and deciding rules (`rules.json`) are one file each and are not touched once the first observer has begun. The ten pictures the questions were written with, and all their relatives, never count; five of them are asked along, reported apart. So is the open hand of `key_u08`, which was painted with five fingers beside the thumb and is no planted fault. An arm goes to two observers. Nobody sees two pictures of one family, so never both twins, and no two eyes of one face. Names tell nothing. "Found" needs the right rule at the right part.

**After an exam** the 30 faults are used up. Other questions, rules, judges or cuttings need new faults and a new exam before their word counts for more than it does now, and every result stays written here.

## The planted faults

`faults.json` holds how each is made: pieces of the same picture are moved, stretched, swollen or covered, and tinted (`artjudge/paint.py`). No copies are stored. All 30 were looked at enlarged beside their twins, by the one who planted them.

## What this cannot show

- **Planted is not painted.** A model that paints makes stranger faults than a script. Only two refused pictures count, both for the same reason, so the exam says little about real faults of other kinds.
- **An arm in the exam has no mannequin.** Our own marks in the untouched picture stand in for it. A painted arm strays further from its mannequin than a planted one from its twin, so real false alarms may be more. We also knew how the observers of exam 1 had read some of these arms when we marked them.
- Without a mannequin nothing here measures an arm.
- Three or four of a kind say little about that kind alone.
- The four eye colours are found by the script, not by an observer. The script needs the iris to be marked. Very dark or very pale eyes can fool it.
- The sound pictures are sound by our eye. The person has not looked at each part.
- A wrist bent too far is asked, but no rule reads it yet.
- Crossing legs, a sole towards us, an idle open hand are asked and listed for each figure, but count for neither side: they are rules for showcase pictures, and the exam uses key art.
