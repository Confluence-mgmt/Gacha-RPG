# Ending a login for good

Ruling R93, point 5: a thief who keeps coming back is a case for support. The page is `Admin/Pages/Logins.cshtml`, reached from the page of a player. No player can call any of it.

- `SupportLogins`: what the page sees, and the end. `LoginPanel`: the same as a part of the player's page. Tables: `0034_login_desk.sql`.

## Who asks may be the thief

Ending a login gives nobody a way in. But it can take the owner's away, so:

| Danger | What holds |
|---|---|
| The caller wants the only linked login ended. Then an account without any login is left, and whoever holds an open phone links their own without a proof | Refused, also when phones are in, and when the other login is only kept or its provider is switched off. Asked again under the player's lock |
| The caller wants the owner's login ended, and theirs is the other one | The page cannot know. It marks the first login that the account ever had, and for that one days are no reason, only a receipt. Where nothing was ever bought, the server takes no receipt as a reason, so the first login stays there. A login that ran out still counts as the first, so waiting does not help |
| The caller lets support read the answers out | The guide on the page says: they tell first. The export leaves the days out and says why |
| A click by mistake | List, question, end. The button that ends nothing comes first. A reason and a tick are needed, and the server asks for both |

What it cannot do: tell a forged receipt from a real one. The purchases stand in the export too, so whoever has the phone knows them: only the mail itself counts. The number of a purchase at the store is not shown, because the mail of the store has another one.

## What an end does

One change of the player: the login goes, the phones that ever came in by it are signed out, the others hear of it, `link_days` and `admin_log` get their line. If the line cannot be written, nothing has ended.

- **The phone that linked the login stays in.** It is often the owner's first one. If a thief talks support into ending the owner's login, that phone is what the owner has left. So the page says at the end: the owner signs out all others in the app.
- **An account without any row in `logins` counts as deleted** (`0015_privacy.sql`). If only phones of the thief were left, one row stays with a new secret that nobody has. The owner sees it as another phone, until they sign out the others.
- **While a deletion waits**, a login opens the account past its own days (R94, `LinkDesk.Opens`), and it can be ended all the same.
- Phones that came in before `0034_login_desk.sql` are not known, and stay in. So is a login that ran out and was linked again: it is a new one.

## The log

`link.view`, `link.ask`, `link.end` (refused) and `link.end_apple` or `link.end_google`, where "why" is the reason. All are fixed words, because no line can ever be deleted (`Admin/README.md`).
