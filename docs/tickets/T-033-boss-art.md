## T-033 Fire Giant Boss art

**User:** Faces something huge

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.3, 15.4, 15.6, 6.7, 4.2 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** T-036, T-037, the master as reference

**Owns:** `art-src/boss_fire/` `client/Assets/Art/Units/boss_fire/`

**Stays out of:** `art-src/u01/`, `art-src/u02/`

**Blocked by:** T-031, T-041

**Done when:**
1. 768 x 768 at 12 to 15 frames each second, in 2 or 3 parts if needed → `post_timing_table`
2. The 2 second warning reads clearly at phone size → `art-src/boss_fire/review.md`
3. 8 or better in every row, no existing character named → `art-src/boss_fire/review.md`

**Must-hold:** 2

**Notes:** `parts.json` has the form `{"parts":[{"set","offset","depth"}]}`, every part with the same actions and frame counts (T-028, `client/Assets/Game/FramePlayer/README.md`). The design rules 9.1, the retiming 9.2 and the five checks of 9.3 below are part of "every check". Actions: idle, move, two attacks, big attack with warning, Broken, hit, ko. Ruling R21: A boss in parts is 2 or 3 normal sets, each packed by itself (`boss_fire_body`, `boss_fire_arm`), and one small `parts.json` in the boss folder that lists them with offset and depth. All parts run on one clock. The packer needs no change. Splitting is optional (15.6).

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

##### 6.7 Break and the boss gauge

- Bosses have a **break bar** separate from health. Every action has its own break value: skills 600 to 1,800, Arts 1,000 to 3,000, True Arts 2,000 to 4,000, equipment 0 to 1,500 [GS].
- At zero the boss is **Broken for 10 seconds**, cannot act, and takes more damage. The bar then refills.
- Bosses also fill **5 orbs** over time. At 5 orbs they cast their big attack [GS]. Breaking the boss or hitting it with Paralysis, Freeze or Faint cancels the cast and empties the orbs.
- Base orb time is 5 seconds each. The big attack shows a 2-second warning.
- Some bosses take damage only while Broken, or only from one kind of damage. This is how bosses become puzzles.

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
| C8 | 4.2, 15.3, 15.5 | Start from Agent Sprite Forge. Try `effekseer-vfx-skill`. Community Unity bridges as a fallback | **No third-party skills, agent plugins or community MCP servers. Founder decision.** We write our own. Section 13 has the replacement for each |

#### 9. Characters that do not look generated

This adds to spec 15. All its steps and checks remain.

##### 9.1 Design

- **Outline test.** All 23 units as black shapes in one row at 120 px. A person who has seen each once must name at least 20. Any two that get confused are redesigned.
- **One big idea each,** taken from the unit's fighting idea, not from decoration. u01 grows stronger while the boss is Broken, so her weapon shows it. u03 spends health, so the costume shows it.
- **Quiet and busy areas.** About 70% of the figure is calm shapes, 30% carries detail. Detail sits at the face, the weapon and one more place. Even detail everywhere is the clearest sign of generated art.
- **Everything connects.** Straps go somewhere. Belts hold something. Armor could be taken off. Hands really hold the weapon.
- **Asymmetry with a reason.**
- **A range of people.** Across the roster: at least 5 body shapes, 4 age groups, 6 face types. If two heads could be swapped, one changes.
- **One light, one line.** Same light direction, line weight and number of shades as the master.
- **Words that produce sameness.** Do not use "epic", "highly detailed", "masterpiece", "trending" or artists' names in prompts. Describe shape, material, use and personality.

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

**From T-163:** add the import rule for `motion_enemy_*` with `textureShape` Texture2D (without it Unity makes a cube map, run 52260034606), and his real size in `Body`. In the dark of the Super Arts his outline stands out a little less than R91 asks (`RimAlways`).
