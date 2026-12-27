## T-030 Master character: Kaeda, still and trial

**User:** Meets the hero who sets the style for everyone

**Lane:** serial

**Read:** This file is enough. The spec sections 15.1, 15.3, 15.8, 21 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R66: Pixel figures 96 to 110 high, key poses as pictures edited from one still, held; see `docs/ART_RESEARCH.md`. It wins over 15.1, 15.3 and 15.6 below
- R67: Only figures are pixels, all else is smooth; the finish is picked by the person on the still, before the poses
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** T-036. No skills or prompt packs from others

**Owns:** `art-src/u01/` `art-src/units/u01/`

**Stays out of:** `client/`

**Blocked by:** T-036, T-094

**Done when:**
1. 8 designs of Kaeda, one refined, the rejected ones and reasons kept → `art-src/u01/asset.json`
2. The person picks and approves the key art → `QUESTIONS.md, answered`
3. Battle still by R66: 96 to 110 pixels high, side view facing left, light from above and slightly in front, whole body, one clean grid. Shown to the person at phone size in our real fight in three finishes by R67 (coarse as the reference, ours, smooth without a grid), who picks before any pose is paid → `art-src/u01/review.md`
4. The trial: the same 12 poses (4 idle, 8 of one attack) made in three ways from that still: (A) a general picture model edits each pose, our grid reader finishes it; (B) PixelLab, each pose from the still; (C) a cheap clip as guide, its key moments repainted with the better one of A. At most 4 tries a pose. Tries, minutes and dollars counted → `art-src/u01/trial.md`
5. The pass mark, written into `trial.md` before the first picture is made: at least 10 of 12 poses usable; same face, costume and weapon; weapon length within 10%; height within 2 pixels where the pose allows; a blind judge gives 8 or more and names no existing character; at most 25 dollars for a whole unit when scaled up → `art-src/u01/trial.md`
6. The three ways side by side, moving with their real holds and our effects at phone size, shown to the person, who chooses → `QUESTIONS.md, answered`
7. Every point of 9.1 is answered: one big idea (her weapon shows that she grows stronger while the boss is Broken), about 70% calm and 30% busy, everything connects → `art-src/u01/review.md`

**Must-hold:** 2

