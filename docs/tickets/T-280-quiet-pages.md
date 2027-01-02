## T-280 Quiet pages are full, and a button says when it rests

**User:** As a new player I never stand before an empty page, where I choose material I see what it is, and a button that does not hear me looks like one

**Lane:** serial

**Read:** This file, rulings R59, R85, R120, `client/Assets/Game/Menu/README.md`, `client/Assets/Game/Units/README.md`

**Borrows:** `LeadsTo`, `EmptyEnd` and the rows that get higher (T-273), the picture of the first place of the story, the houses of the town, the words of the bag about each thing. Nothing is bought, downloaded or painted

**Owns:** `client/Assets/Game/Units/Logic/MaterialPage.cs`, `client/Assets/Game/Units/Logic/GrowPage.cs`, `client/Dotnet/Tests/QuietPagesTests.cs`, `docs/pictures/T-280/`

**Stays out of:** `RoomScreens/`, `TownPage`, `TeamStrip`, `PersonalDataPage`, `UnitPage`, `ResultPage` (T-279), rules, server

**Blocked by:** T-245, T-273, T-279

**Done when:**
1. The button that pays is dull as long as it does not hear: in the show, and for half a second after each tap of a quick series. What is dull never pays, and what is gold pays at the first tap; on a slow line it stays gold until the answer is there, and a second tap in between pays nothing more -> `GrowScreenTests.TheButtonShowsThatItRests`, `GrowScreenTests.TheButtonIsGoldAgainByItself`, `GrowScreenTests.ASeriesOfTapsPaysOnce`
2. Nothing is open yet, no event runs and the lists are short: on five glasses, also with the largest words, at most a quarter of a page is free at its foot -> `QuietPagesTests.ANewPlayerSeesNoEmptyPage`, `QuietPagesTests.NoLengthOfAListLeavesAHole`. Only with one friend a third may be free: boxes there lost with the judges, and a line won
3. Between the cards of the material and the foot of their page lies no hole -> `QuietPagesTests.NoHoleWhereOneChoosesMaterial`
4. A hero too large for a banner that has grown, and the banner of a place pulled long, each turn a test red -> `BannerArtTests.TheHeroOfAGrownBannerIsNotTooLarge`, `BannerArtTests.TheBannerOfAPlaceIsNotPulled`
5. A guild without a free place is dull and says "Full" -> `SocialScreenTests.AFullGuildIsSeen`
6. A picture that is shown larger keeps whole what one knows it by: the tools, the lantern, the fists, the face, the gate -> `QuietPagesTests.ALargerPictureKeepsItsMainPart`
7. Before and after on a small phone, a tall one and a tablet, seen by a blind judge: `docs/pictures/T-280/`

**Must-hold:** 1

**Notes:**
- Found by the reviews of PR 414 and PR 427.
- Why the pages were empty: a banner under a short list leads only to what is open. Before the missions, the raid and the rooms are open there was none. Each page now fills itself with what belongs to it: free places among heroes and equipment, a line for friends and guilds that says how there get to be more, the own house of the alchemist and the shrine. Only Exploring without an event leads to the story, which is never closed. The lists of units had no banner at all.
- The pages that other tests write down are those of a player who has everything, so none of them could show it.
- A blind judge turned down the first try, a banner to the story on each of these pages: "fill them with something that belongs to that page, not with the same story banner everywhere".
- The stages of the story get no banner to the story: one sees more of their place instead.
- `EmptyEnd` cannot see the hole on the material page, because the bar with plus and minus stands under it. There stands now what was tapped last, with its name and what it is for.
