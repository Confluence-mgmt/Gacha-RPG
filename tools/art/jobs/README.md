# Art jobs: one painted picture, by the north star

**Bought are three things only:** a painted picture, as a job of the kind `paint`, by `docs/ART_NORTH_STAR.md`; and a sheet of pixel drawings or a shape of an element, as a job of the
kind `still`, by `docs/MOTION.md` ("Sheets" below, ruling R116); and the twenty items of T-261 ("Twenty painted items" below, ruling R123); and three looks of Veska to choose from ("Three looks" below, ruling R124); and six layers for the places of chapter 1 ("Six layers" below, ruling R125). Until both were bought also two paintings of Kaeda ("Two paintings of Kaeda" below, ruling R121, closed). Every other kind (`clip`, `pose`, `repair`, `pixels`, `joints`), and `still` for anything else, runs with `--pretend`
alone, until a ruling opens it in `north_star.json` (`own_way`).

A job file describes one picture or one action of one unit. The tool checks it, asks a seller (fal.ai or PixelLab) for one file,
and writes an `asset.json` beside it. Everything here is our own code: `artjobs/provider.py` speaks to both, written from their
official pages (named at the top of that file) with Python's standard library. Ruling R24: no third-party skill.
Poses and clips then go to `../post`, which reads them back into pixels or cuts them out, and packs them.

```
python3 tools/art/demo.py /tmp/pose-demo             see key poses work: three ways, from the still to the comparison. Free
tools/art/jobs/run.sh demo /tmp/art-demo             see it work: a drawn figure, a pretend provider, no key, no money
tools/art/jobs/run.sh check my-job.json              what a paid run would do and cost. Sends nothing
tools/art/jobs/run.sh run my-job.json --pretend      the whole way for free, into artifacts/art/pretend/
tools/art/jobs/run.sh run my-job.json --send         the paid run, into art-src/. Needs FAL_KEY or PIXELLAB_KEY
tools/art/jobs/run.sh --help                         the rest
```

## A painted picture

```json
{"kind": "paint", "unit": "u01", "step": "true_arts", "stage": "draft", "model": "blackforestlabs/flux-3.1/fast/edit-image", "resolution": "1K",
 "references": ["art-src/units/u01/still/showcase_arts_2/level-0-1/generated.png"]}
```

A job has no words, no name, no sum and no switch. Any other field is refused. `stage` is `draft`, `final` or `repair`; `references` are 1 to 3 pictures of the
hero, and for a final also one draft that passed. A repair has `picture` and `part` (`"hand_left"`) instead of `references`.

| Before anything is sent | Where it comes from |
|---|---|
| The tool, its lists, the rules of the judges and `docs/RULINGS.md` are exactly those of `main` | `git fetch`, then the fingerprint of every file. `origin` has to be our project at github.com, GitHub's API (`gh`) has to name the same commit, and the clone has to be whole, not shallow |
| **The yes** of the person to a sum, for this unit and step, not used up | `art-src/yes/`, read from `main` only |
| **The brief**, filled in | `art-src/units/<unit>/brief/<step>.json` |
| **The mannequin**, sound, and seen by the person | `art-src/units/<unit>/mannequin/<step>.json` |
| **The limits**: 2 ideas, 8 drafts, 4 finals, 1 repair, 1 dollar | The ledger, counted by unit and step |
| Every earlier picture of this step was judged. None is on its way, none has passed | `verdict.json` beside each |
| Every reference has passed, is of this hero, is no finished picture of this step and none that was ever refused. The mannequin neither | `verdict.json`, `refused.jsonl`, and the list in `north_star.json` |
| All of it is committed as it is here | `git` |

**An idea** is one brief on one mannequin. Whatever changes in either makes another one; case, spaces and signs do not. The same fault twice with one idea: back to the brief.
A final needs a draft of the same idea that no judge refused.

**Counted** is what this ledger, `main`, the other work folders of this machine, every commit this clone knows and the tool's own copy in the folder of git (`.git/art-jobs/`) know together. The tool
writes each line there first. A line of the ledger that neither the copy nor `main` knows, or one that is missing, stops every paid run. Two starts at once stand in line.
What is only missing, also after a work folder is gone, comes back with `run.sh restore <unit>`: lines, pictures, papers, verdicts.

