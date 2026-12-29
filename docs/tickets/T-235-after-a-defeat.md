## T-235 After a defeat the game shows how to grow

**User:** When I lose, I know what to do next

**Lane:** serial

**Read:** This file, PR 301 (T-213, the robot), PR 299 (the by-hand player), `client/Assets/Game/Results/README.md`

**Borrows:** The enhance page and its "Use what I have"

**Owns:** `client/Assets/Game/Results/`, `client/Assets/Game/Units/Logic/EnhancePage.cs`

**Stays out of:** stages, enemies, rewards: the first wall at 1-10 stays, the way over it gets visible

**Blocked by:** T-219, T-234

**Done when:**
1. After a defeat, with books in the bag that would raise a hero of this team, the result page offers a button that opens Enhance for the weakest hero of the team -> `ADefeatLeadsToEnhance`
2. The glowing button never leads twice into a fight that was just lost while unused books lie there -> `TheGlowDoesNotRunIntoTheWall`
3. "Use what I have" shows before the tap what it takes, and there is a way to share the books over the whole team -> `BooksForTheWholeTeam`
4. The robot of T-213, who follows only the glowing button, wins 1-10 within 3 tries in at least 9 of 10 runs -> `TheGlowingWayGetsPastTheFirstWall`
5. A fight outside the Arena that ends at 600 s says that its time was over, not only "Defeat" -> `TheTimeWasOver`

**Must-hold:** 1, 4

**Notes:** The robot, 3 new players with 8 tries each at 1-10: only the glowing button, level 5 to 7, 1 of 24 won; after sharing out the books they already held, level 9 to 15, 16 of 24; after five more fights at 1-9 as well, 24 of 24. With everything in one hero 3 of 3 lost.

**Left over from T-219's review:** with copies sold by themselves the fight counts their gold in its total, but the result page names it in a line of its own: one gold number in both places. Three faults that no test notices: a displaced item name that never goes back to its place, an Arts sum beside its own last great hit, no second try after a lost early answer.
