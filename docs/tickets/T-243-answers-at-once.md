## T-243 The game answers at once and never stutters the first time

**User:** A tap is heard and felt at once, and the first big attack does not stutter

**Lane:** parallel

**Read:** This file, `docs/POLISH_GUIDE.md` (the 15, sound and touch, performance), spec 19.3, R85, R87, R103, R107, `client/Assets/Game/Comfort/`

**Borrows:** Unity's own ways: shader variant collections and warm-up, the Android vibrator interface

**Owns:** `client/Assets/Game/Comfort/`, `client/Assets/Game/Touch/` (new), `client/Assets/Settings/Pipeline.asset`, `client/ProjectSettings/AudioManager.asset`

**Stays out of:** how anything looks, light limits, the kit's sizes, any package that is not Unity's own

**Blocked by:** none

**Done when:**
1. Every shader and effect a fight can use is warmed up while the fight loads, behind the stage's name; a list that misses one turns a test red -> `WarmUpTests.NothingIsMissing`
2. Sound comes sooner: a smaller buffer (512), with a way back to 1024 for phones that crackle -> `SoundDelayTests.TheSmallBuffer`
3. Short vibrations for a few moments only (heavy hit, Arts ready, rare reward), off with one switch in Options, never in menus lists, never more often than a written limit -> `TouchTests.FewAndSwitchable`
4. HDR and other costs of the picture pipeline that nothing uses are switched off, and the pictures of Unity stay the same or the difference is shown -> report with pictures
5. A meter in test builds writes work for each frame (processor and graphics, middle and worst 1%) for one fight into the log, so that the first real phone gives numbers -> `FrameMeterTests.WritesOneLine`

**Must-hold:** 1, 3

**Notes:** The moments in the fight call it later: T-221, T-222 and T-223 get a one-line call, this ticket does not edit their folders. From the polish guide of 1 January 2027. Measured on no phone yet: the numbers of the guide are goals.
