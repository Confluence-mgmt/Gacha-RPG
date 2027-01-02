## T-283 Every thing shows its own picture, in every list

**User:** Whatever I get, buy or choose, I see that very thing: a hammer is a hammer, an old one looks old, and a hero has a face

**Lane:** serial

**Read:** This file, ruling R120, `client/Assets/Game/Menu/Logic/Things.cs`, `docs/tickets/T-261-painted-items.md`

**Borrows:** The pictures of T-261 and the faces of the heroes. Nothing is bought, fetched or painted

**Owns:** `client/Assets/Game/Menu/Logic/Things.cs`, `client/Dotnet/Tests/OwnPicturesTests.cs`, `client/Dotnet/Tests/HeroPagesTests.cs`, `docs/pictures/T-283/`

**Stays out of:** the kit (T-282), places and sizes of pages, rules, server

**Blocked by:** T-261, T-279

**Done when:**
1. No list shows the sign of a kind for a thing that has a picture: gifts, missions, both pages of the login rewards, drops of a stage, chests and what lies beside them, the sum of many fights, levels of the raid, a room's result, the end of an arena fight, shop and its question, choice and banner of a summon, Auto, and what flies up when something is claimed -> `OwnPicturesTests`
2. The next page that forgets it is found: by what is seen on every page (`HeroPagesTests.EveryThingIsItself`), and by what it asks for (`OwnPicturesTests.NoPageAsksForTheSignAlone`)
3. Old and polished each have their own picture in the chests, in the reveal (many and one alone) and on the hero page -> `OwnPicturesTests.ChestsAfterAFight`, `WhatASummonBrought`, `WhatAHeroWears`
4. The state of a thing is read in the cut files too -> `test_each_is_as_old_or_as_good_as_its_name_says`
5. Gifts: after a later page was claimed empty nothing is counted twice, and the mark on Home keeps the larger number until all was seen -> `HomeTests.AfterALaterPageIsEmptyItCountsAnew`, `HomeTests.TheMarkKeepsTheLargerNumberUntilAllIsSeen`
6. A picture of each changed list beside the one before: `docs/pictures/T-283/`

**Must-hold:** 1, 2

**Notes:**
- Why: `Things.Icon` answers for each weapon "a sword" and for each hero "a helmet". Pages asked it, because it always answers. Now they ask `Things.Show` (a row or a card) or `Things.Picture` (a picture), and only fifteen files may ask for the sign, each with its reason.
- In the small corner of a card stands the kind of weapon. It was a sword for all of them, also for a seal -> `OwnPicturesTests.TheCornerSaysWhichKindItIs`, `RoomScreenTests.WhatCameShowsItself`.
- "Polished Warding Seal" was wider than its room on the hero page. It has two lines now.
