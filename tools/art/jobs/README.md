# Art jobs: words in, one still out. One approved still in, one clip out

A job file describes one picture or one action of one unit. The tool checks it, asks fal.ai for one file, and writes an
`asset.json` beside it. Everything here is our own code: `artjobs/provider.py` speaks to fal.ai, written from its official
pages (named at the top of that file) with Python's standard library. Ruling R24: no third-party skill.
A clip then goes to `../post`, which cuts it out, checks it and packs it.

```
tools/art/jobs/run.sh demo /tmp/art-demo             see it work: a drawn figure, a pretend provider, no key, no money
tools/art/jobs/run.sh check my-job.json              what a paid run would do and cost. Sends nothing
tools/art/jobs/run.sh run my-job.json --pretend      the whole way for free, into artifacts/art/pretend/
tools/art/jobs/run.sh run my-job.json --send         the paid run, into art-src/. Needs FAL_KEY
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

## When it says no

| It says | Because |
|---|---|
| names a thing of the game we learn from | Law 7. The names are in `gs_names.json` as fingerprints. New one: `run.sh fingerprint "<name>"` |
| makes every picture look alike, the name of an artist | Design add-on 9.1. The lists are in `sameness_words.json`. Only for words we send, not for records of old pictures |
| has no asset.json, not in art-src, not the file its record describes | Law 7. No script can recognise a copied drawing, so only pictures with papers are let in |
| budget | `settings.json`: 40 USD a unit, 120 for all. Files on their way and stills count. A lost ledger frees nothing |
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

`cost.state` says how sure the number is: `held` (on its way or unknown, counts in full), `list_price` (done, price
from the list), `billed` (what fal.ai really took), `not_charged`. fal.ai shows bills only to a key with the billing right,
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
- `models.json` holds the fields and prices of each model, compared with its page and its schema on 2026-12-25. Only models
  with one fixed price for one file: the budget cannot hold one that bills by tokens. Kling has no size to choose, so
  `resolution` does nothing there.
- fal.ai may hand a request to another model when the first is busy. We switch that off: terms and price were checked for one.
- Not tried with a real key yet. First try one still, then an idle and a walk.
