## T-028 Frame player and ArtLab

**User:** (Builders) Sees any unit moving in the app, with no code change

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.6, 4.2 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** none: 3.2 decides on our own small player

**Owns:** `client/Assets/Game/FramePlayer/` `client/Assets/Editor/ArtImport/` `client/Assets/Scenes/ArtLab.unity`

**Stays out of:** `client/Assets/Game/BattleView/` (T-020)

**Blocked by:** T-007, T-037

**Done when:**
1. Plays every action of 15.6 at 24 frames, loops where it should, fires hit and effect events on the right frame → `FramePlayerTests.TimingTable`
2. A new unit folder shows up in ArtLab with no code change → `ArtImportTests.NoCodeChange`
3. ArtLab: pick unit and action, slow motion, onion skin, dark and light ground, thumb size → `ArtLabTests.Controls`
4. ASTC 6x6, about 14 MB for each unit, warning above → `ArtImportTests.MemoryBudget`
5. Bosses of 768 px in 2 or 3 parts → `FramePlayerTests.BossParts`

**Must-hold:** none

**Notes:** Figures face left in the files. `hits` and effect frames in `animation.json` count from 1 (ruling R26). Test with the drawn clips of T-027. Ruling R21: A boss in parts is 2 or 3 normal sets, each packed by itself (`boss_fire_body`, `boss_fire_arm`), and one small `parts.json` in the boss folder that lists them with offset and depth. All parts run on one clock. The packer needs no change. Splitting is optional (15.6).

**From T-037:** `animation.json` has `smear` (the frame that gets the drawn arc) and `color`, and `loop_from` is 13 for victory. Held frames are one picture in the atlas that several frames point to.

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

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).
