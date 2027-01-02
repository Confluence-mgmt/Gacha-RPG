## T-284 Every stage is a fight of its own

**User:** Each stage shows me something new, so I want to see the next one

**Lane:** serial

**Read:** This file, `docs/tickets/T-058-stages-and-first-session.md`, `docs/tickets/T-267-new-player-finds-something.md`, `docs/pictures/T-254/seventh-build/` on `claude/T-254-first-play`, R117

**Borrows:** The five kinds of enemies we own (hound, mage, shield, knight, captain) in fire, water and earth, hounds of light and dark. No new drawing

**Owns:** `config/stages.json`, `config/enemies.json`, `config/story.json`, `tools/balance/Game.Balance.Tests/StoryBalanceTests.cs`

**Stays out of:** rewards, energy, XP, prices, the rules of the fight, `client/Assets/Game/Impact/`, pictures of places (T-285)

**Blocked by:** T-267

**Done when:**
1. In the story no two stages in a row have the same fight, and within a chapter no two have the same kinds, number, order and places of enemies in all their battles -> `StagesTests.NoTwoFightsOfAChapterAreTheSame`
2. Each stage has one idea a player can name in five words (two shields before three mages, a pack of five hounds, a knight from the first battle, a captain with his guard). The idea stands in a table in this file and fits what the page before the fight and the story say
3. The number of enemies in a battle differs, from one to as many as the stage can hold; nobody covers another one, nobody is cut by the edge, on all five glasses -> `StagesTests.EveryFightHasRoom`
4. What is new comes one at a time: in 1-1 to 1-3 nothing a new player does not know yet, and the lessons still work
5. As hard and as long as before: the balance of the story, the goals in time and the reward for a minute stay within their limits, none of them loosened -> `StoryBalanceTests`
6. Hard stages differ from their story stage by more than numbers
7. Who speaks is seen: in the stories of 1-4 and 1-6 Kaeda stands free of Dorrin's shield, and no speaker of any story is covered by the other one -> `StoryPlacesTests.WhoSpeaksIsSeen`
8. A robot plays 1-1 to 1-10 in the real app, and six fights side by side are told apart by a judge who knows nothing

**Must-hold:** 1, 3, 5, 7

**Notes:** Found by the robot in the seventh build, 2 January 2027: 1-3 to 1-9 are seven times the same fight with other numbers, chapters 2 and 3 alike.
