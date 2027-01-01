## T-222 Heavy blows hold the scene

**User:** A heavy blow stops everything for a blink, and long exchanges shake

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md` (battle), `docs/ART_NORTH_STAR.md`, R63, R85, R87

**Borrows:** What is there: the kit, the players, the show of hits

**Owns:** `client/Assets/Game/Impact/Logic/HitShow.cs`, `config/impact.json`

**Stays out of:** any purchase, the rules of the fight, the server

**Blocked by:** T-179, T-217, T-239, T-257, T-258, T-264

**Done when:**
1. `HeavyBlowHoldsTheField`: the last heavy blow of Arts holds the whole field about .25 s (film .23 to .33), in the drawing only; the calculation of the fight does not change by one step
2. An ordinary blow shakes a little, a skill more; new hits prolong a shake that runs, as in long exchanges of the film
3. The comfort setting for shaking at zero means none
4. At double and triple speed the fight stays readable, and a full fight does not take noticeably longer
5. A film beside the recording outside the repo for the coordinator; the last tuning happens on a phone

**Must-hold:** 1, 3

**Notes:** Free. Film seconds 159.6, 160.0 and 169.3.
