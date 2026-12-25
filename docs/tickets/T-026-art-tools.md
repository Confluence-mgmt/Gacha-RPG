## T-026 Art tools: clips from approved stills

**User:** (Builders) Makes a character without hand work

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.3, 15.4, 15.8 and the laws are copied below. Rulings that apply:

- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** Agent Sprite Forge (MIT), one fixed commit. Read its LICENSE file first

**Owns:** `tools/art/forge/` `tools/art/jobs/` `scripts/check.d/60-art.sh`

**Stays out of:** `tools/art/post/` (T-027)

**Blocked by:** none

**Done when:**
1. The fixed commit and its licence are recorded → `docs/BORROWED.md row, handed to the orchestrator`
2. One job file describes one action and runs with a pretend provider, no key needed → `art_job_runs_offline`
3. Each job writes tool, model, prompt, date, terms and true cost into `asset.json` → `asset_record_written`
4. A budget for each unit stops the next job when it is used up → `art_budget_stops`
5. A prompt or reference that names or contains a GS thing is refused → `art_refuses_gs_reference`
6. At most three tries for one action, then it says "simplify" → `art_three_tries`

**Must-hold:** 2

**Notes:** fal.ai is the first provider (`FAL_KEY`). Its terms give no express commercial grant for results, so also read and save the terms of the exact model used. Its README says it was not tried on phones and has not been tried on walks and idles in the pixel path: test those first.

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

##### 15.8 Ownership and honesty

- In the US, purely AI-generated images get no copyright protection. Anyone could copy them. Human choices and edits can be protected. So keep records: designs rejected, edits made, who chose what. The repo holds one `asset.json` per asset.
- Register the final game name and main character names as trademarks before launch. A lawyer does this.
- Use paid plans whose terms allow commercial games. Save a copy of the terms on the day of use.
- Some gacha players dislike AI art, and careless AI art has hurt trust in this genre. The answer is quality and honesty: never deny it, and fix every visible error before release.
