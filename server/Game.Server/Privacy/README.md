# Privacy

Spec 18.4 and ruling R46: age band, countries, the monthly limit, export and deletion. This is a build list, a lawyer looks at it before launch.

- `AccessTable`, `AgeBook`, `RegionBook`, `SpendingBook`, `DeletionBook`: the pure rules, no clock and no database.
- `PrivacyTerms`: what `regions.json` says. `From` is the one place that reads it.
- `PrivacyService`, `PrivacyStore`, `PlayersWho`: the calls, the SQL for `0015_privacy.sql`, and what is known of players right now.
- For other features: `PlayerAccess`, `PlayerSpending`, `PlayersWho` (what `Social/` asks as `IPlayersWho`), `AddPlayerTables`, `ILeavingAccount`.
- `DeletionJob`, `AccountEraser`, `DataExport`.

## Asking

`AccessTable` is the one place that says what is allowed. Ask in the same change that does the thing, at every use, and never keep the answer. `PlayerAccess` asks it with what the database has and refuses the call with the right code:

```csharp
[Asks(Feature.PaidPull)]
public async UnaryResult<PullReply> Pull(PullRequest request) => await ChangeAsync("Summon.Pull", request, async change =>
{
    await access.NeedPullAsync(change, price); // before anything is taken. PlayerAccess access, in the constructor
```

| Call | For | Question to the table |
|---|---|---|
| `NeedAsync(change, feature)` | Linking, purchases, a name of one's own | `Ask`. For anything between two players it never says yes |
| `NeedWithAsync(change, feature, others)` | Friends, guild, co-op with strangers, chat signs: everybody who is in it | `AskWith`, once for each |
| `NeedPullAsync(change, price)` | A pull for crystals | `AskPull` |

- Every call of a service or a live connection has `[Asks(...)]`, or its class has `[AsksNobody("why", nameof(...))]`. `AccessCallTests` finds one that has neither. The attribute asks nothing itself.
- **A new version of the app is not the guard, the server is.** `IPrivacyService.GetPrivacy` tells the app which doors to show.
- Whoever asks the table directly uses `answer.Allows(feature)`. Only the table can make an answer that says yes.
- A new feature gets a name in `Feature`. It is closed until the config has a row for it, and counts as between two players until it is named in `ForOneAlone`.
- The player who is refused because of the other one gets the same answer as for somebody who does not exist or who blocks. No answer, list or name may show who is a child. So nobody begins with a name: without one everybody is "Player" and six digits, whether they are a child, never chose one, or had it taken away (`PlayerNames/`).

## The values, in `regions.json`

| What | Value |
|---|---|
| Bands begin at | 13, 16, 18. Above 120 is a typing mistake. The config may only be higher |
| Purchase | from 16 (R46), and `closed` for everybody until a store is connected. This one row opens it at 13 |
| Paid pull | from 16, never lower. `closed` too, and no country is in `regions` until a lawyer has filled the list |
| All others | from 13, never lower |
| A country goes on counting | 3 days after the last sign of it |
| A higher monthly limit | after 7 days |
| Deletion | after 14 days. At once only while no login at Apple or Google opens the account (R94) |
| An export | every 24 hours (ours) |
| A device remembers the band of a deleted account | 365 days (ours) |
| Extra time for an open payment | 3 days. Both together at most 28 days (GDPR 12(3): one month) |

What has no row in `privacy.access`, or one with `closed`, is closed for everybody, and the server names each at its start (`PrivacyTerms.Missing`).

## A new table or column

Every table says what the export shows of it and what becomes of it. In the `IFeature` of its own feature:

```csharp
services.AddPlayerTables(
    PlayerTable.Removed("friend_blocks", "The players that you blocked.", ["player_id"],
        Show("blocked_at", "When you did it."),
        Hide("id", "A number that only the app needs."),
        Hide("other_id", "Another person.")) with { AlsoRemovedBy = ["other_id"] }, // else the id of a deleted player stays with others
    PlayerTable.Stays("shop_purchases", "What you bought.", "Why it stays, for the player.", ["player_id"], ...),
    PlayerTable.NotAboutPlayers("event_books", "Why not."));
```

- **Every column has a line**, but for those that hold the player. A sentence for the player, not for us.
- `Hide` everything about another person, also an id, a code, a number of theirs in a list, or a mark that tells what somebody did (blocked, did not answer). Nothing can find that for you.
- The id of another person in a row that is removed: `AlsoRemovedBy` if the row means nothing without them, `Hide(...).KeptByOthers()` if it is the record of the one who stays, such as a reward that was given once.
- `Stays` is for histories that can only be added to. Each text in one needs `NoName()`: no name and nothing typed can be in it. What a player typed or is called belongs in a table that is `Removed`.
- **A trigger that keeps rows** (open battles, paid rewards) must let them go once their player has no row in `logins`. That is the sign that the account is gone, and those rows go first. Else nobody could delete an account at once.
- Whatever is not said stops every deletion and every export with a critical line, and turns `ExportTests.AllAndOnlyMine` and `DeleteTests.EveryTable` red. These two fill each table that the database has with rows of two players, so a new one needs no test of its own there.
- **Each has an index that finds the rows of one player**, for a list of players a gin one. Otherwise one export reads the rows of everybody, and `ExportTests.NobodyReadsTheRowsOfEverybody` is red.
- **Logs** hold ids of players, never a name, a birth month or anything typed. They are not in the export and not deleted: whoever runs the server keeps them for days, not for ever.

A feature that has to do more, such as ending friendships or handing over a guild, registers an `ILeavingAccount` with `AddScoped`. `AskedAsync` runs in the change in which the player asks for the deletion, `GoesAsync` in the one that removes everything, `LosesAsync` adds to the warning.