**Notes:** Spend at most 20 dollars at fal.ai and the free start or smallest plan at PixelLab. Do not use ByteDance or Kling pictures as final art. **First real pictures in the app:** `client/Assets/Art/**/*.png` is in Git LFS, but `client.yml` checks out without `lfs: true`, so Unity would get pointer files. Change that (and the test that pins the checkout lines) in a small PR before the first picture reaches main; look at the free LFS traffic of GitHub (1 GB a month in the free plan, check today's number) and cache if needed. Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. u01: fire, human, physical, attacker, dash. "Stronger the longer the boss is Broken." From the last review of T-094: a first still can be read a little wrong without a note (soft or noisy pictures), so compare it with its large picture by eye; the note about the number of cells also comes for poses read well; a mirrored figure gets no note; the reader has seen only drawn figures, so look hard at the first real still. Repair in `tools/art/` when real pictures show the need (tests to add: notes of the `grid` command are printed, sizes that differ in one PixelLab answer).

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

##### 15.1 The target

GS characters are not simple pixels and not smooth cartoons. They are detailed small figures with big heads and strong shapes, animated frame by frame with bright effects on top. Our target in one line:

> A collectible figurine painted in high-detail pixels, about 2.5 to 3 heads tall, dark colored outline, 3-step shading, readable at thumb size, exploding with light when it attacks.

It must feel as good as GS. It must not look like a GS character.

##### 15.3 Steps for one character

| Step | Work | Tool | Passes when |
|---|---|---|---|
| 1 Brief | Role, element, race, personality, shape, 5-color palette, weapon, 3 things nobody else has | Agent | Unlike every existing unit's outline |
| 2 Key art | 8 designs, pick 1, refine | Image model | Founder approves for 5★ and Ascended |
| 3 Battle still | Same character in battle style, side view facing LEFT (add-on C6), flat green background, whole body, nothing cropped | Image model with the style sheet and key art as references | Matches the master character's proportions and light |
| 4 Clean-up | Fix hands, weapon, eyes. Save the edit record | Image editing by agent or founder | No errors at 200% zoom |
| 5 Clips | One image-to-video clip for each action from the approved still. Camera locked. No effects in the clip | Video model | Passes the checks in 15.4 |
| 6 Cut out | Remove background, line up the feet, fix scale and color | Scripts | Feet drift under 2 px. No green edge |
| 7 Frames | Pick key frames, retime, mark the hit frame | Scripts plus agent review | Timing matches 15.6 |
| 8 Finish | Shared palette, outline, fixed noise so nothing shimmers | Scripts | Same look as the master side by side |
| 9 Pack | Atlas and `animation.json` | Scripts | Loads in ArtLab with no code change |
| 10 Effects | Built separately (15.5) | Agent | Readable in a crowded fight |
| 11 Review | Contact sheet and in-game clip | A reviewer agent that did not make it, then the founder | Score of 8 of 10 or better in every row of 15.4 |

**We write our own scripts** in `/tools/art`, one for each step (add-on C8 and section 13). No Agent Sprite Forge.

**Never put GS images into a prompt or a reference slot** (law 7).

##### 15.8 Ownership and honesty

- In the US, purely AI-generated images get no copyright protection. Anyone could copy them. Human choices and edits can be protected. So keep records: designs rejected, edits made, who chose what. The repo holds one `asset.json` per asset.
- Register the final game name and main character names as trademarks before launch. A lawyer does this.
- Use paid plans whose terms allow commercial games. Save a copy of the terms on the day of use.
- Some gacha players dislike AI art, and careless AI art has hurt trust in this genre. The answer is quality and honesty: never deny it, and fix every visible error before release.

#### 21. Launch content list

| Type | Count | Notes |
|---|---|---|
| Units | 22, plus 1 event unit | Table below |
| Normal enemies | 18 | 6 bodies with 3 variants each |
| Story bosses | 3 | |
| Giant Bosses | 3 | Fire, Water, Dark |
| Raid bosses | 2 | Light, Earth |
| Backgrounds | 10 | 3 layers each, with small moving details |
| Equipment | 40 | 12 five-star, 16 four-star, 12 three-star |
| Story | 3 chapters | About 12,000 words, all original |
| Music, effects, voices | 12, 180, 128 | |

**Launch roster.** Ids are final. Names are working names of our own and change freely.

| Id | Working name | Tier | Element | Race | Type | Role | Gauge | Idea |
|---|---|---|---|---|---|---|---|---|
| u01 | Kaeda Voss | Ascended | Fire | Human | Phys | Attacker | | Stronger the longer the boss is Broken |
| u02 | Maren Sol | Ascended | Water | Spirit | Mag | Supporter | A | Main team generator |
| u03 | Veska Morrow | Ascended | Dark | Demon | Mag | Attacker | | Spends own health for super critical |
| u04 | Bram Aldergrave | Ascended | Earth | Beast | Phys | Breaker | | Break value doubles at 4 orbs |
| u05 | Oriel Dawnmere | Ascended | Light | God | Mag | Healer | NoAilment | Cleanses, then speeds up healthy allies |
| u06 | Tamsin Reyk | Ascended | Fire | Beast | Phys | Sub-attacker | Fire | Fire team engine |
| u07 | Dorrin Ashe | 5★ | Fire | Human | Phys | Defender | | Covers the weakest ally |
| u08 | Pell Quickwick | 5★ | Fire | Spirit | Mag | Attacker | | Burn specialist |
| u09 | Isolde Finn | 5★ | Water | Human | Mag | Healer | | Barrier healer |
| u10 | Garrick Tolm | 5★ | Water | Beast | Phys | Attacker | | Freeze, then heavy critical |
| u11 | Wren Hollis | 5★ | Earth | Human | Phys | Supporter | B | Second generator |
| u12 | Moss Oda | 5★ | Earth | Spirit | Mag | Sub-attacker | Earth | Resistance down |
| u13 | Cyra Vantage | 5★ | Light | Human | Phys | Breaker | | Cheap, fast break |
| u14 | Halden Rook | 5★ | Light | God | Mag | Attacker | | Demon killer |
| u15 | Sable Wick | 5★ | Dark | Demon | Mag | Supporter | HP50 | Generates while the team is healthy |
| u16 | Ravik Thane | 5★ | Dark | Human | Phys | Attacker | | Bleed stacks |
| u17 | Tilly Marsh | 4★ | Water | Human | Mag | Supporter | Skill | Early generator |
| u18 | Orsk | 4★ | Earth | Beast | Phys | Defender | | Taunt |
| u19 | Fenwick Pyre | 4★ | Fire | Human | Mag | Attacker | | Wide area |
| u20 | Lumi Hart | 4★ | Light | Spirit | Mag | Healer | | Simple heal |
| u21 | Dagny Crowe | 4★ | Dark | Human | Phys | Breaker | | Early break |
| u22 | Kip Barrow | 4★ | Earth | Human | Phys | Attacker | | Beast killer |
| e01 | Aster Vale | 5★, farmed | Light | Human | Phys | Sub-attacker | | First unit event |

Starters are u08 (Fire), u10 (Water) and u12 (Earth). Launch limited banners are u01, then u03, then u02, two weeks each. The off-banner list is u04, u05 and u06.

**Kit rule:** a skill, Arts or True Arts does one damage job and one team job. A True Arts text fits in two lines on a phone.

**Story brief.** The great bells that held the sky in place are going silent, and islands are falling. A bell-keeper's apprentice gathers fighters from islands that blame each other. Chapter 1: the first bell. Chapter 2: someone is silencing them on purpose. Chapter 3: that person was right about one thing. Short scenes, at most 12 lines, always skippable, with humor.


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C6 | 15.3 | No facing direction given | Battle figures are drawn **facing left**. Light comes from above and slightly in front, so a mirrored figure still looks right |
| C7 | 2, law 7 | No GS screenshots in the repo, prompts or reference images | Law 7 stands for the repo and for every image or video generator. One clarification: a design or review agent may **look at** public GS screenshots, or ones the founder supplies, to study layout and flow. Rules in section 11. The drawings in `/docs/design-reference/` are our own work, so they may be committed and shown to any tool |
| C8 | 4.2, 15.3, 15.5 | Start from Agent Sprite Forge. Try `effekseer-vfx-skill`. Community Unity bridges as a fallback | **No third-party skills, agent plugins or community MCP servers. Founder decision.** We write our own. Section 13 has the replacement for each |

##### 9.1 Design

- **Outline test.** All 23 units as black shapes in one row at 120 px. A person who has seen each once must name at least 20. Any two that get confused are redesigned.
- **One big idea each,** taken from the unit's fighting idea, not from decoration. u01 grows stronger while the boss is Broken, so her weapon shows it. u03 spends health, so the costume shows it.
- **Quiet and busy areas.** About 70% of the figure is calm shapes, 30% carries detail. Detail sits at the face, the weapon and one more place. Even detail everywhere is the clearest sign of generated art.
- **Everything connects.** Straps go somewhere. Belts hold something. Armor could be taken off. Hands really hold the weapon.
- **Asymmetry with a reason.**
- **A range of people.** Across the roster: at least 5 body shapes, 4 age groups, 6 face types. If two heads could be swapped, one changes.
- **One light, one line.** Same light direction, line weight and number of shades as the master.
- **Words that produce sameness.** Do not use "epic", "highly detailed", "masterpiece", "trending" or artists' names in prompts. Describe shape, material, use and personality.

##### 11.4 Rules for any screenshot of another game

- Kept in a folder named `gs-reference` **outside the repo**, and listed in `.gitignore`.
- Opened only by design and review agents, to study layout, order, size and density.
- Never uploaded to an image or video generator, traced, cropped, color-picked, committed or shown in the store.
- **Final check:** our screen beside theirs. Same job and equal quality, clearly different look. If a GS player could mistake ours for GS, it fails.

##### 12.3 Making interface art with AI

- Generate **empty** pieces: one frame, one plate, one icon. Never a finished screen.
- Pieces that stretch are cut into nine parts so corners keep their shape. Bars are filled by code, not by pictures.
- Icons are made as a full set in one session from one approved master icon, then redrawn to a shared grid.
- Every piece gets a clean-up pass and an asset record (law 8).
First stage done at 9a12616 on claude/T-030-kaeda: eight designs in words, trial.md, all jobs. Picked design first, then a ticket for her kit: `config/units.json` has nothing that grows during a Break, which her weapon would promise. PixelLab only with paid credit, not on a plan (the tool would hold too much). "Kaeda" is near several characters named Kaede: trademark check before release.
Cleared for the first eight stills (money part): tools at bf5f113, 0.48 USD. Use 2K, eight names, `"trial"` in every job; one at a time from one work folder; send the FIRST ALONE and look at key, file hosts and result before the other seven. A run that ends badly: `status`, then `resume`, never start it again. Compare each still with its large picture by eye after the grid reader.
