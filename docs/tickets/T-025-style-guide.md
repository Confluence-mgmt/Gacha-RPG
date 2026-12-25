## T-025 Style guide with three directions

**User:** Chooses how the whole game looks

**Lane:** parallel

**Read:** This file is enough. The spec sections 14.1, 14.4, 15.1, 15.2, 15.3, 15.8 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** Study how the best games of the genre arrange things. Never their pictures

**Owns:** `docs/style/` `art-src/style/`

**Stays out of:** `client/`

**Blocked by:** none

**Done when:**
1. Three clearly different directions as real pictures side by side: one character, one battle mock-up, one menu each → `docs/style/options.md`
2. Each covers colors, type sizes, spacing, buttons, frames for each rarity, icons, motion speeds and the battle overlay → `docs/style/checklist.md`
3. Text contrast is at least 4.5 to 1 → `style_contrast_check`
4. A blind judge names no existing game or character for the chosen one → `docs/style/judge.md`
5. Every picture has an `asset.json` → `asset_records_complete`

**Must-hold:** 2

**Notes:** The menu, colors and overlay can be drawn in code now. Character pictures need the image key. The person picks one. After that the choice becomes rulings.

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

##### 14.1 Look

New and ours. Clean and modern menus around rich characters. The style guide is written in Phase 1 and approved by the founder before menu work starts. It sets colors, type sizes, spacing, buttons, frames for each rarity, icons, motion speeds, and the battle overlay.

- Battle is landscape. Menus are portrait and work with one thumb.
- Any two screens are at most 3 taps apart.
- A menu opens in under 300 ms. A battle loads in under 4 seconds.

##### 14.4 Comfort settings

Text size, reduced flashes, reduced shake, color-blind safe element shapes, battery saver at 30 frames, separate volume for music, effects and voice.

**Done when:** every screen is captured by the screenshot test on a small phone, a large phone and a tablet in all five states, and nothing overlaps or cuts off.

##### 15.1 The target

GS characters are not simple pixels and not smooth cartoons. They are detailed small figures with big heads and strong shapes, animated frame by frame with bright effects on top. Our target in one line:

> A collectible figurine painted in high-detail pixels, about 2.5 to 3 heads tall, dark colored outline, 3-step shading, readable at thumb size, exploding with light when it attacks.

It must feel as good as GS. It must not look like a GS character.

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

##### 15.8 Ownership and honesty

- In the US, purely AI-generated images get no copyright protection. Anyone could copy them. Human choices and edits can be protected. So keep records: designs rejected, edits made, who chose what. The repo holds one `asset.json` per asset.
- Register the final game name and main character names as trademarks before launch. A lawyer does this.
- Use paid plans whose terms allow commercial games. Save a copy of the terms on the day of use.
- Some gacha players dislike AI art, and careless AI art has hurt trust in this genre. The answer is quality and honesty: never deny it, and fix every visible error before release.
