## T-216 Each place has its own banner

**User:** I tell chapters, events and missions apart at a glance, and the town looks like a town

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md`, `docs/tickets/test-loop.md`, R59, R106

**Borrows:** What is there: the kit, the players, the pictures we own

**Owns:** `client/Assets/Game/Quests/`, `client/Assets/Game/Town/`, `client/Assets/Game/Home/`, `client/Assets/Art/Banners/`

**Stays out of:** any purchase, the server's rules, the Unity picture list and its limits

**Blocked by:** T-189, T-210

**Done when:**
1. Chapters, stage lists, events, giants, material, training, missions and news name a picture from a closed list by their kind; no two neighbours show the same (we own land_1 to land_3, scene_raid, scene_missions, scene_exploring, scene_arena, scene_join, scene_town, the places of T-214)
2. The name stands large in the banner in the color of its element, as real text; a hero cut out at the right where one belongs to it
3. The town uses the painted town we own as its ground until its own pictures are bought; the houses to tap stand on it, no statue behind
4. Home: the banners change by themselves, the event card, the round buttons at the left; the buttons sit together as one console; the figure breathes, and heroes of the team take turns
5. "Claim all" and Back never lie on a row (Missions)
6. An id nobody knows shows plain words, never `ev_test`
7. The number of the build shows only in a test build, and not over a title
8. Two fresh blind judges on Home, chapter, exploring, missions and town: at least 12 of 14, or only painted art missing
9. The hero on Home changes in about .65 s, softly (film 6.9 to 12.6); the banners slide instead of jumping; a swipe during a change does not jump
10. Prepare shows the level of the stage
11. The login reward of the day comes up by itself on Home, once a day and never over the first session; today it is only a mark on the Menu tab, and days without a tap do not count

**Must-hold:** 3, 4, 5, 6

**Notes:** Free. Grades of the tester "Look": chapter 3, exploring 3, town 2, missions 5, Home 7 (before T-194). From round 1 of the test team. On 28 December 2026 the person compared Home with the recording and asked for what was missing there: banners of what is new at the top left, the card of the running event, the mail (news) as a button of its own beside gifts and items, and the starter missions, all in the normal state of Home and not only in a test. Pass and expedition were asked for too: T-231 and T-232, their places stay free.
