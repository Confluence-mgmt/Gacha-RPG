## T-198 The Arts Chain is counted loudly

**User:** When we chain our Arts together, everybody sees and feels it

**Lane:** serial

**Read:** This file, spec 13.2 (Arts Chain), T-066, `client/Assets/Game/BattleOverlay/README.md`, R25, R98

**Borrows:** The sim sends `ArtsChained` since T-066 and nothing in the app reads it

**Owns:** `client/Assets/Game/BattleOverlay/`

**Stays out of:** `sim/`, painted effects (T-179)

**Blocked by:** T-188

**Done when:**
1. The count and its bonus appear big at the moment of the hit, grow with each link and go; also for a player who only watches → `ChainTests.EachLink`
2. It never covers a health bar, a warning of the boss or a button → `ChainTests.CoversNothing`
3. The film of two players shows it → report
4. Judged blind: 12 of 14 or more (R25)

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