### In five minutes, for a feature that is not on main yet

1. Join main and run `dotnet test server/Game.Server.Tests --filter "FullyQualifiedName~EveryTable|FullyQualifiedName~AllAndOnlyMine|FullyQualifiedName~EveryCallAsks"`. The messages name every table, column and call that nobody spoke for.
2. Copy `Drops/DropTables.cs` (a history, a counter) or `Social/FriendsLeave.cs` (other people in it) into your folder, write your tables, register them in your `IFeature`.
3. For each call `[Asks(Feature.X)]`, or `[AsksNobody("why", nameof(...))]` on the service.
4. Does a trigger of yours refuse a DELETE? Let it pass when no row in `logins` has that player. Does a job of yours go over players? A player who is gone still has a row in `players` and `wallet`, so take only those with a login, or that player fails every time.

A text that somebody here wrote about a player is the player's to see, and goes with the account: `Show("note", ...).Cleared()` in `Admin/AdminTables.cs`. Guilds, arena, rooms and progress write their own.

## How it works

`FriendTerms` and this folder read the same rows (`privacy.access`), so friends open at one age.

- **Age.** Only the band is saved. The request store keeps a check sum of each request, and the few months of a life could be tried out against that. So the app sends 32 random bytes with the answer (`Salt`), and nobody keeps them.
- **No way up.** An older answer than the last one is refused. The band of a deleted account is kept for its device, and that of an account for a phone that is signed out of it (`Linking/`), or deleting and starting again would be the way. The app keeps its secret after a deletion, so the next account on it is known: its first answer is made younger without a word. A new install that lost its secret is a new player to us, like a new phone.
- **What the device keeps** (`privacy_devices`): a hash of the hash of the secret, the band, and the month after the deletion. Not the moment, which is in `privacy_deletions` and would lead from the new account to the old one. For the same reason the job writes the row anew once: until then, at most `Privacy:DeletionEveryMinutes`, its `xmin` is the `gone_in` of the deletion. The log and the backups of the database know it for as long as they are kept.
- **The number of an account** is a UUIDv7: it holds the moment at which the account was made. So what stays after a deletion has no name, but it is not anonymous for somebody who knows that moment, from a picture, a mail to support or an old log. In the sense of the GDPR it is pseudonymous. A lawyer looks at whether that is enough for a ledger.
- `CorrectBySupport` is for the admin page only and is written down with who did it and why. **A correction belongs to its account and never travels:** it holds there against every phone, and neither a deletion nor signing out carries it to a device or replaces a younger band that the device remembers. So whoever loses a corrected account may need support again. What a phone or a store says, and what `privacy_devices` remembers, goes through `JoinPhone`, and `Join` is only for two states of accounts from our own database: a phone could claim any correction number.
- **Countries.** Both signs must allow it: the store's country, which the phone tells, and that of the connection. The second comes from the load balancer in a header, named in `Privacy:CountryHeader`. The balancer must overwrite what the phone sends there. Not set, or there twice: unknown, and nothing random can be bought. `SayCountry` saves both. Each paid pull and each random purchase also looks at its own connection (`ConnectionCountry`), which can close it and never open it. A refused one is not written down, because the whole change is undone.
- **Before the tap** (R51). What cannot be done now has its code in `...Refused` of the screen. A refused step brings `PrivacyRefused` in a trailer: how things are now, and for a deletion the new warning.
- **Deleting.** The call carries the warning that the player saw. If it is no longer true, it is refused and brings the new one. With a wait, the job does it when that is over, and until then `KeepAccount` takes it back. "At once" happens in the same change. With a payment under way the job waits for its end, up to the extra time.
- **After it** the row in `privacy_deletions` stays for ever, and a trigger on `requests` refuses each change for that player: a battle, a room or a job that was already on its way.
- **What stays:** the histories of wallet, crystals owed, box, pulls, wins and drops with the balances, for as long as the game runs, and the band under the hash of the device for the time in the config. Bought crystals end with the account, and a refund is a matter of the store. The page says so before the yes: the words are at `IPrivacyService.DeleteAccount`.
- **How the player learns that the job did it:** the login is gone, and the app would quietly make a new account. So it keeps `EndsAtMs` and the `PlayerId`, and asks first: `DeletionInfo.IsRunning`.
- **Left over in a friend's step:** whoever fought with the account shortly before can still ask it. The answer is "sent" as always, and a row with the old number lies there until the request runs out.
- **The job** runs on every server every `Privacy:DeletionEveryMinutes`. An account that fails is a critical line, and the others go on.
- **The time.** A server whose clock is off by more than `Game:MostSecondsApart` (R47) changes nothing: `ChangeHandler` looks at it for every change, and the job for itself.
- **The export** is one JSON file, made in the change that asks for it, kept until the next one may be made and loaded in parts. One server writes `Privacy:ExportsAtOnce` at a time.

## For later

- **Money (Phase 7):** `PlayerSpending.StartAsync` before the store is asked, `WaitsAsync` when the store waits for cash or a parent, `PaidAsync` for every payment, `CancelAsync`, `RefundAsync`. A refund that arrives before its payment gives `UnknownPurchase`: keep the notice and play it again, or the money stays counted. Whether an item is random is what the shop config says, never the phone.
- **Linking:** ask `Feature.Linking`. An account that a login opens goes only after the wait, whatever anybody proves, and all its phones get news: `LinkEnding/README.md`. An account and a device that are joined: `AgeState.Join`.
- **The web:** Google wants a page on which a deletion can be asked for without the app.
