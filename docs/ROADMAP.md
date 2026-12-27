# Roadmap

All phases come from section 20 of `docs/GACHA_RPG_SPEC.md`. The design tickets D00 to D12 of `docs/DESIGN_ADDON.md` are part of them. Work goes from one into the next without a stop.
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
| B The battle | T-018 then T-019 then T-020 then T-021 then T-023 (D01 and D04) | Serial | Joins the modules, owns the Battle scene |
| C Proof | T-052, then T-022 | T-052 after T-018 and T-043, T-022 after T-009 and T-020 | Same result on iPhone, Android and server |
| D Art tools | T-035, then T-036. T-027, then T-037, then T-028. T-038 beside them | Parallel, start in Phase 0 | D00 and D05: our own scripts only, tested with a pretend provider |
| G Look | T-039, then T-040 | Serial, as soon as T-006 opens in Unity | D02 and D03: the person picks a direction, then every part is built once |
| E Art | T-030, then T-031 with T-041 (D06), then T-032 with T-033 | Serial, then parallel | The master sets the style. T-029 effects beside it |
| F The gate | T-024, then T-034 | Serial | The person and real players judge |

**Order into main:** T-013, T-012, T-014, T-015, T-016, T-017, T-018, T-019, T-020, T-021, T-022, T-023, T-024. Art and look merge when ready: T-035, T-027, T-038, T-036, T-037, T-039, T-040 (before T-021), T-028, T-030, T-041, T-031, T-029, T-032, T-033, T-034

## Phase 2: The raid

Live rooms, reconnect, auto takeover, borrowed units, stickers.

**Design (D07):** room, waiting, co-op battle layer, results: add-on 6.6 and drawing 05. Done when a guest reaches Ready in two taps from an invite.

**Finish line:** section 13's "Done when" list passes with 4 real phones.

**Can begin early:** Room server, reconnect and 1,000 room bots can start after T-018 and T-009.

**Tickets so far:** T-059 (public matchmaking). Also: T-050, then T-051. Screens: T-082.

## Phase 3: Collection

Accounts, unit box, growth ladder, equipment, team builder, server-checked rewards.

**Design (D08):** units, unit page, growth, equipment, team on one screen: add-on 2, 5 and drawing 04. Done when the score passes on every screen.

**Finish line:** a player takes one unit from level 1 to Ascended through real screens.

**Can begin early:** Server side of units, growth and equipment can start after T-004 and T-002. Strict mode from here on.

**Tickets so far:** T-042, then T-043, then T-044 with T-045. T-052 beside them after T-018. Screens: T-077, then T-078 and T-079.

## Phase 4: Summon and economy

Banners, pity, reveal, energy, missions, mail, Luck, shop with currency, economy simulator.

**Design (D09):** banner list, banner page, and the reveal where the player rings the bell: add-on 8 and drawing 06. Done when color and ring count match the result in a 10,000-pull test. All eleven results of a 10+1 are shown (R27).

**Finish line:** the banner and economy tests pass. The founder plays 3 days on a fresh account and never wonders what to do next.

**Can begin early:** Pull roller, pity, ledger, the million-pull test and the economy simulator can start after T-004.

**Tickets so far:** T-060 (shops and events). Also: T-046, T-047 and T-048 beside T-044, all after T-043. T-055 after T-019. Then T-049. Screens: T-080, T-081.

## Phase 5: World

Story, daily stages, Giant Bosses, first session, unlocks.

**Design (D10):** Home, the five tabs as one island, quests, story scenes, missions, event skins: add-on 5.1 to 5.3, drawings 03 and 09. Done when five new people pass the three-second test.

**Finish line:** 5 new people play the first session with no help. All 5 finish it.

**Can begin early:** Story text and stage config can start after T-019.

**Tickets so far:** T-058 (stages, unlocks, first session on the server).

## Phase 6: Endgame

Weekly Raid, friends, guilds, Arena, both event templates.

**Finish line:** a guild of 8 testers completes a week.

**Can begin early:** Arena server side can start after T-022.

**Tickets so far:** T-056 (friends and guilds), T-057 (Arena), T-061 (Weekly Raid), on the server.

## Phase 7: Money and rules

Purchases, refunds, age and region rules, account link and deletion, admin page.

**Finish line:** the eight tests pass, and a real sandbox purchase and refund work on both platforms.

**Can begin early:** Can start after Phase 4 server work. Needs store accounts for the sandbox.

**Tickets so far:** T-062 (age, regions, export, deletion), T-063 (admin page), T-103 to T-127 (purchases and account links, `docs/PURCHASES_AND_LINKING.md`).

## Phase 8: Full art and sound

Starts in small steps as soon as the art gate passes and runs beside Phases 3 to 7. Everything in section 21.

**Design (D11):** interface sounds of struck metal, wood and rope, and a voice sheet for each unit: add-on 4.1 and 10. Done when the blind line test passes. Every unit passes add-on 9.

**Finish line:** no placeholder left. One more new unit goes from brief to playable in under 14 days of normal running.

**Can begin early:** Only after the art gate passes. Then runs beside Phases 3 to 7.

## Phase 9: Polish and rename

Every screen, sound, speed and memory limit. The new names. Any numbers the founder wants different from GS. Privacy policy and terms.

**Design (D12):** every screen judged again by a fresh judge, side by side, and 30 minutes of play by someone new. Done when nothing is under 14.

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

Also needed before the stores say yes, no ticket yet: a web page where a player asks for the deletion of the account without the app (Google Play), the licence notices in the menu, native speakers who read the word lists of T-091, and real dates for the first events.

**Finish line:** approved, live, and a stranger can download it, play it, pay for something, and get what they paid for.

**Can begin early:** Public. The person presses the button.

## When the person tries it

1. The app on the phone shows a value from the server (Phase 0).
2. Picks one of three directions (T-039), then approves the master character (T-030). Later also Home, Battle, Summon and Results.
3. The boss fight with real art (end of Phase 1).
4. A raid with four phones (Phase 2). Three days on a fresh account (Phase 4).
