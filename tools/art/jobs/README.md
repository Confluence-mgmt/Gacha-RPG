# Art jobs: one approved still in, one clip out

A job file describes one action of one unit. The tool checks it, asks a video service for one clip, and writes an
`asset.json` beside the clip. The service is fal.ai, reached through the unchanged code in `../forge`.
The clip then goes to `../post`, which cuts it out, checks it and packs it.

```
tools/art/jobs/run.sh demo /tmp/art-demo             see it work: a drawn figure, a pretend provider, no key, no money
tools/art/jobs/run.sh check my-job.json              what a paid run would do and cost. Sends nothing
tools/art/jobs/run.sh run my-job.json --pretend      the whole way for free, into artifacts/art/pretend/
tools/art/jobs/run.sh run my-job.json --send         the paid run, into art-src/. Needs FAL_KEY
tools/art/jobs/run.sh --help                         the rest
```

## The steps for a real action

1. `run.sh still ...` copies the picture into `art-src/units/<unit>/still/<name>/` and writes its papers: tool, model,
   prompt, terms, cost, and the recorded pictures it was made from.
2. `run.sh review <asset.json> --verdict approved --by founder --why "..."`. Without this no clip is made.
3. Write the job file, as in `examples/`. `motion` says only what the figure does. The locked camera, the flat
   background and "no effects" are added from `settings.json`.
4. `run.sh check`, then `run.sh run --send`. A clip that comes back too late: `run.sh resume`, which never pays again.
   One the provider has lost: `run.sh close my-job.json --why "..."`. It stays counted as paid and as a try.
5. Review the clip the same way, approved or rejected, with the reason. Commit all of it, the rejected ones too:
   the record of choices is what can be protected (spec 15.8).
6. A hand edit: change the file, then `run.sh change <asset.json> --what "..." --by founder`. It needs a new approval.

## When it says no

| It says | Because |
|---|---|
| names a thing of the game we learn from | Law 7. The names are in `gs_names.json` as fingerprints. New one: `run.sh fingerprint "<name>"` |
| has no asset.json, not in art-src, not the file its record describes | Law 7. No script can recognise a copied drawing, so only pictures with papers are let in |
| budget | `settings.json`: 40 USD a unit, 120 for all. Clips on their way and stills count. A lost ledger frees nothing |
| simplify the action | Three tries are used. Write a simpler `motion` and set `"level": 1`. After three more: the fallbacks in 15.7 |
| the price ... | On every paid run the price page is read again and compared with the text in `settings.json` |
| the terms ... | On every paid run the terms are read again. They changed, or the model is not for commercial use |

A wrong key or an empty account does not use up a try. From the moment fal.ai gives a request number, every
failure is a try and holds its full price until a bill says otherwise: fal.ai may still charge for it.

## asset.json

One for each asset, in the folder of its file. `file` (name, sha256, bytes), `tool` with its commit, `provider`, `model`,
`motion` and full `prompt`, `date`, `terms`, `settings`, `references` with sha256, `request_id`, `reservation` (its number in the ledger), `try`, `level`, `outcome`,
`review` (verdict, by, why), `changes`, `pretend`.

`cost.state` says how sure the number is: `held` (on its way or unknown, counts in full), `list_price` (done, price
from the list), `billed` (what fal.ai really took), `not_charged`. fal.ai shows bills only to a key with the billing right,
so put such a key in `FAL_BILLING_KEY` and run `run.sh settle` within 90 days, the longest span fal.ai answers for.

`by` is founder, reviewer or agent. Never a name: the project is public.

## The rule for paid jobs

**All paid jobs run from one work folder, one at a time, started by the orchestrator only.** The lock and the ledger see
one folder. Two work folders that spend at the same time do not see each other.

## Good to know

- The budget is ours, not fal.ai's. Commit `art-src/units/<unit>/.forge/ledger.jsonl` with the clips. The prepaid credit
  is the last stop.
- Copies of the terms go to `artifacts/`, which git ignores, because they are other people's texts. The record keeps the
  address, the day and the sha256.
- What fal.ai makes lies at an open address for at least 7 days. Whoever has the address can see it.
- The prices in `../forge/references/prices.json` were compared with the page of each model on 2026-12-25.
- Not tried with a real key yet. First try an idle and a walk: the Forge itself has little proof for those.
