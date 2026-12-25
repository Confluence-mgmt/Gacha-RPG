## T-037 Retiming and pose checks (D05, part 2)

**User:** Attacks hit hard instead of floating

**Lane:** parallel

**Read:** This file is enough. The laws and the sections of the design add-on it needs are copied below. Rulings that apply:

- R24: No third-party skill, agent plugin, prompt pack or community MCP server or bridge. Ordinary well-known libraries from the official package source, pinned, are allowed
- R26: Frames count from 1: 24 frames are 1 to 24. `hits: [9]` is the ninth picture
- R21: A boss in parts is 2 or 3 normal sets, each packed by itself

**Borrows:** The published animation practice named in 9.2. OpenCV, NumPy and Pillow as they are

**Owns:** `tools/art/post/` `scripts/check.d/61-art-post.sh`

**Stays out of:** `tools/art/jobs/` (T-036, at the same time)

**Blocked by:** T-027

**Done when:**
1. Basic, skill and arts are retimed to the table in 9.2 from an evenly moving clip: wind-up, hold, smear, hit, hold, recover on exactly those frames → `post_retime_table`
2. Held frames really hold, and strike frames move the most: a clip with even speed is refused → `post_refuses_even_motion`
3. One smear frame is marked for drawing by hand or script, in the unit's color → `post_smear_frame`
4. A figure that faces right is refused, with a switch to mirror it → `post_faces_left`
5. Frames, `hits` and `effects` count from 1 everywhere, tests and README too → `post_counts_from_one`
6. A quarter-speed clip and a sheet with the held poses come out for the reviewer → `post_review_sheet`
7. Our own packing in place of rectpack and setuptools: all frames have one size, so a simple grid does it → `post_pack_format`

**Must-hold:** 2

**Notes:** T-027 counted frames from 0; the add-on counts from 1 with the same hit numbers (5, 9, 14), so the spec table and the add-on agree. True Arts and Super Arts (36 frames, hit 18) and bosses follow the same shape, scaled. Test with drawn clips.

**Levels in the add-on:** [GS] and [STD] build as written. [GS~] allow a few percent. [OURS] build it, keep the value in a token or config file.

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


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C6 | 15.3 | No facing direction given | Battle figures are drawn **facing left**. Light comes from above and slightly in front, so a mirrored figure still looks right |
| C8 | 4.2, 15.3, 15.5 | Start from Agent Sprite Forge. Try `effekseer-vfx-skill`. Community Unity bridges as a fallback | **No third-party skills, agent plugins or community MCP servers. Founder decision.** We write our own. Section 13 has the replacement for each |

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
