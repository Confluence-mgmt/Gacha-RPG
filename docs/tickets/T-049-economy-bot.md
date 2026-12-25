## T-049 Economy simulator

**User:** The game stays fair for free players

**Lane:** serial

**Read:** This file is enough, with `server/README.md`. The spec sections 11.1, 11.2, 11.3, 11.5 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `tools/economy/` `scripts/check.d/65-economy.sh`

**Stays out of:** `server/`, `config/`, `sim/`: use them, do not change them

**Blocked by:** T-044, T-045, T-046, T-047, T-048, T-055

**Done when:**
1. 1,000 players of four types, 90 days, always the same result for the same seed, under 60 seconds → `EconomyTests.Repeatable`
2. Red when a currency can only grow → `EconomyTests.OnlyGrows`
3. Red when a free daily player cannot Awaken by day 7, or free crystals leave 200 to 240 a month → `EconomyTests.FreePlayer`
4. It uses the rules of the server, not a copy → `EconomyTests.SameRules`
5. A short report in words: what each type has on days 1, 7, 30 and 90 → `tools/economy/REPORT.md`

**Must-hold:** 5

**Notes:** Weekly Raid level 1 by day 21 needs the power curve of T-019: use its win table; leave the check out, with the reason in the report, if it is not there yet.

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

##### 11.1 Currencies at launch

| Currency | From | Spent on |
|---|---|---|
| Crystals, paid and free counted apart | Purchases, play | Pulls, continues, energy, box space |
| Gold | Everything | Growth |
| Energy | Time, items | Stages |
| Awoken Souls | Bosses, missions | Awaken, Ascend |
| Fragments and raid cores | Giant Bosses, Weekly Raid | Awaken, Ascend |
| Evolution and enhance materials | Daily stages | Evolve, equipment |
| Limit Break Stones, unit and equipment | Arena, events, tokens | Limit Break |
| Arena Medals | Arena | Arena shop |
| Dupe Tokens | Extra copies | Token shop |
| Guild Marks | Guild goals | Guild shop |
| Event currency | Events | Event shop, open 7 days after the event |

Every other GS currency waits until the feature that uses it ships.

##### 11.2 Energy

- 1 point every **3 minutes** [GS]. Cap 60 at rank 1, plus 1 per rank, up to 160. Rank up refills it.
- Story stages cost 5 to 12. Farming 10. Giant Boss 15 to 25.
- **The story is free for an account's first 7 days** [GS]. Joining co-op is always free [GS]. A failed co-op battle refunds the host.
- One refill of 60 costs 3 crystals, up to 3 a day.

##### 11.3 Free crystals

GS players estimate about 250 a month [GS]. Our steady monthly target is 220:

| Source | Per month |
|---|---|
| Daily missions, 1 a day | 30 |
| Login, 8 a week | 34 |
| Weekly missions, 5 a week | 21 |
| Two events, 30 each | 60 |
| Arena | 20 |
| Weekly Raid, 7 a week | 30 |
| New story, first clears, mail | 25 |
| **Total** | **220** |

That is 48 pulls a month, so a free player gets a featured unit about every 5 weeks on average. New accounts also earn about 600 crystals in their first 30 days.

##### 11.5 Economy test

`/tools/economy` simulates 1,000 players a day for 90 days in four types: free casual, free daily, card buyer, big spender. It fails if any currency can only grow, if a free daily player cannot Awaken a unit by day 7 or clear Weekly Raid level 1 by day 21, or if free monthly crystals leave 200 to 240.
