## T-031 Master character: Kaeda, all actions

**User:** Sees the hero fight

**Lane:** serial

**Read:** This file is enough. The spec sections 15.2, 15.3, 15.4, 15.6, 15.7, 4.2 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R66: Pixel figures 96 to 110 high, about 40 to 60 key poses edited from one still, held; the way is the one chosen in T-030. It wins over 15.3 and 15.6 below
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** T-036, T-037

**Owns:** `art-src/u01/` `art-src/units/u01/` `client/Assets/Art/Units/u01/`

**Stays out of:** `client/Assets/Game/`

**Blocked by:** T-030, T-028, T-212, T-263

**Done when:**
1. All 252 frames, filled from about 40 to 60 poses that are held as in 9.2, every script check green → `post_timing_table`
2. A reviewer who did not make it gives 8 of 10 or better in every row of 15.4 → `art-src/u01/review.md`
3. The five checks of 9.3, with the held hit pose judged as a still → `art-src/u01/review.md`
4. Portrait, icon and three cut-ins, each cut-in in three layers → `asset_records_complete`
5. True cost and number of hand fixes written down → `art-src/u01/asset.json`
6. Loads in ArtLab with no code change → `ArtImportTests.NoCodeChange`

**Must-hold:** 2

**Notes:** Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. Make idle and one attack first and stop for a look. If they fail three times, use the fallback table.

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

##### 15.2 The key lesson, and an honest limit

GS separates the **body** from the **effects**. That also suits AI. Current guides agree that AI is good at short, simple motion and still weak at long, complex attack combos. So:

- The body does one clear action: wind up, strike, recover. Under 1 second.
- The spectacle comes from effects, camera, cut-in, hit pause, shake and sound. Those are built by code and are fully in our control.

**No source proves that today's tools can match GS for a whole roster without human artists.** Phase 1 exists to prove it on one character before anything depends on it.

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

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C6 | 15.3 | No facing direction given | Battle figures are drawn **facing left**. Light comes from above and slightly in front, so a mirrored figure still looks right |

##### 9.2 Motion: the most important fix

Picture: `08_attack_timing.png`.

Video models make movement that is smooth and even. That floaty look is what gives it away. Great game animation is **uneven**: slow wind-up, almost no frames for the strike, then a held pose. Step 7 of spec 15.3 must retime every clip like this:

| Action, at 24 fps | Wind-up | Held | Smear | Hit | Held | Recover |
|---|---|---|---|---|---|---|
| basic, 12 frames | 1 to 3 | | 4 | **5** | 6 to 7 | 8 to 12 |
| skill, 20 frames | 1 to 6 | 7 | 8 | **9** | 10 to 12 | 13 to 20 |
| arts, 30 frames | 1 to 9 | 10 to 12 | 13 | **14** | 15 to 19 | 20 to 30 |

- The wind-up leans **away** from the enemy.
- The smear frame is drawn on purpose: a stretched weapon arc in the unit's color. It may look strange when paused.
- The held hit pose must read as a statue. If it does not look good as a still, the action fails.
- Hair, cloth and tails arrive 2 to 3 frames after the body.
- Idle has a personality. Two units may not share an idle.
- Heavy units use fewer, longer poses. Light units use more, shorter ones.

##### 9.3 Checks added to spec 15.4

1. Held pose judged as a still.
2. Clip watched at quarter speed: no melting, no changing costume parts, no sliding feet.
3. Clip watched in the real battle with three others on a phone: found within one second.
4. Hands, weapon and eyes checked on every frame, by looking and not by sampling.
5. Beside the master figure: a person cannot tell which was made first.

**Left over from the review of PR 155 (first part, the showcases):** a `changes` line in the record of each layer (outlines by eye, soft fill behind blade, hand and figure); a script that makes `key_2b_square` again; look in the app at the two different greens of the eyes in `showcase_true_3` and at the thin dark rim of the hand layer of `showcase_super_9` when it moves.
