## T-281 Small finds of the first play

**User:** A tap does what I saw when I tapped, and I see at once what I have and what it costs

**Lane:** serial

**Read:** This file, `client/Assets/Game/Menu/README.md`, `client/Assets/Game/SummonScreens/README.md`

**Borrows:** `LiveScreen.Press` and the walks through every page (`EveryPage`) of T-278

**Owns:** `client/Assets/Game/Menu/Logic/Haste.cs`, `client/Dotnet/Tests/SecondTapTests.cs`, `docs/pictures/T-281/`

**Stays out of:** RoomScreens, `TownPage.cs`, `TeamStrip.cs`, `PersonalDataPage.cs`, `UnitPage.cs`, `ResultPage.cs` (T-279), the lists of units, items, friends and guild and the layout of the forge page (T-280), fights

**Blocked by:** T-278

**Done when:**
1. The tap that skips never also closes what comes at a summon: he stands there long enough to be seen, and then a tap goes on -> `RevealTests.ASecondTapDoesNotRunPastHim`, `RevealTests.AQuickFingerOnSkipSeesHim`
2. The lit tab is the one whose page one is on, or none -> `MenuWayTests.OnlyTheTabOneIsOnShines`
3. Wherever something is paid with things, "You have" and "Costs" stand there with the picture of the thing, and red is what there is too little of -> `TownTests.Houses`, `ShopScreenTests.NothingIsPaidWithoutASecondTap`
4. A tap that was meant for the picture before does nothing, on every page -> `SecondTapTests`

**Must-hold:** No tap is lost that was meant: the same button again and again, two fingers on two buttons, Back on each page (`SecondTapTests.WhatWasMeantIsHeard`, and all of `LostPressTests`)

**Notes:**
- How the places of (4) were found: each tap of 2,042 tests of the menus was made a double one, and what the second would have hit was written down: 437 different pairs. Among them: a friend, then "End friendship"; "Buy" of a pack, then the price of the next pack, for real money; "Close" of any message, then whatever lay under it. One rule in the menus keeps a finger from all of them, and a test walks through every page with it.
- Why "Home" was lit: a page that a page opens belongs to the place of that one, so over Home it belonged to Home. It was so in the app too, wherever Home or a result opens a page by itself. The unit list had no lit tab when it was opened without its tab, and "Units" from there.
- Not done here, because the file is T-279's: on the page of a result a quick second tap anywhere still runs past the numbers. One line is enough: the part `Anywhere` says in `Means` whether the numbers still run.
