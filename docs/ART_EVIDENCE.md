# Evidence behind the art north star

What `docs/ART_NORTH_STAR.md` rests on. Read, measured and counted on 27 December 2026; prices and models change, the tool reads them again before each paid run. Nothing was bought for it.

## Our own pictures

50 painted figures looked at enlarged, by one judge who knew the complaints. A strong hint, no proof. 18 have a real fault, 4 are useless, and those 4 are one idea and its repaints.

| Seen | Numbers | How sure |
|---|---|---|
| Extreme foreshortening | 8 of 11 faulty, without it 10 of 39 | The clearest gap, but the 11 come from about four ideas |
| Model | flux 6 of 22, nano banana 6 of 21, sunburst 6 of 7 | Sunburst painted nearly all the action scenes: idea and model cannot be told apart yet |
| `super_3` to `_7` to `_8` to `_9` | 1.34 dollars, nothing usable. The missing knee was in the first. `_7` to `_8` asked for five changes, redrew everything, made the claw hand and broke the gaze. `_8` to `_9` changed only the fire and kept the drawing, faults and all | One chain |
| Open hands without a job | Six, four and tangled fingers. "Five fingers" in the words did not help | A few cases |
| Orange light on an eye | Two eye colours in `showcase_true_3` | One case |
| True cost of a usable one, failures included | Key art .14 dollars, showcase 1.43 | Our own verdict on usable |

No clear effect was found of the length of the words, the number of references or the framing: too few pictures.

**Two tests of judges**, blind, the same ten pictures, the four refused ones among them:

- "Follow each limb, then say sound, repairable or refuse": it described the legs rightly and still called `_7`, `_8` and `_9` sound. Found: `_3`, and the two eye colours of `true_3`.
- "Only observe and measure": told the four apart from `arts_2` by every line of the table in step 5. **The questions were chosen by somebody who knew the faults, on the same pictures.** So it shows that asking this way can work, not how often it does.

**The real test (T-172) was held twice and not passed.** 30 planted faults and 32 sound pictures each time, fresh judges, new faults for the second. Needed: 28 of 30, at most 6 false alarms, both refused pictures.

| Found; false alarms of the sound ones asked | Exam 1 | Exam 2 |
|---|---|---|
| Gaze | 4 of 6; 1 of 10 | 3 of 6; 0 of 10 |
| Hand size | 4 of 4; 0 of 9 | 3 of 4; 1 of 6 |
| Forearm | 0 of 3; 1 of 9 | 3 of 4; 0 of 6 |
| Knee | 2 of 3; 0 of 4 | 3 of 3; 0 of 4 |
| Fingers | 7 of 7; 0 of 9 | 6 of 6; 0 of 6 |
| Eye colour, by script | 4 of 4; 0 of 10 | 4 of 4; 3 of 10 |
| Part on the other side | 3 of 3; 0 of 9 | 3 of 3; 0 of 6 |
| **All** | **24 of 30**; 2 of 32 | **25 of 30**; 4 of 32 |
| Pictures the person had refused | 2 of 2 | 2 of 2 |

What follows: a "no" of the judges refuses, for every kind of fault, gaze included (1 false alarm in 20 sound pairs of eyes). A "fine" releases nothing. Only the person can say "fine" to gaze. Hand size and forearm are guarded by the numbers of the mannequin and the person. Fingers and sides are a useful sieve. **Eye colour and knee prove less than they seem to:** in exam 2 three of the four colours lay in faces with tiny eyes where the script says "no" without a fault too, and all three knees had a visible hard step across the shin. What ends in "look" or "unclear" always goes to the person. **The numbers are small,** three to seven faults of a kind, and planted faults are not painted ones. There is no third exam. Each miss with its cause: `tools/art/judge/README.md`.

## Models at fal.ai

