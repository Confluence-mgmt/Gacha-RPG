## T-126 Age signals of the stores

**User:** Where the law asks for it, the store and not only my own word says how old I am

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.1, 2.2, 2.4; `server/Game.Server/Privacy/AgeBook.cs`, `AccessTable.cs`; spec 18.4

**Borrows:** Apple's Declared Age Range; Google's Play Age Signals

**Owns:** `client/Assets/Game/AgeSignals/`, `server/Game.Server/AgeSignals/`, `server/Game.Server.Tests/AgeSignals/`, `shared/Game.Contracts/AgeSignals/`

**Stays out of:** guessing an age, keeping a birth date

**Blocked by:** T-109, T-122, T-123, the lawyer's list of regions

**Done when:**
1. The stricter of the player's answer and the store's signal counts; an unknown signal opens nothing → `AgeSignalTests.StricterWins`
2. A parent who takes back consent (`RESCIND_CONSENT`) closes purchases and what else the lawyer names, and money already paid stays booked → `AgeSignalTests.ConsentTakenBack`
3. Only the age band is kept, not the signal → `AgeSignalTests.KeepsOnlyTheBand`
4. Regions stand in `regions.json` → `AgeSignalTests.RegionsAreConfig`

**Must-hold:** 1, 4, 5

**Notes:** Dates move quickly here (California and Brazil from January 2027): read the makers' pages again when this starts. Strict review (R11).
