## T-078 From the map to the result

**User:** Finds a fight in three taps and sees what he won

**Lane:** parallel

**Read:** This file, `docs/REFERENCE_TOUR.md` (the measures) and the recording it names, at the seconds of these screens. Spec 5, 6.10, 10, 11.2 and 12.2. Rulings that apply:

- R59: The build of every screen follows the recording one to one, the pictures are ours
- R58: One plain look now. The look itself comes in T-076
- R28, R30: Look, never copy. The reference stays outside the repo
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity runs after the merge

**Borrows:** Parts and tokens of T-040, the net code of T-007

**Owns:** `client/Assets/Game/Quests/` `client/Assets/Game/Results/`

**Stays out of:** `client/Assets/Game/BattleOverlay/`, `client/Assets/Game/Menu/`

**Blocked by:** T-021, T-055, T-077

**Done when:**
1. Map, chapter, stage list, Exploring with its tabs, stage details, alone or together, Prepare: all from the config → `QuestScreenTests.TheWholeWay`
2. NEW, COMPLETE, goals, energy, days left and counts are the server's → `QuestScreenTests.States`
3. Too little energy: the sheet with the items, then on from the same place → `QuestScreenTests.NotEnoughEnergy`
4. Prepare: team, equipment, Auto, Battle. Two taps from the stage to the fight → `PrepareTests.TwoTaps`
5. Result 1, result 2 with chests, details with four tabs, Again. A tap ends every running up → `ResultTests.Pages`
6. An answer that got lost and a second login show the same result once → `ResultTests.LostAnswer`
7. Captures, each beside its second of the recording, outside the repo: every part has its partner in the same place, and no picture, frame or word is theirs → `client/Assets/Game/Quests/README.md`

**Must-hold:** none

**Notes:** Texts in a file of its own, see T-077. The map is a plain painted-looking stand-in until T-076. Everything of value is decided by the server; the screen asks and shows (law 1). Words only from `/strings`. A feature that is switched off or not unlocked says so in the words of the server. A thing of the recording that we do not have gets no button, its place stays free. Two parts: the quests first, the result (5 and 6) after T-021. Also touched: `UiKit/Logic/Parts.cs` (a stage row without goals) and its line in `gallery.json`, `UiKit/Preview~/pictures.mjs` with five pictures of the map and the arrow `icon_before` in `Assets/Art/UiKit`, `Home/HomeFeature.cs` and `HomeSceneTests.cs` (the stand-in for Quests went, its way into the fight is `QuestSceneTests.FromHomeIntoTheFightAndBack`), one line of `Menu/README.md`, `ProjectRulesTests` (nothing may stand twice in an .asmdef). Second part: `MenuPlaces.First` and one line of `MenuDesk.Start` (a result comes before the page where the player was), `BattleOverlayFeature.Ended` and its use in `OverlayScreen`, `MenuDesk.ChangeAsync(later)` with `MessagePopUp(back)` (Later beside Retry), `MenuPage.GoesBack` (the back gesture), the known gap in `server/Game.Server/Battles/README.md`.