| Use | Endpoint | Price | Good to know |
|---|---|---|---|
| Draft | [flux-3.1/fast/edit-image](https://fal.ai/models/blackforestlabs/flux-3.1/fast/edit-image/llms.txt) | 1K .015, 2K .04 | 10 references free; gives JPEG unless told otherwise; no seed |
| Final | [nano-banana-3/edit](https://fal.ai/models/google/nano-banana-3/edit/llms.txt) | 2K about .06 and tokens; our 97 cost .084 each | Seed, mask, up to 4 pictures of a person |
| Final | [gpt-image-2.6/sunburst/edit](https://fal.ai/models/openai/gpt-image-2.6/sunburst/edit/llms.txt) | 1024 x 1536: high .041, xhigh .074, max .165, and tokens | A square costs more than this portrait; no seed; its mask is only advice |
| Repair | nano-banana-3 with `mask_url` | about .04 to .06 | White is painted. [ideogram 4.6](https://fal.ai/models/ideogram/v4.6/edit/llms.txt) is the other choice, there black is painted |

- Rank by votes of people, all kinds of pictures: [making](https://artificialanalysis.ai/image/leaderboard/text-to-image) sunburst 1265, nano banana 3 1214; [editing](https://artificialanalysis.ai/image/leaderboard/editing) 1213 and 1190, with sunburst at "max". **No test of 2026 was found for hands, anatomy, gaze, anime or how well a mannequin is followed.** Our first trial has to show it.
- True control of a pose (ControlNet) exists there only for weak or old models. The strong ones take a mannequin as a normal picture.
- A mask does not leave the rest untouched for certain: [OpenAI](https://developers.openai.com/api/docs/guides/image-prompting.md) says to paste back where pixels must stay, and [a reseller measured](https://runware.ai/docs/models/google-gemini-nano-banana-3/guides/masked-edits) a level or two of change with nano banana 3.
- Painting a result again and again piles up damage, and 21 of 23 automatic marks for quality did not notice: [Banana100](https://arxiv.org/html/2604.03400), on an older model.
- A style of our own (LoRA) costs about 4 dollars for 1000 steps ([krea trainer](https://fal.ai/models/krea/v3/trainer/llms.txt)) and learns the faults of its examples. Not before 20 approved pictures. [NoobAI-XL](https://huggingface.co/Laxhar/noobai-XL-1.1) forbids commercial use even of what it makes.

**Traps:** fal.ai may hand a request to another model when one is busy ([switch it off](https://fal.ai/docs/documentation/model-apis/inference/reliability.md)). There is no protection against paying twice: write the request number down and ask for it before sending again. Name size, quality and PNG always. Fetch results at once.

## Bodies, eyes, hands

- Lengths: [ANSUR II](https://tools.openlab.psu.edu/publicData/ANSUR_II_FEMALE_Public.csv), 1,986 women, own calculation. Joints: [CDC](https://archive.cdc.gov/www_cdc_gov/ncbddd/jointrom/index.html), usual values of women from 20 to 44.
- Hands and heads: [Loomis](https://archive.org/download/livros-andrew-loomis/1956%20-%20Drawing%20The%20Head%20And%20Hands%20-%20Andrew%20Loomis_djvu.txt): a hand is as long as chin to hairline; a young woman's hand shows no tendons and no big knuckles; the eyes work like two balls on one stick.
- `showcase_arts_2` itself: hand .92 of the face; the wrist on the hip bends 50 to 80 degrees; the thighs touch. So the rules allow that.

## How professionals do it

- Card art studios settle body and joints in the first rough, because a later correction moves the approved composition: [CLIP STUDIO with a studio's art director](https://www.clipstudio.net/oekaki/archives/151110). Line faults show most under flat shadows: [the next part](https://www.clipstudio.net/oekaki/archives/152523).
- A wrong direction found at the start costs a sketch, at the end the whole picture; each picture has a budget of corrections: [Lemon Sky](https://www.lemonskystudios.com/insights/game-art-outsourcing-pipeline).
- That same art director likes a hand or sword enlarged toward the viewer. We do not: the person refuses it, and our models fail at it.
- No report was found of a studio that gets flawless hero art from a model without finishing by hand, and no verified number of tries for each accepted picture.

## Judges

- [SalArt-VQA](https://arxiv.org/abs/2606.12671): 950 pictures, 20 models, plain question: they find from under 1% to 99% of the faults, one strong model 48%. Like photographs, not anime.
- Gaze is the weakest: models follow the head. Hence each eye is asked alone.
- Judges of one family make the same mistakes: [nine judges, two effective votes](https://arxiv.org/html/2605.29800). Different tasks help, more of the same hardly.
- Reckoned, not measured: with a judge that finds 90% and raises 10% false alarms, 7 of 100 accepted pictures are still bad when the model is right three times in five, 14 at two in five, 31 at one in five. So better briefs and mannequins protect more than more judges.

## Mannequin

[MPFB2](https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/LICENSE.md) for Blender: its code is GPLv3; bodies, rigs and poses are CC0 and it claims nothing on renderings. Extra packs may differ. It is a program we run, nothing of it goes into the app. T-171 reads the licences again before the download and says what they mean for our own script in a public repo.

## Stores

- Google Play asks for a declaration for store pictures made with AI: [help page](https://support.google.com/googleplay/android-developer/answer/17262077?hl=en).
- Steam asks about AI in what players see: [Steamworks](https://partner.steamgames.com/doc/gettingstarted/contentsurvey), seen only as a summary; read it again before the store page is made.
- No such rule of Apple was found.
