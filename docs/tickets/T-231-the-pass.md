## T-231 The pass

**User:** There is a pass with a free and a paid row, and I see on Home how far I am

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md`, R110, R112

**Borrows:** What is there; pictures and sounds a person delivers later take the place of ours without a change in code

**Owns:** `client/Assets/Game/Pass/`, `server/Game.Server/Pass/`, `server/Game.Server.Tests/Pass/`, `shared/Game.Contracts/Pass/`, `config/pass.json`, `config/schema/pass.schema.json`, `strings/text/pass.en.json`

**Stays out of:** any purchase

**Blocked by:** T-216, T-226

**Done when:**
1. `PassTests.EachStepOnce`: a season with a beginning and an end, points from missions we have, a free and a paid row, each reward once, also in a storm of taps and after a restart
2. `PassTests.PaidRowClosed`: the paid row can be seen, but not bought before the shop opens (T-127); its price stands in no picture
3. `PassTests.InsideTheBudget`: what it gives lies inside the crystal budget of the spec; the economy tool knows it
4. The round button on Home with the sign when something is to be taken, in the place of the tour
5. Two fresh blind judges: at least 12 of 14, or only the artist's pictures missing

**Must-hold:** 1, 2, 3

**Notes:** Stood in the spec for after the launch; the person asked for it on 28 December. No power that only money gives (the laws on paid things hold).
