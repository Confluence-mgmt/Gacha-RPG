# Privacy

Spec 18.4 and ruling R46: age band, countries, the monthly limit, export and deletion. This is a build list, a lawyer looks at it before launch.

- `AccessTable`, `AgeBook`, `RegionBook`, `SpendingBook`, `DeletionBook`: the pure rules, no clock and no database.
- `PrivacyTerms`: what the config says. The one place to change with T-055.
- `PrivacyService`, `PrivacyStore`, `PlayersWho`: the calls, the SQL for `0015_privacy.sql`, and what is known of players right now.
- For other features: `PlayerAccess`, `PlayerSpending`, `AddPlayerTables`, `ILeavingAccount`.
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
- The player who is refused because of the other one gets the same answer as for somebody who does not exist or who blocks. No answer, list or name may show who is a child, so everybody starts with a made-up name.

## Sample values, until the config has them

| What | Value |
|---|---|
| Bands begin at | 13, 16, 18. Above 120 is a typing mistake. The config may only be higher |
| Purchase | from 16 (R46). This one row opens it at 13 |
| Paid pull | from 16, never lower |
| All others | from 13, never lower |
| A country goes on counting | 3 days after the last sign of it |
| A higher monthly limit | after 7 days |
| Deletion | after 14 days, or at once |
| Extra time for an open payment | 3 days. Both together at most 28 days (GDPR 12(3): one month) |

Until T-055 has added them, everything that needs one is closed, and the server names each at its start (`PrivacyTerms.Missing`). Also missing: how often an export can be made, and how long a device remembers the band of a deleted account.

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
- **Logs** hold ids of players, never a name, a birth month or anything typed. They are not in the export and not deleted: whoever runs the server keeps them for days, not for ever.

A feature that has to do more, such as ending friendships or handing over a guild, registers an `ILeavingAccount` with `AddScoped`. `AskedAsync` runs in the change in which the player asks for the deletion, `GoesAsync` in the one that removes everything, `LosesAsync` adds to the warning.

## When friends are on main (T-056)

1. `PlayersWho : IPlayersWho`, and `services.AddScoped<IPlayersWho>(s => s.GetRequiredService<PlayersWho>())` in `PrivacyFeature`. The signature is the same already.
2. `FriendTerms.Access` is the `AccessTable` from the services, or there are two tables.
3. In `Social/`: an `ILeavingAccount` with `Ends => ILeavingAccount.Friendships` whose `AskedAsync` calls `PlayerFriends.AccountLeavesAsync(change)`, and an entry for each table. It then runs in the change that saves the start of the deletion, and ends friendships, requests and codes for good, also if the player keeps the account. Blocks stay. As soon as there is a table `friendships`, no account can be deleted without it. Until then each deletion writes a warning to the log.
4. The row in `logins` is removed first, before every other table (`PlayerTablesNow.InOrderOfRemoval`). The triggers of `0010_friends.sql` take it as the sign that the account lives, and refuse to let go of paid rows before that.
5. The page of the deletion says before the yes that friends are gone for good. The words are in `Social/README.md`.

## When battles are on main (T-052)

The trigger `guard_old_battles` of `0009_battles.sql` keeps battles that are open or younger than 7 days, so nobody who played this week could delete an account. The branch `claude/T-062-battles` has the rest of this ticket for that: the guard lets them go once no login is left, the entries for `battles` and `config_contents`, the calls, and a test with a battle of today. Whichever is merged second takes it along.

## When the admin page is on main (T-063)

`admin_log` and `admin_gift_players` stay: they can only be added to and hold random ids. `admin_gifts` stays with `Show("note", ...).Cleared()`, so `note` needs a default or may be empty, and no trigger may refuse that. Whichever of the two is merged second adds the three entries.

## How it works

- **Age.** Only the band is saved. The request store keeps a check sum of each request, and the few months of a life could be tried out against that. So the app sends 32 random bytes with the answer (`Salt`), and nobody keeps them.
- **No way up.** An older answer than the last one is refused. The band of a deleted account is kept for its device, as a hash that names nobody, or deleting and starting again would be the way. A new install that lost its secret is a new player to us, like a new phone.
- `CorrectBySupport` is for the admin page only and is written down with who did it and why. What a phone or a store says goes through `JoinPhone`, and `Join` is only for two states from our own database: a phone could claim any correction number.
- **Countries.** Both signs must allow it: the store's country, which the phone tells, and that of the connection. The second comes from the load balancer in a header, named in `Privacy:CountryHeader`. The balancer must overwrite what the phone sends there. Not set: unknown, and nothing random can be bought.
- **Deleting.** The call carries the warning that the player saw. If it is no longer true, it is refused and the app shows the new one. With a wait, the job does it when that is over, and until then `KeepAccount` takes it back. "At once" happens in the same change. With a payment under way the job waits for its end, up to the extra time.
- **After it** the row in `privacy_deletions` stays for ever, and a trigger on `requests` refuses each change for that player: a battle, a room or a job that was already on its way.
- **The job** runs on every server every `Privacy:DeletionEveryMinutes`. An account that fails is a critical line, and the others go on.
- **The time.** A server whose clock is off by more than `Game:MostSecondsApart` (R47) changes nothing: `ChangeHandler` looks at it for every change, and the job for itself.
- **The export** is one JSON file, made in the change that asks for it, kept until the next one may be made and loaded in parts.

## For later

- **Money (Phase 7):** `PlayerSpending.StartAsync` before the store is asked, `PaidAsync` for every payment, `CancelAsync`, `RefundAsync`. A refund that arrives before its payment gives `UnknownPurchase`: keep the notice and play it again, or the money stays counted. Whether an item is random is what the shop config says, never the phone.
- **Linking:** ask `Feature.Linking`. A linked player proves who they are again before "at once", since nothing leads back and the phone may be stolen: Apple allows such a step. Tell all linked devices and addresses of a deletion with a wait at once, with the way back. An account and a device that are joined: `AgeState.Join`.
- **The web:** Google wants a page on which a deletion can be asked for without the app.
