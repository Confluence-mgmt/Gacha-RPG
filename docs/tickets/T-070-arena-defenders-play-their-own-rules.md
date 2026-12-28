## T-070 Arena defenders play their own auto rules

**User:** The team that I leave to defend fights the way I set it up

**Lane:** serial

**Read:** This file, spec 12.1 and the auto rules in spec 5, `sim/README.md`, `server/Game.Server/Arena/README.md` (how `Theirs` is made). Rulings that apply:

- R11: Strict mode: a reviewer who did not write it

**Borrows:** auto rules and orbs of the sim, `SavedTeam` of T-057

**Owns:** `sim/`, `server/Game.Server/Arena/` (only how the defending side is made, and its tests)

**Stays out of:** `config/` (but `arena.rules.damageBp`), `client/`, `shared/`, all other features of the server

**Blocked by:** T-055, T-057, T-067, T-069, T-133, T-178

**Done when:**
1. A side of the sim can be a team of another player: it uses its own auto rules, all its Arts and all its items → `DefenderTests.PlaysItsOwnRules`
2. Orbs for that side follow the same rule as for the attackers → `DefenderTests.Orbs`
3. Battles without such a side are the same as before, tick for tick: no existing golden hash changes → `GoldenTests`
4. A fight that began before this change ends with the result it would have had, or the try comes back → `ArenaTests.OldFights`
5. The same fight gives the same hash on every machine, and a mirror fight (same team on both sides) is not decided by the side → `DefenderTests.Mirror`, over at least 200 seeds with a limit written in the test

6. In fair fights of the house teams an attacker on auto wins 40 to 75% with every setting of auto, one who plays by hand at most 90%, and the median fight lasts 40 to 90 s → `ShippedArenaTests.AFairFightIsOpen`; `arena.rules.damageBp` is set to what that needs

**Must-hold:** 3, 4, 6

**Notes:** Today a defending team is one wave of enemies: it uses whatever is ready, by chance, and with three items the last is left out. Spec 12.1 says "run by the auto rules". The settings are saved in the defense copies already. Ruling R64: measured in the review of T-055 part 4, an attacker with Arts On wins 98 to 100% of fair fights and one by hand 98%, because the defender is played by weaker rules. No number cures that, this ticket does. T-055 part 4 left `ShippedArenaTests` holding the attacker at 90 to 100% of the fair fights: this ticket replaces that line with its own limits.