**What came is looked at first:** PNG, about the size and the shape that were ordered. The limits are wide (`arrival` in `north_star.json`): all 145 pictures we bought fit well inside, and where no page of a seller says which side "2K" means, both readings are taken. Anything else is kept and paid, counts as a try, and can never pass, go along or be repaired (`wrong_file`).

**What this tool cannot see:**
- Purchases of another machine that are not on `main` yet. So: one machine at a time, and its ledger is pushed and merged soon.
- Somebody on this machine who changes `.git/art-jobs/` **and** the file, or takes away both before the first commit; who puts another program in the place of `git`, `gh` or Python; or who pays without this tool.
- **A crop: a refused picture cut by 2% or more may slip through.** "The same picture" means the same bytes or the same 16 x 16 signs of light and dark, also mirrored, smaller, grey or a little brighter. Cut at its rim it is soon a stranger:
  measured on 14 of ours, a cut of 1% was known in 27 of 28 tries, of 2% in 19, of 5% in 7. Turned or drawn over: not at all. It is a new picture then: it needs papers, observers and the person's answers of its own.
- Whether an observer really looked, or whether the person really said it. Both are committed word for word, so a review sees them.
- A meaning in free words of a brief that is on no list. The brief is read in the review.

**What the north star says and this tool does not check.** The orchestrator does:
- That the card (`art-src/units/<unit>/card.md`) is right. Read from it is one line, `Eye hue: 94`: a brief with another `eye_hue` is refused. Hair, skin, build, age and grip are seen by the person alone.
- That the person saw **all three** mannequins of a hero before the yes. Checked is only the one of this step.
- "Two small faults are a no": no rule counts small faults. The last question, about the whole picture, stands for it.
- Two of the checks by numbers: wrist and weapon stand in the mannequin's own list, not in ours.
- Step 7 (what is kept of each picture, and the ruling after it).

### What fits into one dollar

Before a request the most it can cost is taken aside: at 2K with four pictures along about .65 USD for nano, .46 for sunburst. Nano names its true cost in its answer (far less), and the rest is free again at once. Sunburst names none, so its .46 stay held until
the bill is read. **The order that works: nano first, then sunburst, then `run.sh settle`, then the next.** `settle` needs a key in `FAL_BILLING_KEY` that may read bills. Without it one dollar holds nano and one sunburst, then a third final waits for the bill. No hold is lowered
before a bill shows what a request really takes (`tokens_from` in `models.json`).

### The yes

`art-src/yes/<unit>-<step>-<day>.json`, written by the orchestrator after the person said it, never by this tool:

```json
{"schema": "yes.v1", "unit": "u01", "step": "true_arts", "shows": "figure", "usd": 1.0, "said_on": "2026-12-31",
 "words": "what the person said", "mannequins": ["<sha256 of each grey picture the person saw>"]}
```

`shows` is `figure` or `thing` (then `mannequins` is empty). More than one dollar for one picture never counts, whatever stands there. **Today there is none, so nothing can be bought.**

### The brief

