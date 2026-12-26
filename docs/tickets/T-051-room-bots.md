## T-051 A thousand rooms of bots

**User:** Raids hold up when many play

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 13.4, 19.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `tools/roombots/` `scripts/check.d/66-roombots.sh`

**Stays out of:** `server/`, `config/`, `sim/`: use them, do not change them

**Blocked by:** T-050

**Done when:**
1. 1,000 rooms with random delay, loss and quitting: 95% or more finish → `RoomBots.ThousandRooms`
2. No room stays open for ever, no memory grows after they close → `RoomBots.NothingLeftOver`
3. Every finished room has one hash on all sides → `RoomBots.OneTruth`
4. The report says how many rooms one server of the planned size holds → `tools/roombots/REPORT.md`

**Must-hold:** 3

**Notes:** A small run of 20 rooms goes into the check, under 20 seconds. The thousand are a separate command.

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

##### 13.4 Disconnects

| Case | Result |
|---|---|
| Lost connection | Auto rules take over after 3 s. The player can return for the whole battle and still gets rewards |
| Player leaves on purpose | Auto takes over. No reward for that player |
| Host leaves | Nothing breaks. "Host" only means who paid and whose Luck counts most. Both are locked at the start |
| No input at all from a player | Full rewards 3 times a day, then half |
| Server restarts | Room closes, energy refunded, apology text |

##### 19.2 Bots

- **Balance bot:** plays every stage with three team types and reports time and win rate.
- **Player bot:** goes through the first 7 days using only server calls.
- **Room bots:** 1,000 co-op rooms with random delay, loss and quitting.
- **Banner bot:** 1,000,000 pulls.

#### 23. Edge cases that apply

**Co-op.** Two players take the last seat: one gets it, one sees the list again. Same account on two phones: the newest wins and the old one closes. Different app versions: cannot join, with a clear update message. A player's unit is changed elsewhere during the fight: the fight uses the saved copy.

## Review, round 1 (7e35d5c refused)

The comparison of hashes, "finished" and "left out" are sound, and there is no leak in `server/Rooms`. To repair:

1. HIGH: the check is red at random (1 of 6 on healthy code): `HeapOnce` weighs a cold server (`WarmUp = 0`). Warm up, or judge only watched objects and counts in the check and the heap in warmed runs. Do not just raise the number
2. HIGH: the outcome of the phone's own fight is never compared with what the server says and stores. `LiveRoom.Over` always "Lost" stayed green. Compare all three, and let the check have at least one raid that is won
3. HIGH: taps that are all refused, or accepted and dropped, stay green. Each accepted tap must come back in `OnSteps` (not when the connection broke or in the last tick), and the share of refused ones gets a limit
4. MEDIUM: 13.4 is played but not judged. Check: auto about 3 s after a loss and at once after leaving; what is stored for whoever left; some taps sent twice with one id count once
5. MEDIUM: broken connections that nobody planned get a written limit for each phone and minute
6. MEDIUM: README says the log stands in `room_fights`, and it does not. On a truth fault the bots write setup, seed and received inputs into `--folder`
7. LOW: a test of `Phone` with one wrong hash; `Path.GetFullPath` for `--folder`; a time limit in `Child.AskAsync`; `Pay.cs` is empty, so rewards and energy are not judged: do it, now that T-055 has stages with drops on main
8. README: about 800 rooms a core is by processor time and not reached, one loop gave out near 590; open are 1,000 at once, TLS and load balancer. Run the thousand once more on the final commit

Break scripts: `rev51/` in the scratchpad of the session, if it still exists.
