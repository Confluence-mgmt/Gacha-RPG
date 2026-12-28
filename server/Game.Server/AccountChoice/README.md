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
| Age (ruling R81) | An existing link always opens its account. Refused is a phone that would make it a child's: one that says so, one whose own account answered so, or one for which the server remembers a child's account that is gone (`privacy_devices`), also when nobody has answered in the own account yet. A guest of whom nothing at all is known says nothing. A teenager's phone makes the other account younger, and `MakesOtherYounger` says it before. If it would become younger than was said, `account_choice_changed`. A correction by support holds in its own account against what is remembered, and does not travel. The ages come from one place, `LinkDesk.AgesAsync`; `ChoiceStore.NeedAgeAsync` asks before anything is done, `LinkDesk` when it saves |
| What stays behind | `AccountCard.HasBought`. Days of a card and open payments come from the same question as the warning before a deletion (`ILeavingAccount.LosesAsync`), so whatever sells something has answered it already |
| An account that is deleted | takes every choice that names it along, `ChoicesLeave` |
| An account that is about to be deleted | It opens, because the way to take that back is inside. `DeletedAtMs` says it |

**Two players.** `ChangeAsync(call, request, findOther, change)` takes both locks in one statement in the order of their ids. `change` gets one `Change` for each, in one transaction. `findOther` runs before the locks, so ask once more in the change whether it is still that one. The request and its answer belong to the player who asks.

**Crystals owed** after a refund stay with their account: `CrystalsOwed` on its card. Whoever goes on with the other account neither takes the debt along nor pays it.
