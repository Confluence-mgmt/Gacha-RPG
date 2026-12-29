## T-234 What the robot found in the first days

**User:** Every button does something or says why not, and Gifts really opens everything

**Lane:** serial

**Read:** This file, PR 301 (T-213, the robot), `tools/playtest/README.md`

**Borrows:** Missions, the unit list, the enhance pages, the gifts as they are

**Owns:** `tools/playtest/Game.Playtest/Gifts.cs`, `client/Assets/Game/MenuPages/Logic/MenuPagesPlaces.cs`, `client/Assets/Game/MenuPages/Logic/GuildPlacePage.cs`

**Stays out of:** Results (T-235), Home (T-216), the fight (T-219, T-230), prices, rewards, stages

**Blocked by:** none

**Done when:**
1. Gifts also gives Waking Embers, and raises the player to the rank that opens Arena, guild and raids, by the server's own way and on the person's own computer only -> `GiftsOpenEverything`
2. The mission rows that count a day (play today, 2, 14, 28 days, 5 this week) have a GO, and it leads to the page where the day is claimed -> `EveryMissionLeadsSomewhere`
3. The guild page says "No guild begins like that" only after somebody has typed; before that it says that there is none yet and how to found one -> `NoGuildYet`
4. While choosing a hero for a team, a second copy of a hero who already stands in it is dull before the tap, with the reason -> `ADoubleIsDull`
5. "Choose an item", "Set", "Choose material", "Auto equip" and "Reset" are dull and say why when there is nothing to do -> `NoButtonIsSilent`
6. The heroes on the two Arena pages who looked like buttons and did nothing (those of the opponent before the fight, the own ones after it) only show -> `ArenaScreenTests`

**Must-hold:** 1, 2, 5

**Notes:** Found by the robot of T-213 on 28 December, each played again through the same calls.
