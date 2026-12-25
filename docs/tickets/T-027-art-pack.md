## T-027 Art tools: cut out, check, pack

**User:** (Builders) Turns clips into clean game sprites

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.3, 15.4, 15.6 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"

**Borrows:** ffmpeg, Pillow and OpenCV (check licences). An existing atlas packer

**Owns:** `tools/art/post/` `scripts/check.d/61-art-post.sh`

**Stays out of:** `tools/art/forge/` (T-026)

**Blocked by:** none

**Done when:**
1. Feet drift under 2 px, no green edge, height within 2% → `post_feet_and_edges`
2. Each script check of 15.4 catches a clip that was broken on purpose → `post_catches_each_fault`
3. Exact frame counts and hit frames of 15.6 → `post_timing_table`
4. Shared palette and fixed noise: a still region does not shimmer → `post_no_shimmer`
5. `animation.json` as in the example, with atlases → `post_pack_format`
6. A contact sheet for the reviewer → `post_contact_sheet`

**Must-hold:** 2

**Notes:** Test with clips you draw by code: moving shapes on flat green.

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
