## T-285 Each fight stands where the story says

**User:** When the story says a burning street, I fight in a burning street

**Lane:** serial

**Read:** This file, `docs/tickets/T-214-a-place-in-every-fight.md`, `docs/style/look2.md`, R85, R89, R114, R115, R120, R125

**Borrows:** The three layers, sizes and the cutting tool of T-214 (`client/Assets/Art/Places/Paint~/places.py`), the painted places of the pages before a fight

**Owns:** `client/Assets/Art/Places/`, `client/Assets/Game/BattleView/Logic/Places.cs`, `client/Assets/Game/BattleView/Tests/Logic/PlacesTests.cs`, `art-src/places/`, `docs/pictures/T-285/`

**Stays out of:** `config/stages.json`, `client/Assets/Game/Impact/`, `client/Assets/Game/BattleView/Logic/LightGate.cs`

**Blocked by:** T-264

**Done when:**
1. A list first: which places the story and the pages promise, how many we need at least, which a repaint of ours can give. Chapter 1 first: about four places for ten stages; then chapters 2 and 3
2. Every place has far, middle and ground layer, the same horizon and light from the same side as the two of today, and a calm field where the fighters stand: each hero and enemy is told apart from it at once, also the dark ones
3. The light gate (R85) holds on every place; a bright place is measured as its own ground -> `PlacesTests`
4. The stage's place and the picture on the page before the fight show the same spot
5. No border, no repeated piece, no writing, no person in the picture (R120)
6. Two blind judges: a finished game, 7 or more, and not the same place twice
7. Memory and loading within today's limits: one place loaded at a time

**Must-hold:** 2, 3, 5

**Notes:** Found by the robot in the seventh build: two places for the whole game, day and dusk. Only chapter 1 is bought first; the rest after it has passed the judges.
