# Buying a sound for the trial (T-277)

```
tools/sounds/trial/run.sh list                  what is ordered, bought and spent. Free
tools/sounds/trial/run.sh look                  reads licences and prices again. Free
tools/sounds/trial/run.sh buy <cue> <model>     one try. COSTS MONEY
tools/sounds/trial/run.sh resume                fetches what was paid and did not arrive. Free
tools/sounds/trial/run.sh --test
```

- `trial.json`: the words, the models, their licences and prices, the limits. Nothing else can be ordered, and a change of it has to lie on main first.
- The end is 1.20 USD and three tries of a cue from a model. Both stand in `buy.py` too, so a larger number in the list does not help.
- Before each purchase: the tool is the one on main, the last purchase is committed and pushed, the sentences of the licence stand on the makers' pages, fal.ai still says "commercial" and asks the same price, no try is open, the trial and the purse of R89 and R115 have room.
- Only words are sent. No file goes along.
- What was bought lies in `art-src/units/sounds/sound/<cue>/<model>-<try>/`: `generated.wav` as it came, and `asset.json` with words, model, seed, licence and cost. The ledger is `art-src/units/sounds/ledger.jsonl`, beside those of the pictures, so that the purse counts it.
- A request that may have been taken counts as paid. Only a clear no is free. The money that counts is the price of the list: no bill is read.
- The key comes from `FAL_KEY`. Where a proxy adds the real one, any word will do.
