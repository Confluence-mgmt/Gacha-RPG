# Economy simulator

Lives 1,000 invented players of four types through 90 days on the config, with the rules of the server, and says in [REPORT.md](REPORT.md) what
they have and what is wrong (spec 11.5, ticket T-049).

```bash
# The shipped config. Writes REPORT.md.
dotnet run -c Release --project tools/economy/Game.Economy
# Another config, to try a change first: a copy of the folder config/, and a file for the report.
dotnet run -c Release --project tools/economy/Game.Economy /tmp/my-config /tmp/my-report.md
# The tests, as in the check.
bash scripts/check.d/65-economy.sh
```

**Write REPORT.md again** and commit it whenever you change `config/`, `players.json`, `open-findings.json`, a rule of the server that a player
notices, or this tool. The test `Repeatable` is red until you do. If the config does not change what players have, the file stays the same.

**Whoever changes what happens after a win on the server** (`BattleRewards`, `RoomEnder`) changes `Player.Win` too. Everything else is asked of the
server's own rules, but the order after a win is written down here once more.

**A new source of income** (a pass, an expedition) is one class with the interface `IIncome` in a file of its own in `Game.Economy/`. Nothing else changes: it is
found by itself, each player has one object of it, it is asked at every visit, and it hears what the missions hear (`Counted`). `Income.cs` says how, `AnotherIncomeCanBeAdded` shows it.
Then write the report again, and look at `Checks`: what it gives must still be used.

**What the player buys:** only what a unit of his can use, and never with what a unit still waits for (`Player.Buying.cs`). When nothing is wanted he plays for what a shop takes for whetstones.
Until T-145 he bought everything that he could pay, so Bond Stones piled up that nobody would have bought.

**How long growth lasts** (`TheGate`, 330 days of twelve free daily players): four heroes at the cap with 5 breaks and three best items on about day 180 to 200. About day 270 all ten are at their end. New
heroes and the level cap that rises with the chapters are what comes then; neither is in the config yet. **Four heroes at the cap come on day 20**, and the plan had guessed 45 to 90. The Giant gives one soul
for sure, the least that spec 9.4 allows, and awakening costs what it costs. With the giants at 25 energy it was day 27.

**Two sources of crystals in `config/missions.json` that are not what they seem:**

- Day 7 of the login week gives 7 crystals, and the spec says 2. The 5 more (about 21 a month) **stand in for new story and mail** (25 a month in spec
  11.3), which do not exist yet. When they do, this goes back to 2: otherwise a free player gets more than 240.
- `first_two_weeks` and `first_four_weeks` give 30 crystals each for 14 and 28 days of play, once. They bring the first month to the 600 of
  spec 11.3, at its end and not at its start. **Whoever saves all 600 has the featured unit of the first limited banner in more than 99 of 100
  cases**, without the two gifts (540) in about 91. That is wanted. The gifts change nothing in the first two weeks: the about 350 crystals that he
  has by day 7 already give it to about 3 of 4. (Counted exactly from the odds of `ba_limited_01`, 11 pulls for 50 crystals: 350 crystals 74%,
  438 84%, 540 91%, 600 99.6%, 640 all.)

**The income falls after the last event.** The last one in `config/events.json` ends on 26 April 2027. Accounts made from 5 May on get only about 520, 160 and
160 crystals in their first three months (players.json with that start, average over 7 start dates). So add the next events before that day. No test turns red by itself, because the simulator always starts at
the dates in `players.json`.

- `players.json`: how people play. All guesses, each with its reason.
- `open-findings.json`: what is known to be wrong, and what would repair it. The check is red when something new is wrong, and also when one of
  these is repaired: then take its line out. Empty since T-145.
- The limits (200 to 240 crystals a month, awakened by day 7, and so on) stand in `Game.Economy/Checks.cs`, with where they come from.
