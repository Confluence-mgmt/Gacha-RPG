# Two accounts, one login

The login that a player wants to link opens another account already. `Look` shows both, `GoOn` changes to the other one. Nothing is merged, deleted or moved (ruling R68). The calls: `shared/Game.Contracts/AccountChoice`.

1. `Linking.Link` says `linking_login_taken`. Its one-time number is used up, so the app asks for one more sign-in and sends that with `Look`.
2. `Look` proves the login and saves in `account_choices` what this phone was shown: the two accounts, a check sum of the login, and until when (`AccountChoice:ChoiceMinutes`). The cards are read afterwards, at one moment for both. They are not in the stored answer of the request, so a repeat shows how it is now.
3. "Stay here" and closing the page need no call. `ChoicesJob` clears the row away.
4. `GoOn` names the choice and brings a new device secret. The other account gets one more way in, exactly as after `Linking.SignIn`, and its other phones get news. In the own account nothing changes.
5. The way back is `Account.Login` with the old secret. It needs nothing of this folder.

| What | How |
|---|---|
| The choice is good for | this phone of this account, the newest look, some minutes, one switch |
| `account_choice_changed` | The login does not open that account any more. Asked under the locks of both |
| Age (ruling R81) | An existing link always opens its account. Refused is a phone that would make it a child's: one that says so, or one whose own account answered so. An account in which nobody has answered yet says nothing. A teenager's phone makes the other account younger, and `MakesOtherYounger` says it before. A correction by support does not travel |
| What stays behind | `AccountCard.HasBought`. Days of a card and open payments come from the same question as the warning before a deletion (`ILeavingAccount.LosesAsync`), so whatever sells something has answered it already |
| An account that is about to be deleted | It opens, because the way to take that back is inside. `DeletedAtMs` says it |

**Two players.** `ChangeAsync(call, request, findOther, change)` takes both locks in one statement in the order of their ids. `change` gets one `Change` for each, in one transaction. `findOther` runs before the locks, so ask once more in the change whether it is still that one. The request and its answer belong to the player who asks.

**Not here yet:** `CrystalsOwed` is 0 until the wallet knows debts (T-104). Its line is in `AccountCards.ReadAsync`.
