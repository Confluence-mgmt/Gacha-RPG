## T-274 A win feels like a win

**User:** The end of a fight is the best moment of it: the word fills the glass, the hero who won it stands there large, and what he brought fills the page

**Lane:** serial

**Read:** R59, R85, R87, R110, R117, R120, `docs/KIT.md`, `client/Assets/Game/Results/README.md`, `client/Assets/Game/BattleOverlay/README.md`

**Borrows:** What is there: the chest show (T-223), the gold rays (T-221), the breathing of Home, our two painted places (T-214)

**Owns:** `client/Assets/Game/BattleOverlay/Logic/BigWord.cs`, `client/Assets/Game/BattleOverlay/Logic/VictoryLight.cs`, `client/Assets/Game/BattleOverlay/Logic/Signs.cs`, `client/Assets/Game/BattleOverlay/Logic/EndFlow.cs`, `client/Assets/Game/Results/`, `client/Dotnet/Tests/FilledPagesTests.cs`, `docs/pictures/T-274/`

**Stays out of:** `Hands.cs`, `Numbers.cs`, `Overlay.cs` of the overlay (T-270, T-275), `Impact/` and `BattleView/` (T-264), `Menu/` (T-273), the limits of light and flashes

**Blocked by:** T-223

**Done when:**
1. The word of a win comes letter by letter within .6 s, 80 to 85 % of the glass wide, stands 1.2 s with its rays, and leaves letter by letter
2. "Last battle" is one line, as wide, for 1.3 s, and bursts into rays
3. Result: the leading hero is at least 45 % of the glass high, breathes, and stands on the ground of the stage just won, dimmed
4. Drops: things and chests in the middle at about twice the size, the page filled, and something moves when all is at rest
5. Less than 40 % of either page is flat and dark → `FilledPagesTests`
6. A tap goes on at once, and nobody waits longer than before
7. Two fresh blind judges before and after; pictures on three sizes in `docs/pictures/T-274/`; a film of one win and one change of waves

**Must-hold:** 1, 3

**Notes:** From the first full comparison with the person's recording (orchestrator, 1 January 2027): result page 3 of 10 for look and 3 for feel, drops 3 and 4, last blow and win 4 and 4, change of waves and "last battle" 4 and 4. Theirs is 32 and 33 % flat and dark, ours 70 and 84 %. Our own shapes and letters, no copy.
