## T-159 The body on its path

**User:** Sees the hero leap, strike, slide back and land, never a picture that slides stiffly

**Lane:** serial

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92, `client/Assets/Game/BattleView/README.md`

**Borrows:** Frame player, `BattleLooks.Art`

**Owns:** `client/Assets/Game/Motion/Play/`

**Stays out of:** `sim/`, camera and light

**Blocked by:** T-137, T-157, T-158

**Done when:**
1. Way, height, smear, after-images, looks, shadow and tail come from the sheet, feet on whole pixels → `BodyTests.FollowsTheSheet`
2. Four heroes act at once, for every size of enemy, on three phones; nobody ends anywhere but at his place → `BodyTests.EverybodyComesHome`
3. Without a sheet a unit moves as today → `BodyTests.WithoutASheet`
4. Five moments of the film and of the app side by side → `client/Assets/Game/Motion/README.md`

**Must-hold:** 1, 2

**Notes:** The first moment at which Kaeda moves in the app: show it to the person. From T-137: `UnitTextures.cs` packs unit pictures as ASTC 6x6, which smears single art pixels: look at it with the first real figure, and pack pixel art without loss if it shows. From T-157 (its README has the way to use it): ask `play.Shows(line, out age)`, never compare `At`; ask `show.Of(i)` anew in each picture; what `show.Leaving(i)` returns is only for painted things; melee heroes walk home in the sim right after `ActionFinished`, so hold the body's place until `tail` (`play.IsFinished`); `pose: "none"` has no drawing; when a wave falls in the middle of an ability its sheet stands up to 3 s: look at it.

**From the last review of T-137, repaired here, tests first:**
- Heroes glide while they strike (`Figure.cs:99-112`, `:159`): the shift away from the waiting place goes on during a blow, up to 126 and 149 pixels. Reproduce: `h2_1`, seed 2, u06 u04 u05 u01, ticks 808 to 821: the healer glides backwards in `Basic2`. Whoever strikes keeps his ground; the arena needs an answer of its own (a plain hold makes `SidesTests` red there).
- At the start of an arena fight the hero in the middle walks up to 58 pixels backwards for about 7 ticks, then turns and charges. He should charge at once.
- Nothing tests the walk pose while stepping back, the direction, the limits 2,500 and 9,000, or that dead and waiting enemies are left out.
