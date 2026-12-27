# Art jobs: words in, one still out. One approved still in, one key pose or one clip out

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

## The steps for a real action

1. The still, in one of two ways. Made here: a job file with `"kind": "still"`, as in `examples/u01-key_1.json`. Without
   `references` it is made from words, with them from recorded pictures (take the edit model). The prompt is sent as
   written, so say in it what a battle still needs: faces left, light from above and slightly in front, whole body, flat
   green background. Eight designs are eight names. It lands in `art-src/units/<unit>/still/<name>/level-0-1/`.
   Made elsewhere: `run.sh still ...` copies the picture into `art-src/units/<unit>/still/<name>/` and writes its papers:
   tool, model, prompt, terms, cost, and the recorded pictures it was made from.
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
   them together may cost `usd_trial` (39 USD since R89), with 4 tries each. The limit is the purse of all paid jobs and stays when `trial_open` is false.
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
newer ruling on money for art stands in `docs/RULINGS.md`, however it is titled, indented or set bold (a newer title that only sounds like money stops them too). The row says its sum once, in the words "39 dollars of credit"; other sums in it do not count.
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
| budget | `settings.json`: 40 USD a unit, 120 for all, 39 for all paid jobs (`usd_trial`, ruling R89). Files on their way and stills count. A lost ledger frees nothing |
| simplify the action | Three tries are used. Write a simpler `motion` and set `"level": 1`. After three more: the fallbacks in 15.7 |
| the ledger ... cannot be read | A line in the middle is damaged. It may hide spent money, so nothing goes on. Mend it from the git history |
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

**All paid jobs run from one work folder, one at a time, started by the orchestrator only.** The lock and the ledger see
one folder. Two work folders that spend at the same time do not see each other.

## Good to know

- The budget is ours, not fal.ai's. Commit `art-src/units/<unit>/ledger.jsonl` with the files. The prepaid credit
  is the last stop.
- Copies of the terms go to `artifacts/`, which git ignores, because they are other people's texts. The record keeps the
  address, the day and the sha256.
- What fal.ai makes lies at an open address for at least 7 days. Whoever has the address can see it.
- `models.json` holds the fields and prices of each model, compared with its page and its schema on 2026-12-26. A model
  that bills by tokens needs a highest number of them (`tokens_most`), or the budget cannot hold it. Kling has no size to choose, so
  `resolution` does nothing there.
- fal.ai may hand a request to another model when the first is busy. We switch that off: terms and price were checked for one.
- Not tried with a real key yet. First try one still, then an idle and a walk.
