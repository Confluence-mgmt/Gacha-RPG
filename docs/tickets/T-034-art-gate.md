## T-034 Art gate: real art in the real fight

**User:** Plays the boss fight with real art

**Lane:** serial

**Read:** This file is enough. The spec sections 15.7, 15.6, 19.3, 4.2 and the laws are copied below. Rulings that apply:

- R9: Only the person or real testers close a finish line. While a gate waits, work that does not depend on its result goes on: Phase 2 to 4 server and sim logic may start before the art gate. Mass art (Phase 8) may not. This keeps section 20's rule about unfinished gates
- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap, because per-key limits there are an enterprise feature. Every job logs its cost in its `asset.json`

**Borrows:** none

**Owns:** `client/Assets/Game/BattleArt/` `docs/playtest/art-gate.md`

**Stays out of:** `client/Assets/Game/BattleView/`

**Blocked by:** T-024, T-029, T-032, T-033, T-076

**Done when:**
1. u01, u02 and the boss replace their shapes with no change to battle code → `BattleArtTests.SwapsByConfig`
2. Under 200 MB of textures and 900 MB in all → `docs/playtest/numbers.md`
3. The battle hash did not change → `BattleViewTests.SameHashAsHeadless`
4. The sheet for 10 players is ready and never says how the art was made → `docs/playtest/art-gate.md`

**Must-hold:** 2, 3

**Notes:** The gate is closed by people only: the person says yes, and at least 7 of 10 players rate it as good as or better than what they play. A model never counts as one of them. u04 and u05 stay shapes, or use simple stand-ins that are named as such.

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

##### 19.3 Budgets

| Thing | Limit |
|---|---|
| Oldest supported | iOS 16, iPhone 11. Android 10, 4 GB memory |
| Frame rate | 60 on iPhone 12 and mid-range Android. 30 minimum on the oldest |
| Memory in battle | 900 MB |
| First download | 250 MB. Other art streams later |
| Cold start to Home | 8 seconds |
| Crash-free sessions | 99.5% |
| Battery | Under 15% per hour on iPhone 12 |

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).
