## T-232 Expedition

**User:** I send heroes away and find their chest later

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md`, R110, R112

**Borrows:** What is there; pictures and sounds a person delivers later take the place of ours without a change in code

**Owns:** `client/Assets/Game/Expedition/`, `server/Game.Server/Expedition/`, `server/Game.Server.Tests/Expedition/`, `shared/Game.Contracts/Expedition/`, `config/expedition.json`, `config/schema/expedition.schema.json`, `strings/text/expedition.en.json`

**Stays out of:** any purchase

**Blocked by:** T-216, T-226

**Done when:**
1. `ExpeditionTests.PaidOnce`: heroes who are away for some hours bring gold and material once, by the clock of the server
2. `ExpeditionTests.HeroesStayUsable`: a hero on the way can still fight
3. `ExpeditionTests.InsideTheBudget`: gives less than playing; the economy tool knows it
4. The round button on Home with its sign, in the place of the tour
5. Two fresh blind judges: at least 12 of 14, or only the artist's pictures missing

**Must-hold:** 1, 2, 3

**Notes:** Stood in the spec for after the launch; the person missed it on Home on 28 December.
