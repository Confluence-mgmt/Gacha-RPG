Mode: away
Heartbeat: 2026-12-27T03:43Z | PR 146 is ready for its review
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- R65: with more than five pull requests open, nothing new starts; first finish and merge. Then next up, one per free place (small follow-ups of T-087: stones into the mark of a unit, `mostBreaksAtOnce` in growth.json; of T-093: `[Check]` found by reflection in every file, conflicts.sh goes on after a branch it cannot try, `--prune`, `core.quotePath=false`): T-098 after T-029, T-096 free, then T-069 after T-088. Whichever of T-029 and T-092 merges second adds "Game.Effects" to Game.Resume.Tests.asmdef (guard, red together) Before 26 April 2027 new events are needed (ticket with the launch dates); economy README says 84% for 438 crystals, it is 83%. T-100 after T-090 and T-092, T-101 after T-090 and T-099. Word filter later (review of T-096): a harmless word may begin at a big letter; an accented harmless word matches exactly (town, es.txt 25); letter and digit as one run (`HasBadWord`); plural of the French pair in `[inside]`; `NoTextIsSlow`: space + sharp s takes 363,200 steps, give it and `s 5 ` the limit 500,000. T-090 later: a place that hangs for ever keeps the save button off until the app is started again; harness for the Java tests of T-100 in `/tmp/gacha-T-090-reviewer/java`.
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| (second round by a7b65878f221bd8f3 runs since 03:32Z on 71aed1e, green) T-029 effects for five elements (PR 130): 4c08bee refused: too much flashing in co-op with cut-ins off (also short cut-ins on main); repair with ONE budget for all light, wider tests, honest measure of cover, spray tested. Second round by a7b65878f221bd8f3; after two rounds the orchestrator decides. Judge: docs/style/judge.md | worker | - | claude/T-029-effects | ../Gacha-RPG-T-029 |
| T-030 Kaeda: brief, eight designs in words, trial prepared (9a12616, first eight pictures 0.48 USD); fal.ai key is there since 27 December 01:15Z (25 USD, top-up off; the go: under 20 USD in all, report the cost). Eight designs made (0.48 USD by list price, 54f5195), shown to the person; they look like a western comic, so four heroic versions (1, 2, 4, 5) are made from the budgeted second round, round one refused by the person ("none fits": wants the anime look and archetypes of the reference game, R69), round two better; PICKED: 2b is the style of the game and the heroine of the trial (R70). The three finishes were SHOWN at 02:33Z (kaeda/finishes_*.png): A coarse 62, B ours 104, C smooth; PICKED: B (R75). Now the style is frozen in art-src/style.md, then the pose trial with ways A and C, way B runs since 03:08Z within the 40 free trial generations (key works, 0 dollars credit; 13 left, stopped). Tank still 146 rows and face points in 810af82, APPROVED by the person ("Tank is perfect"); ledger 7.07 of 20; moving comparison of A, B, C comes next. All ten key pictures are drawn and shown (first_ten.jpg, 2.28 of 20 dollars), u05 loses her bell. Pixel figures need whole-number scale: B exactly 2x = 208, A 3x = 186. Tank drawn anew (key_b3 barrel mace, key_b2_giant spiked ball): answer: keep the man, NO weapon, one massive shield, bare fist (kaeda_b4.jpg is coming); 1.38 of 20 dollars spent | waits | claude/T-030-kaeda | `/home/user/Gacha-RPG-T-030` | prepared without tools of T-094 on main: only text files |
| (Home and Battle APPROVED by the person apart from the tank: portrait cut off, body too small, R77; 1.59 of 4 dollars; then tests, contrast, judge, PR) T-076 painted look of the menus (R72): ae3b3f273b87c19ae builds, at most 4 dollars; PICKED: direction A (R74); no proposal B, no bells, Summon is a portal. New Home, then Battle, then a fresh judge, then the PR. After it T-136 (portal, no bells). T-128 (words for the ten kits, first-ten.md) starts with the next free place. | worker | - | claude/T-076-look | ../Gacha-RPG-T-076 |
| Main red in Unity (run 52042476102, 893871a): PrepareTests.ALostStartAndAMovedClock(25) and AStageThatTheAppDoesNotKnow, from T-092; a1819a504d5745124 repairs on claude/T-092-unity since 03:10Z | worker | - | - | - |
| Campaign for "Fragments of Infinity" (R78): plan of 40 worlds in 7 arcs is written (scratchpad/campaign/CAMPAIGN.md, research.md), short PDF SENT to the person at 03:55Z, WAITING for the yes. After it: docs/CAMPAIGN.md (no names of the reference), ruling, tickets: names and lines of chapters 1 to 3, four boss skills and balance, art of chapter 1 | orchestrator | - | - | - |
| Power over the years (R79): ab68824a3d5280673 studies the tiers and the newest Japanese layer of the reference (scratchpad/creep/gs.md), a1630a76624505b09 how the industry paces and measures power creep (creep/industry.md); both since 04:00Z. Then one planner writes the plan (docs/POWER_PLAN.md: tiers, budget per kit, pace per year, measures with alarms, checks in tools/balance, changes to config, spec, banners, T-134) | general-purpose | - | - | - |
| T-082 raid page: PR 146 7be2f0a is READY, review by a1f56d52bd3acc4ad with the next free place. The rest (now on claude/T-082-raid-fight): a92274ed99fd9785a builds: seven layout faults of the rooms (Unity run 52042476102), follow-ups of the review of 144 (7 s, four tests), RoomScreens to MenuPage.Stands once PR 145 is on main, then the raid with a view that shows a fight run by the server (steps fed by the server, joining in the middle, only own units, hash, end into the room); may change Fight.cs, FightOrder.cs, BattleScreen.cs, OverlayScreen.cs, Tally.cs and ImpactScreen.cs (one line each); fights without an outside source stay the same tick for tick; T-092 never saves a server fight | worker | a92274ed99fd9785a | claude/T-082-raid-page | ../Gacha-RPG-T-082 |
| T-101 pages left by going forward (Auto equip) . BUILT: PR 145 c274b75 green; APPROVED at c274b75, merging since 03:36Z; then T-138 (builder a77a67e4e95a92609) | reviewer | - | claude/T-101-forward-pages | ../Gacha-RPG-T-101 |
| T-102 (to add after the review: install-unity.sh downloads again when the transfer breaks off, run 52049587418 of c3260d6 died so before the licence; that run is not repeated, the next merge covers it) full test of the app: leftovers of T-099 (Unity run 52033097809 of 037f55b: ALL GREEN for the first time, 96 screens, 288 pictures in 857 s) . BUILT: PR 141 e5cd1b2 green; review by aa978304c3a2d7ef4 runs since 02:58Z (look at TuplesOfOtherKindsAreFoundBeforeTheMerge, changed) | reviewer | - | claude/T-102-check-leftovers | ../Gacha-RPG-T-102 |
| T-116 link an account and get it back on a new phone: server (first of T-103 to T-127) BUILT: PR 143 faf0876 green; strict review: first fresh agent runs since 02:45Z, second with the next free place (they judge: FeatureTests list for SignInService, a secret stored in part goes unnoticed, trigger on logins) | worker | - | claude/T-116-linking | ../Gacha-RPG-T-116 |
| T-088 raids hold on a bad line (PR 135): a8c9886 repaired, green, 0 broken connections in 299 min with 4 to 5% loss (13 before); second look by a67d0c0b7c3308067 (server, new: two signs of life) runs; bots APPROVED at a8c9886 (three small gaps of the judge for later: InHole ends at hole.To, compare the number of inputs, test with two slots off); server REFUSED only for two tests (race in ASteadyLineOfOneAndAHalfSecondsIsNeverCut, no test for IsQuiet) and a small seat time; abbd84627ed27c8bf repairs, a67d0c0b7c3308067 looks at the new lines only, then merge, then T-069 | reviewer | - | claude/T-088-bad-lines | ../Gacha-RPG-T-088 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-139 |
| Ruling | R80 |
| Migration | 0027 (0024 is T-104, 0025 is T-116, 0026 is T-105) |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | the person picks one of three finishes (when they are made); later the PixelLab key for way B |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
