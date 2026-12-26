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

- `players.json`: how people play. All guesses, each with its reason.
- `open-findings.json`: what is known to be wrong, and what would repair it. The check is red when something new is wrong, and also when one of
  these is repaired: then take its line out.
- The limits (200 to 240 crystals a month, awakened by day 7, and so on) stand in `Game.Economy/Checks.cs`, with where they come from.
