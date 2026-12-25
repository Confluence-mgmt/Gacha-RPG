# Roadmap

All phases come from section 20 of `docs/GACHA_RPG_SPEC.md`. Work goes from one into the next without a stop.
A finish line is closed only by the person or the real testers it names. While a gate waits, work that does not depend on it goes on (ruling R9).
Tickets for a phase are written when the phase before it runs low on free ones. Section 5 of the spec is the user's path.

## Phase 0: Foundation

Repo, checks, four scenes, config loader and validator, `Game.Sim` skeleton, server with login, a build on the founder's phone.

**Finish line:** the app opens on the founder's phone, logs in, and shows a value from the server.

**Lanes**

| Lane | Tickets | Parallel or serial | Why |
|---|---|---|---|
| A Ground | T-001 T-002 T-003 T-004 T-005 | Parallel | Separate folders |
| B App | T-006 then T-007 then T-008 | Serial | Unity project, scenes, builds. Needs the Unity licence, then Apple |
| C Cloud | T-009 | Parallel, after T-004 | Needs AWS |
| D Agent test | T-010 with T-011 | Parallel on purpose, after T-007 | The phase's own test: no shared file |

**Order into main:** T-001, T-003, T-002, T-005, T-004, T-006, T-007, T-010 with T-011, T-009, T-008

## Phase 1: The fight and the art gate

Two lanes at once.

**Finish line:** the founder plays the boss fight on his phone with real art and wants to play it again. At least 5 of 8 people who are not friends or family ask for another try. The same battle gives the same result on iPhone, Android and server.

**Lanes**

| Lane | Tickets | Parallel or serial | Why |
|---|---|---|---|
| A Rules of the fight | T-012 to T-017 | Parallel, after T-002 and T-003. No phone or account needed | One module folder each |
| B The battle | T-018 then T-019 then T-020 then T-021 then T-023 | Serial | Joins the modules, owns the Battle scene |
| C Proof | T-022 | After T-009, T-018, T-020 | Same result on iPhone, Android and server |
| D Art tools | T-025 T-026 T-027, then T-028 | Parallel, start in Phase 0 | Tested with a pretend provider first |
| E Art | T-030, T-031, then T-032 with T-033 | Serial, then parallel | The master sets the style. T-029 effects beside it |
| F The gate | T-024, then T-034 | Serial | The person and real players judge |

**Order into main:** T-013, T-012, T-014, T-015, T-016, T-017, T-018, T-019, T-020, T-021, T-022, T-023, T-024. Art merges when ready: T-027, T-026, T-025, T-028, T-030, T-031, T-029, T-032, T-033, T-034

## Phase 2: The raid

Live rooms, reconnect, auto takeover, borrowed units, stickers.

**Finish line:** section 13's "Done when" list passes with 4 real phones.

**Can begin early:** Room server, reconnect and 1,000 room bots can start after T-018 and T-009.

## Phase 3: Collection

Accounts, unit box, growth ladder, equipment, team builder, server-checked rewards.

**Finish line:** a player takes one unit from level 1 to Ascended through real screens.

**Can begin early:** Server side of units, growth and equipment can start after T-004 and T-002. Strict mode from here on.

## Phase 4: Summon and economy

Banners, pity, reveal, energy, missions, mail, Luck, shop with currency, economy simulator.

**Finish line:** the banner and economy tests pass. The founder plays 3 days on a fresh account and never wonders what to do next.

**Can begin early:** Pull roller, pity, ledger, the million-pull test and the economy simulator can start after T-004.

## Phase 5: World

Story, daily stages, Giant Bosses, first session, unlocks.

**Finish line:** 5 new people play the first session with no help. All 5 finish it.

**Can begin early:** Story text and stage config can start after T-019.

## Phase 6: Endgame

Weekly Raid, friends, guilds, Arena, both event templates.

**Finish line:** a guild of 8 testers completes a week.

**Can begin early:** Arena server side can start after T-022.

## Phase 7: Money and rules

Purchases, refunds, age and region rules, account link and deletion, admin page.

**Finish line:** the eight tests pass, and a real sandbox purchase and refund work on both platforms.

**Can begin early:** Can start after Phase 4 server work. Needs store accounts for the sandbox.

## Phase 8: Full art and sound

Starts in small steps as soon as the art gate passes and runs beside Phases 3 to 7. Everything in section 21.

**Finish line:** no placeholder left. One more new unit goes from brief to playable in under 14 days of normal running.

**Can begin early:** Only after the art gate passes. Then runs beside Phases 3 to 7.

## Phase 9: Polish and rename

Every screen, sound, speed and memory limit. The new names. Any numbers the founder wants different from GS. Privacy policy and terms.

**Finish line:** banned words test passes, budgets in 19.3 pass, and the founder signs off every screen.

**Can begin early:** Needs the final names and the lawyer.

## Phase 10: Beta

TestFlight and Google closed testing. Personal Google Play accounts created after 13 November 2023 need 12 testers for 14 days in a row.

**Finish line:** 100 or more testers, 7 days, crash-free at or above 99.5%, no open bug that loses progress or money.

**Can begin early:** Needs 100 testers.

## Phase 11: Test-market launch

Release in Canada and one lower-cost country where paid random items are allowed.

**Finish line:** day 1 return is 35% or more, day 7 is 12% or more, 85% of matched raids finish, and 1.5% of players pay by day 30. If not, fix the weakest number first. Do not buy ads yet.

**Can begin early:** Public. The person presses the button.

## Phase 12: App Store and Google Play release

Store page, screenshots from the real game, age forms, privacy answers, review notes with a test account, support address, plan for the first 6 weeks of banners and events, on-call plan.

**Finish line:** approved, live, and a stranger can download it, play it, pay for something, and get what they paid for.

**Can begin early:** Public. The person presses the button.

## When the person tries it

1. The app on the phone shows a value from the server (Phase 0).
2. Picks one of three style directions (T-025), then approves the master character (T-030).
3. The boss fight with real art (end of Phase 1).
4. A raid with four phones (Phase 2). Three days on a fresh account (Phase 4).