Figure: `schema` (`brief.v1`), `unit`, `step`, `announces`, `who`, `action`, `feeling` (one word), `gaze` (one point), `eye_colour`, `eye_hue` (0 to 360, the one on the hero's card), `hands`
(`left` and `right` **of the picture**: each holds, grips or rests on something, or `"not drawn"`), `hands_look`, `legs` (`hip` or `thigh`; key art: `whole`), `camera` (`height`: `level`,
`a little below`, `a little above`; `tilt`: 0 to 15), `diagonal` (`weapon`, `hair`, `cloth`), `light` (`left`, `right`), `background`, `transformed` (Super Arts: the named changes; else `{}`), `told_apart`
(`pose`, `face`, `aura`, `field`), `one_side` (`{"plate": {"name": "the shoulder plate", "side": "right"}}`, by the picture). Steps: `arts`, `true_arts`, `super_arts`, `key_art`, `portrait`, `banner`.

The words that are sent are made from it (`run.sh check` shows them). Words for what comes at the lens, for falling and for crossed limbs are refused. No list knows every such
word: the brief is read by a person in the review, and the mannequin says the pose.

### The mannequin

Exactly this is read, whatever else is in the file. `tools/art/mannequin/run.sh draw` writes it (T-171): put its `.json`, `.png` and `.pose.json` here, the `.json` under the name of the step.

| In `mannequin/<step>.json` | Must be |
|---|---|
| `hero`, `step` | The unit of the job, and its step: `True Arts` or `true_arts` |
| `picture`, `pose` | `{"name", "sha256"}` of a file in the same folder, with that fingerprint. The picture is grey |
| `sound` | `true` |
| `checks` | A list of `{"check", "who", "value", "from", "to", "sound"}`. Each value lies in its own limits **and** in those of `north_star.json`, and all that are named there are present, on both sides |
| `arms`, left out when they cross, as in Super Arts | For `left` and `right` of the picture: shoulder, elbow, wrist, each `[x, y]` in the picture. With them the judges' rule for the arm counts; without, the person alone answers for each forearm |

Its picture has to be one the person saw (`mannequins` in the yes), and serves one unit and one step only.

### Seen, asked, decided

1. **Mark the parts** in a file, `boxes.json`, in pixels of the picture itself, sides **of the picture**:

   ```json
   {"boxes": {"eyes": {"left": {"box": [872, 332, 110, 82], "iris": [927, 373, 15, 14]}, "right": {"box": [993, 281, 110, 82], "iris": [1048, 322, 15, 14]}},
              "hand": {"left": [290, 640, 240, 240], "right": [1010, 1270, 270, 270]}, "arm": {"left": [260, 630, 500, 720], "right": [1180, 590, 500, 1000]},
              "leg": {}, "thing": {"plate": [1230, 600, 330, 360]}},
    "shows": {"legs": "thigh", "one_side": {"plate": {"name": "the shoulder plate", "side": "right"}}, "eye_hue": 94}}
   ```

   | | |
   |---|---|
   | A box | `[x, y, width, height]`. `iris`: `[middle x, middle y, half its width, half its height]`, only the coloured disc, no lid and no lash |
   | `hand`, `leg` | Each one that is drawn. `leg` from the hip or thigh down, only for `"legs": "whole"`; else `{}` |
   | `arm` | Shoulder to wrist, for each arm whose joints the mannequin did not name (`arms`), so also for every older picture. With joints: leave it out. **The joints are scaled to the size of the picture by the tool**, for a draft at 1K too: nobody works them out by hand |
   | `thing` | One box for each key of `one_side`, under that same key (here `plate`) |
   | `shows` | Only for a picture without a brief, from the hero's card. `legs` says what **this** picture shows, not what the new one will: a whole figure may go along to a showcase cut at the thigh, with every knee and foot answered |

2. **Make the sheets**: `run.sh sheets <asset.json> --boxes boxes.json --into <folder>`. It prints the hue it measured in the eyes **before anything is kept**. If that surprises you, the iris is marked beside
   its place: mark it again. Then one folder for each observer: `1.png` and `words.txt`, whose whole text is the message. It names one fresh judge for each, two for each `arm_`. (`../judge/run.sh parts` makes the same sheets without the words.)
   Each judge gets: "Open the file .../words.txt and do exactly what it says", and nothing else.
3. **Collect the answers** in `seen.json`: the `boxes` (and `shows`) from above, and `seen`, for each folder the object the judge gave for `1.png`, unchanged; for `arm_left` and `arm_right` a list of two.
   In `figure`, `things` answers by the names the words ask for, which are the keys of `one_side`: `{"plate": "right"}`.
4. **Try it**: `run.sh verdict <asset.json> --seen seen.json` writes nothing. It says what is missing or cannot be read, and the measured hue; not what follows from the answers, or somebody would ask until it fits.
   Then the same with `--keep`: written down, once. Each picture is judged once, whatever folder it lies in.
5. The rules of `tools/art/judge` work out what follows, anew each time. **A verdict is never written down**: a file that holds one is not read. A "no" refuses, for these bytes and for ever: every version in any commit and in the
   tool's copy counts. "Fine" releases nothing. What the rules cannot tell ("unclear", "look") becomes a question of its own. The colour the script finds in a picture from before the north star is only ever a "look": the person decides.
6. **Ask the person**: `run.sh ask <asset.json> --into <folder>` makes **one page**, `sheet.png`: the picture with the numbers in it, and each open point enlarged, with its number and one plain question. Show it with the lines the
   command prints. They answer in their own words; all numbers go in at once, `fine` or `no`:

   `run.sh answer <asset.json> --says "1 fine 2 fine 3 no" --words "what the person said" --on 2026-12-31`

   A number that is missing, twice or not on the page: nothing is taken. **Never fill one in, ask again.** The words, the day, the number and the fingerprint of the page are kept with each answer. Only with every one at fine has the picture **passed**.
   `sheet.json` beside the picture remembers which number was which question. After an answer it is of no use any more.
7. `run.sh review --verdict approved` does not count for a painted picture. `--verdict rejected` always counts, whatever was said before: refused, not repaired, not sent along. A final that had passed frees its step again, within the limits.

**Which picture may go along, to which step**

| | |
|---|---|
| A showcase, a key art (`showcase_arts...`, `showcase_true...`, `showcase_super...`, `key_...`) | To every step but its own: a finished picture is never painted again as a whole. So **`showcase_arts_2` may go to True Arts, Super Arts, key art, portrait and banner, not to Arts** |
| Her other pictures, such as a sheet | To every step |
| Then Arts of u01 needs | another picture of her that passed, a sheet or a passed True Arts |
| Each | was judged by the card of the brief (`eye_hue`, every part of `one_side`) and passed. **None of the older pictures has, today: the first one starts here with step 1** |

A picture that was refused, by a rule, the person, a review or on arrival, is written into `art-src/units/<unit>/refused.jsonl` with its look. Commit it; when two branches both wrote there, keep the lines of both.

**When a file is gone or damaged.** Each of these has a way out, and none turns a "no" around:

| What happened | What to do |
|---|---|
| Lines, papers or verdicts are missing, out of order, or stand between the marks of a conflict; an older verdict was checked out; two answers went apart | `run.sh restore <unit>`. Lines come back in their order, answers are joined, a no wins. The ledger as it was stays in `.git/art-jobs/before-restore/` |
| "was sent and has not come back" | `run.sh resume <job file>`, it costs nothing. The seller has lost it: `run.sh close <job file> --why "..."` |
| "only its note of Git LFS lies here" | `git lfs pull` |
| "was not laid there by this tool" | Somebody put a file into the folder of a picture on its way. Move it out, then `resume` |
| "the history of git cannot be read" | `git fsck`, or a fresh clone |

### The repair

One hand, one eye or one ornament that was the only "no" of a final. The spot is the box that was marked when the picture was judged, at most 8% of the picture. It is cut out with its surroundings, enlarged to 1024 pixels or
more, sent with a mask, scaled back and pasted by `mend.py`. Every pixel outside is the old one; `verdict` looks at that again. `painted-patch.png` is what the seller sent. Colour profile and transparency stay.

### A picture without a figure

`menu`, `effects` and `items` hold things: brief (`what`, `form`, `material`, `use`, `shape` such as `16:9`, `light`, `background`), limits and a yes, no mannequin. That a figure cannot pass as one is held four times: the unit
says it, not the job; the yes says `"shows": "thing"`; words for people are refused in the brief, and so are references that come from a picture of a figure; and an observer counts people, faces, hands and
eyes in what came (`{"thing": {"people": 0, "faces": 0, "hands": 0, "eyes": 0}}`). One is enough to refuse it and to close this step.

## Sheets: pixel drawings and shapes of an element (R116)

```json
{"kind": "still", "unit": "en_hound", "name": "moves_a", "model": "google/nano-banana-3/edit", "resolution": "2K", "shape": "1:1", "trial": "motion",
 "references": ["art-src/units/en_hound/still/guide/guide.png"],
 "prompt": "True pixel art ... UPPER LEFT: <shows>, <weapon>, <stands> ... No light and no effects ...",
 "drawings": [{"name": "wind_up", "shows": "what this quarter shows", "weapon": "where the weapon points", "stands": "where hips and feet are"}]}
```

| Held by the tool (`artjobs/sheets.py`, numbers in `north_star.json`, "sheets") | |
|---|---|
| **Who** | Bodies: `en_hound`, `en_shield`, `en_mage`, `en_knight` (T-241), `u02` (T-240), `u04`, `u05`, `u07`, `u08`, `u10`, `u14`, `u15` (T-260). Shapes: `effects`. Another unit: a change there, with a ruling |
| **Sum** | 4 dollars for the four enemies together. 1 dollar for `u02` and `effects` together. 4 dollars for the seven heroes of T-260 together, and of these at most .65 for each: no sheet of a hero begins once he has spent more than .54 (`each`, `sheet`). The hold of a nano sheet, about .65, has to fit in as well: with one dollar the last of them starts at .35 spent or less, a shape for .03 later |
| **Brief** | `drawings`, one entry for each on the picture: at most four of a body, one shape. Every text of it stands in the prompt word for word. A shape has only `name` and `shows` |
| **Tries** | Two for each drawing, by its name and by the words of `shows`, whatever the job is called. A request that was never taken is none |
| **One after the other** | Nothing of the same sum is on its way |
| **What goes along** | The unit's own pictures, none of them refused, finished (`key_...`, `showcase_...`, or any closed word in the name of the folder), cut out of a finished one or copied from another unit. That is told by the papers; only a number the ledger knows makes a picture a bought one. For a body also the picture under `measure`: Kaeda's still, for the finish (R75) |
| **A joined picture** (`artjobs/joined.py`) | Made by a script from both refused tries for one drawing (`docs/MOTION.md`, "Joining two tries"). It goes along when all of this holds: its own approval, for these very bytes; the script that is recorded lies in `art-src/` unchanged; its origins are exactly two pictures that the ledger knows, both refused today, their sheets with the same drawings, none of which has a try left; and the measure below. The approval says for each try which fault is gone: `--why "stand/level-0-1: the hands are closed now; stand_2/level-0-1: the helmet has its form again"`. The two tries themselves stay refused |
| **Closed** | Names and words of a step of the north star (`arts`, `true_arts`, key art, showcase, portrait, banner and what is like them). People in a shape |

**What the measure shows, and what not.** It shows only that something of both tries is in the picture. One of them saved anew, brighter, scaled or cropped is found. One of them with a small patch of the other is **not**: try 2 with 16 x 16 cells of try 1 gives 2.1%, 31.5% and .0%, and passes, also as a JPEG. That the faults are gone is held by the approval alone, so whoever approves lays the picture beside both tries.

Its cells of 8 are laid over those of both origins, each up to 4 cells aside, and a cell fits when no color differs by more than 40 of 255. Of the figure, each origin has to give at least 2% that the other has not, and at most 1% may come from neither. Measured with the knight, whose helmet is of the first try and all else of the second:

| | first alone | second alone | neither |
|---|---|---|---|
| The knight, joined | 4.9% | 30.5% | .1% |
| One of the two saved anew, 8% brighter, made smaller and large again, moved by whole cells, or cut off | at most .1% from the other one | | at most 1.0% |
| One of the two scaled by .3% or less | at most .5% from the other one | | at most 1.8% |
| Scaled by more, mirrored, or moved off the grid | | | 5% and more |

Counted is what came through this door: older stills of `u02` and the fire set are not in these sums. They are in the purse of all paid jobs.

**It cannot tell:** a painting that is asked for without any of those words, a finished picture that was saved again under a plain name with papers that do not say where it came from, a drawing with a new name and new words that is an old one, whether the parts a script took were the good ones, and whether the words of its approval are true, whether the approval came from somebody else than the maker, and whether somebody looked at the last sheet
enlarged before the next. All of these are seen in the review of the papers and the ledger, and all still cost out of the same small sum.

## Two paintings of Kaeda (T-263)

R116 keeps `still` closed for a step of the north star, and lets a reviewed change open it. R121 was the one opening: `showcase_true_4` and `showcase_super_10` of `u01`.
**Closed since 2 January 2027** (`closed` in `north_star.json`): both are bought, and the tool refuses every further try, whatever is left of sum and tries. Another painting needs a ruling of its own. What it held while it was open:

| Held by the tool (`artjobs/showcases.py`, numbers in `north_star.json`, "showcases") | |
|---|---|
| **Sum, tries** | 2 dollars for both together, three tries for each, nothing else of the two on its way |
| **Words** | Exactly those that `brief.py` makes from `art-src/units/u01/brief/<step>.json`, committed and fixed by its fingerprint: new words need a review. So the rules of a brief hold (R95). `art-src/u01/showcase/job.py` writes the job |
| **What goes along** | The grey pose of the step, then `showcase_arts_2`, by fingerprint. Nothing else |
| **Model** | Sunburst or Nano Banana 3, 2K, square |

**What this door does not ask, and `paint` would:** a file with the person's yes, the numbers of the mannequin, drafts, the sheets of the observers, and the person's numbered answers. **The tool does not ask for these answers, we do:** when the person is shown a painting, they are asked about each eye and each hand, one by one (R121). All of R95 stays. In their place: the poses the person chose on 27 December
(`docs/tickets/T-171-the-mannequin.md`), R115 for the money, somebody who did not paint it and looks enlarged at both eyes, each hand and each joint, a blind judge, and the person sees the finished pictures. Whether a picture was looked at enlarged before the next is seen in the review, not by the tool.

## Three looks (T-262)

R124, the one opening for proposals: the three looks of Veska in `art-src/looks/words.json`. `art-src/looks/job.py <name> <job.json>` writes each job; a job has nothing to choose, and no picture goes along.

| Held by the tool (`artjobs/looks.py`, numbers in `north_star.json`, "looks") | |
|---|---|
| **Sum** | 1.10 dollars for all: every `look_` of u03 counts, her older pictures do not |
| `look_a`, `look_b`, `look_c` | Flux 3.1 from words alone, 2K, three tries each |
| The same with `_second` | Seedream 5.5 from words alone, 2K, three tries each |

**The tool cannot tell** whether somebody looked before the next one is bought.

## Six layers for the places of chapter 1 (T-285)

R125, the one opening for places of fights: the six layers in `art-src/places/words.json`, unit `places`. `art-src/places/job.py <name> <job.json>` writes each job; a job has nothing to choose, and no picture goes along.

| Held by the tool (`artjobs/places.py`, numbers in `north_star.json`, "places") | |
|---|---|
| **Sum** | 1 dollar for all. Everything that was ever sent for `places` counts, whatever it is called |
| `sky_1`, `floor_1`, `camp` | Flux 3.1 from words alone, 2K, three tries each. They are the first place |
| `gate`, `street`, `stairs` | The same, refused until the camp has its fingerprint under `passed`, on main |

**The tool cannot tell** whether the first place stood behind a real fight, whether two blind judges saw it, and whether somebody looked before the next one is bought. The review asks for that. Chapters 2 and 3 are a change of their own.

## Twenty painted items (T-261)

R123, the one opening for items: the twenty things in `art-src/items/words.json` and their sheets, unit `items`. `art-src/items/job.py <name> <job.json>` writes each job; a job has nothing to choose.

| Held by the tool (`artjobs/items.py`, numbers in `north_star.json`, "items") | |
|---|---|
| **Sum** | 1 dollar for all. Everything that was ever sent for `items` counts, whatever it is called |
| **Words, pictures** | Put together from `words.json`, fixed by its fingerprint. Along go the plan (`art-src/items/guide.py`: our own signs on green) and the sheet horn and vial come from, by fingerprint |
| `items_1`, `items_2` | Flux 3.1 edit, 2K, three tries each. `items_2` and its things are refused until `items_1` has its fingerprint under `passed`, on main. A sheet that has passed is not bought again |
| `items_1_second`, `items_2_second` | Sunburst, 2K: one for both, only when all tries of its sheet are used |
| `one_<thing>` | Flux 3.1 edit, 1K, when its sheet was bought: three tries each, nine for all |

**The tool cannot tell** whether a judge really looked before a fingerprint went under `passed`, or whether a thing that is bought alone had failed: both are seen in the review. After it came: `art-src/items/cut.py` cuts it apart and measures it.

## Older kinds: a real action

*With `--pretend` only, see above.*

1. The still, in one of two ways. Made here: a job file with `"kind": "still"`, as in `examples/u01-key_1.json`. Without
   `references` it is made from words, with them from recorded pictures (take the edit model). The prompt is sent as
   written, so say in it what a battle still needs: faces left, light from above and slightly in front, whole body, flat
   green background. Eight designs are eight names. It lands in `art-src/units/<unit>/still/<name>/level-0-1/`.
   Made elsewhere: `run.sh still ...` copies the picture into `art-src/units/<unit>/still/<name>/` and writes its papers:
   tool, model, prompt, terms, cost, and the recorded pictures it was made from. `--script` also records the script in `art-src/` that made it.
2. `run.sh review <asset.json> --verdict approved --by founder --why "..."`. Without this no clip is made.
3. Write the job file, as in `examples/`. `motion` says only what the figure does. The locked camera, the flat
   background and "no effects" are added from `settings.json`.
4. `run.sh check`, then `run.sh run --send`. A clip that comes back too late: `run.sh resume`, which never pays again.
   One the provider has lost: `run.sh close my-job.json --why "..."`. To stop one: `run.sh cancel my-job.json`. Both stay
   counted as paid and as a try.
5. Review the clip the same way, approved or rejected, with the reason. Commit all of it, the rejected ones too:
   the record of choices is what can be protected (spec 15.8).
6. A hand edit: change the file, then `run.sh change <asset.json> --what "..." --by founder`. It needs a new approval.

## Key poses in true pixels (ruling R66)

Every kind has an example in `examples/`. All results are recorded, held in the ledger and limited like stills and clips.

| `kind` | Gives | Goes along | Models |
|---|---|---|---|
| `pose` | one pose of one action | the approved still, always the still, never a pose. `change` says the one thing that is different. `guide`: a recorded frame that only shows where arms, legs and weapon are | `google/nano-banana-3/edit`, `openai/gpt-image-2.6/sunburst/edit` and `/flare/edit`, `blackforestlabs/flux-3.1/edit-image`, `pixellab/edit-image-pro-flash` |
| `pose` with `joints` | 3 to 15 poses as one strip | the still and its 18 joints (`first`), and for each pose the joints that move. `looks` describes the figure | `pixellab/animate-with-skeleton-v3` |
| `joints` | the 18 joints of the still, as JSON | the still | `pixellab/estimate-skeleton` |
| `repair` | a pose with one part drawn anew | the pose and `boxes`, `[x, y, width, height]` in its pixels: only they may change | Nano Banana, GPT Image, `pixellab/inpaint-v3`, `pixellab/inpaint-image-pro-flash` |
| `pixels` | a large picture turned into pixels by PixelLab, in the still's colors | the picture and the still | `pixellab/image-to-pixelart-pro-flash`. `../post/run.sh grid` does the same for free |

1. The still must be in true pixels, 256 x 256: a large still goes through `../post/run.sh grid` first, which keeps its papers. Then it is
   reviewed. For a big model it is enlarged by a whole number and laid on a flat color it does not wear (`sent` in the record).
2. `trial`: what the job is for, such as `"a"`. As long as `trial_open` in `settings.json` is true, **every job needs it, stills and clips too**, and all of
   them together may cost `usd_trial` (39 USD since R89, said once more in R115), with 4 tries each. The limit is the purse of all paid jobs and stays when `trial_open` is false.
3. A frame of a clip as a guide: `run.sh frame <clip's asset.json> --number 40 --name strike`.
4. Then `../post/run.sh grid`, and on as in `../post/README.md`.

**Models that bill by tokens** (Nano Banana, GPT Image): what is held is the most one request can cost. For Nano Banana that is its documented limit of
output tokens, about 0.64 USD at 2K, and the answer itself says the true cost, which then counts (`reported`) until the bill. GPT Image names no limit and
no cost: `tokens_most` in `models.json` is our own guess, and what it holds stays held until `run.sh settle`. **So make one picture first, read its
bill (`settle`, or fal.ai's own page of usage), set `tokens_most` to what it shows with room to spare, and only then make more.**
A request of these models that fails after its number keeps the whole amount held, because fal.ai may charge for it: about 60 such failures of Nano
Banana at 2K fill the 39 USD of the purse although little was spent. Then: `run.sh settle` with a key in `FAL_BILLING_KEY` that may read bills. What was billed
counts, and the rest is free again. When fal.ai lists no bill for a failed request it stays held: compare with the usage page of the account, and raise
`usd_trial` only with a new ruling of the person, "Money for art", named in `usd_trial_ruling`. Without one every job is refused, and also as soon as a
newer ruling whose title names money, buying or paying stands in `docs/RULINGS.md`, however it is indented or set bold (one that only sounds like it stops them too), or a row of a table there that does not begin with `R<number>`.
A newer ruling that stops the money under a title without any such word is not noticed. The row says its sum once, in the words "39 dollars of credit"; other sums in it do not count.
**PixelLab** shows example prices only. Three times the example is held, and its answer says what it took. On a subscription it counts in
generations, not in dollars: then the held amount stays.

## Keys

`FAL_KEY`, `PIXELLAB_KEY`, and if there is one `FAL_BILLING_KEY`. A proxy may add the real key on the way out: then the variable holds any word, and that is fine.
`HTTPS_PROXY` is used, and the certificate file in `SSL_CERT_FILE`, `REQUESTS_CA_BUNDLE`, `CURL_CA_BUNDLE` or `NODE_EXTRA_CA_CERTS`. No key is ever written or printed.

## When it says no

| It says | Because |
|---|---|
| names a thing of the game we learn from | Law 7. The names are in `gs_names.json` as fingerprints. New one: `run.sh fingerprint "<name>"` |
| makes every picture look alike, the name of an artist | Design add-on 9.1. The lists are in `sameness_words.json`. Only for words we send, not for records of old pictures |
| has no asset.json, not in art-src, not the file its record describes | Law 7. No script can recognise a copied drawing, so only pictures with papers are let in |
| this tool is not the one on main | A changed limit or list is first reviewed, then used |
| was changed, added or taken out by hand | `run.sh restore <unit>` brings back what is missing. A line that nobody knows has to go, or has to be on `main` first |
| is not committed as it is here | Brief, mannequin, pictures and verdicts that decide about money are seen in the review |
| budget | `settings.json`: 40 USD a unit, 120 for all, 39 for all paid jobs (`usd_trial`, rulings R89 and R115). Files on their way and stills count. A lost ledger frees nothing |
| simplify the action | Three tries are used. Write a simpler `motion` and set `"level": 1`. After three more: the fallbacks in 15.7 |
| the ledger ... cannot be read | A line in the middle is damaged. It may hide spent money, so nothing goes on. `run.sh restore <unit>` mends it |
| the price ... | On every paid run the price page is read again and compared with the text in `settings.json` |
| the terms ... | On every paid run the terms are read again. They changed, or the model is not for commercial use |

A wrong key or an empty account does not use up a try. From the moment fal.ai gives a request number, every
failure is a try and holds its full price until a bill says otherwise: fal.ai may still charge for it.

## asset.json

One for each asset, in the folder of its file. `file` (name, sha256, bytes), `tool` with the sha256 of our code, `provider`,
`model`, `motion` and full `prompt`, `date`, `terms`, `settings`, `references` with sha256, `request_id`, `reservation` (its number in the ledger), `try`, `level`, `outcome`,
`review` (verdict, by, why), `changes`, `pretend`.

`seed` is the number the seller's answer named, exactly. It is `null` when none came, and `seed_note` then says so. We send
none. Of our models only Wan promises one on its page (read on 2026-12-27), FLUX, Nano Banana and GPT Image do not.
Records from before that day have neither field and stay as they are.

`cost.state` says how sure the number is: `held` (on its way or unknown, counts in full), `list_price` (done, price
from the list), `reported` (what the answer said), `billed` (what fal.ai really took), `not_charged`. fal.ai shows bills only to a key with the billing right,
so put such a key in `FAL_BILLING_KEY` and run `run.sh settle` within 90 days, the longest span fal.ai answers for.

`by` is founder, reviewer or agent. Never a name: the project is public.

## The ledger

`art-src/units/<unit>/ledger.jsonl`. Lines are only added, each one is on the disk before the step it speaks of. One random
number for each reservation. Only a refusal at the door and a request that surely never left give money back. No answer, a
crash, an error after the request number: held until a bill. The record follows the ledger, never the other way round.

While a process works on a job it holds a lock on it, so nobody can close a job that is on its way: "still running". When
the process ends in any way, the lock is gone and `resume` works. Both files are public: every text is cleaned of keys when
it is written.

## The rule for paid jobs

**All paid jobs run on one machine, one at a time, started by the orchestrator only.** The lock and the count hold for all work folders of one clone.
Another clone sees only what is on `main`.

## Good to know

- The budget is ours, not fal.ai's. Commit `art-src/units/<unit>/ledger.jsonl` with the files. The prepaid credit
  is the last stop.
- Copies of the terms go to `artifacts/`, which git ignores, because they are other people's texts. The record keeps the
  address, the day and the sha256.
- What fal.ai makes lies at an open address for at least 7 days. Whoever has the address can see it.
- `models.json` holds the fields and prices of each model, compared with its page and its schema on 2026-12-26 (`flux-3.1/fast/edit-image`: its page on 2026-12-27). A model
  that bills by tokens needs a highest number of them (`tokens_most`), or the budget cannot hold it. Kling has no size to choose, so
  `resolution` does nothing there.
- fal.ai may hand a request to another model when the first is busy. We switch that off: terms and price were checked for one.
- Not tried with a real key yet. First try one still, then an idle and a walk.
