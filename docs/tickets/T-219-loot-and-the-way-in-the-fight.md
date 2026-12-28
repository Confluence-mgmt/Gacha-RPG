## T-219 Loot, the way, and clear numbers in the fight

**User:** I see what I win and how far I am, and I can read every number

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md` (battle), `client/Assets/Game/BattleOverlay/README.md`

**Borrows:** What is there: the kit, the players, the pictures we own

**Owns:** `client/Assets/Game/BattleOverlay/`

**Stays out of:** any purchase, the server's rules, the Unity picture list and its limits

**Blocked by:** T-208

**Done when:**
1. Chests, crystals and gold are counted at the top while they drop, and show only what the server gives
2. Between waves the way line from start to last battle with the mark moving on
3. `NothingCoversANumber`: names of abilities, words such as "Weak" and numbers never cover each other in a full fight of four against four -> a test on played fights
4. Two fresh blind judges: at least 12 of 14

**Must-hold:** 1, 3

**Notes:** Measured: coins stream .6 s, the counter runs 1 to 1.3 s, chests lie about 1 s and fly .4 s with a ring (film 160.5 to 162.5). The client may not know the loot during the fight: if so, the server tells it with the start of the fight or the counters show only what is certain; never more than the server gives. Free. The Arts Chain gives way where its README says so. From round 1 of the test team.

From the review of T-214: the Auto button lies over the healer and labels lie over names of enemies: both belong here. The place itself needs tests that fail without the shadow of a figure or a foot, with a giant that floats or sinks, with a moved horizon and with a card of 0 s; after a pause during the black card it must not go black a second time; on automatic repeats the card is short or left out.

Left over from T-208: MAX needs more air between links and bar, the gems are still small, the time bar needs a sign (hourglass or word) so that nobody takes it for a second timer beside the ring. Fresh judges give the Arts Chain counter at least 12 of 14.
