## T-032 Second unit: Maren

**User:** A second character that belongs to the same world

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.3, 15.4, 15.6, 15.7, 21, 4.2 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** T-026, T-027, the master as reference

**Owns:** `art-src/u02/` `client/Assets/Art/Units/u02/`

**Stays out of:** `art-src/u01/`

**Blocked by:** T-031

**Done when:**
1. All 252 frames, every check green, 8 or better in every row → `art-src/u02/review.md`
2. At most half the hand fixes of u01 → `art-src/u02/asset.json`
3. Beside u01 a blind judge says "same game" → `art-src/u02/review.md`

**Must-hold:** 2

**Notes:** u02: water, spirit, magic, supporter, main team generator.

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

##### 15.3 Steps for one character

| Step | Work | Tool | Passes when |
|---|---|---|---|
| 1 Brief | Role, element, race, personality, shape, 5-color palette, weapon, 3 things nobody else has | Agent | Unlike every existing unit's outline |
| 2 Key art | 8 designs, pick 1, refine | Image model | Founder approves for 5★ and Ascended |
| 3 Battle still | Same character in battle style, side view, flat green background, whole body, nothing cropped | Image model with the style sheet and key art as references | Matches the master character's proportions and light |
| 4 Clean-up | Fix hands, weapon, eyes. Save the edit record | Image editing by agent or founder | No errors at 200% zoom |
| 5 Clips | One image-to-video clip for each action from the approved still. Camera locked. No effects in the clip | Video model | Passes the checks in 15.4 |
| 6 Cut out | Remove background, line up the feet, fix scale and color | Scripts | Feet drift under 2 px. No green edge |
| 7 Frames | Pick key frames, retime, mark the hit frame | Scripts plus agent review | Timing matches 15.6 |
| 8 Finish | Shared palette, outline, fixed noise so nothing shimmers | Scripts | Same look as the master side by side |
| 9 Pack | Atlas and `animation.json` | Scripts | Loads in ArtLab with no code change |
| 10 Effects | Built separately (15.5) | Agent | Readable in a crowded fight |
| 11 Review | Contact sheet and in-game clip | A reviewer agent that did not make it, then the founder | Score of 8 of 10 or better in every row of 15.4 |

**Start from Agent Sprite Forge** (MIT). It already does one approved still, one clip per action, automatic retakes, cut-out, loops, timing and atlas export. Copy one fixed version into `/tools/art`. Its public notes say several parts were not yet tested live, and it has no Unity export, so write our own Unity importer. It can use fal.ai, BytePlus, Google, OpenAI or xAI keys. Higgsfield works through its MCP or CLI, and needs a small adapter that drops finished clips into step 6.

**Never put GS images into a prompt or a reference slot** (law 7).

##### 15.4 Quality checks

**By script:** same height within 2%, feet position, palette distance from the master, no extra limbs or objects, no camera move, first and last frame match for loops, clean edges.

**By a reviewer who sees only the output:** shape readable at 120 px, same face and costume in every frame, weight in the motion, clear wind-up, strong strike pose, no melting, fits beside the other units.

Three failed tries on one action: simplify the action. Still failing: use the fallback in 15.7.

##### 15.6 Actions and timing, 24 frames per second

| Action | Frames | Loop | Hit frame |
|---|---|---|---|
| idle | 24 | Yes | |
| move | 16 | Yes | |
| basic_1, basic_2, basic_3 | 12 each | | 5 |
| skill | 20 | | 9 |
| arts | 30 | | 14 |
| true_arts | 36 | | 18 |
| super_arts, Ascended only | 36 | | 18 |
| hit | 6 | | |
| guard | 8 | | |
| victory | 24 | Last 12 | |
| ko | 16 | | |

216 frames, or 252 for Ascended. Frame size is 384 x 384, with the figure about 260 px tall. Bosses use 768 x 768 at 12 to 15 frames per second and may be split into 2 or 3 parts.

**Memory:** about 14 MB per unit in ASTC 6x6 before trimming. Budget for one battle: 200 MB of textures.

**Stills per unit:** key art, portrait, icon, Arts cut-in, True Arts cut-in, Super Arts cut-in for Ascended. Cut-ins move through code: layers, zoom, streaks, shake.

```json
{
  "unit": "u_fire_attacker_01",
  "fps": 24,
  "pivot": [192, 344],
  "actions": {
    "skill": {
      "frames": 20,
      "loop": false,
      "hits": [9],
      "effects": [{ "frame": 7, "id": "fx_fire_slash_m", "at": "weapon" }]
    }
  }
}
```

##### 15.7 The art gate and the fallbacks

One Ascended attacker, one supporter and one boss are made completely, put in a real fight, and judged on a phone.

**It passes if** the founder says yes; at least 7 of 10 GS or gacha players, asked without being told how it was made, rate it "as good as or better than the games I play"; and a second unit can be made with half the manual fixes of the first.

| If it fails | Do this |
|---|---|
| A. Only attacks look weak | Shorten body motion further and move more into effects |
| B. The character changes between clips | Make a 3D model with AI, rig it, animate it, and render it to frames in our style. Very steady, less painted |
| C. Idles and loops wobble | Split the still into layers and move them on bones for idle and move only. Spine data needs a Spine licence |
| D. All of the above fail | Pay an artist for the master unit and for clean-up only. Bring the founder one priced option |

**Cost guide, an estimate and not a quote:** 12 to 13 clips, 3 tries each, at the Higgsfield prices one guide lists (about 30 credits per short clip, about $1 for 16 credits) is roughly $70 a unit before stills. Log the true cost of the first unit and use that.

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

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode first. Community bridges are a fallback.
