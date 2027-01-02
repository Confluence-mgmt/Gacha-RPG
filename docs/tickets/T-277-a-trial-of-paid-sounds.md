## T-277 A trial of paid sounds

**User:** The person hears three weak sounds of a fight and the missing second layer of the boss music, each as it is now and from two paid models, and says which one is better

**Lane:** serial

**Read:** This file, `tools/sounds/README.md`, `tools/sounds/gaps.json`, T-257, R74 (no bells), R89, R112, R115

**Borrows:** Ledger, purse, key and client of `tools/art/jobs`. Sounds of three makers through fal.ai; the licences stand in `tools/sounds/trial/trial.json`, each with page, day and sentence

**Owns:** `tools/sounds/trial/`, `tools/sounds/gaps.json`, `art-src/units/sounds/`, one line in `tools/art/jobs/run.sh` and in `scripts/check.d/60-art.sh`, `docs/pictures/T-277/`

**Stays out of:** the app and every file in it, `make.py`, voices, a top-up, any other seller

**Blocked by:** none

**Done when:**
1. For each model both questions have a yes with page and sentence: sold game, file in our public repository. A model without both is out
2. Nothing is bought but by the tool on main: at most 1.20 USD and three tries of a cue from a model, one try before the next, each pushed before the next, price and licence read again each time -> `tools/sounds/trial/tests/test_buy.py`
3. Each result is measured: loudness, peak, length, silence at the start, no bell
4. A film under two minutes: each cue three times in the same piece of our own fight, now, model A, model B, with its name on the picture
5. The person has heard it. Nothing goes into the app here

**Must-hold:** No recording of anybody is sent. No words name a game, an artist or a track

**Notes:**
- The trial: `arts_light` (Arts), `rise_light` (rise), `hit_steel` (plain blow) from Mirelo SFX 2.1 and Stable Audio 3 Small SFX; `giant_boss_upper` from Stable Audio 3 Medium and Lyria 4. One try of each: 0.30 USD.
- Out: ElevenLabs forbids isolated audio files, and a file in a public repository is one. Sonilo ties commercial use to a plan with them.
- No page says the words "public repository". What counts is that the result is ours and that no sentence forbids to give it on.
- `gaps.json` wanted our boss track as the reference for Lyria 4. That recording is somebody's (CC0), so it is not sent, and Lyria 4 takes none on fal.ai. The words name its tempo and key instead: 175 beats a minute, 90 bars, C minor, measured. So a layer that truly fits is not to be expected, and the trial shows how far off it is.
- Words against bells stand where a model has a field for them (Mirelo) or reads sentences (Lyria). Stable Audio gets none: to name a thing can bring it.
- "First the person says yes" in `gaps.json` was older than R115.
- **Before a sound of Mirelo goes into the game**: a clear sentence from Mirelo or fal.ai that what is bought through fal.ai may be sold. Mirelo's terms give commercial use to those with a paid plan at Mirelo itself; fal.ai marks the model "Commercial use, Partner". That is enough for the trial, not for the game. Its hidden mark stays in.
- To listen for: "shimmer" and "glowing dust" in the words may bring a bell. Bought is from one work folder only.
