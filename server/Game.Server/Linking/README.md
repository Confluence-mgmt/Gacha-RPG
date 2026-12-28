# Linking

A login at Apple or Google that opens an account, and the way back into it on a new phone. Spec 18.3, ruling R68, `docs/decisions/0116-linking.md`. Read "Getting a proven login" before you ask for a sign-in anywhere else.

- `LoginProofs`: the one way to learn whose login somebody has. `TokenCheck`, `ProviderKeys` and `LinkNumbersJob` are its parts.
- `LinkDesk`: links, phones and news of an account, all their SQL (`0025_links.sql`, `0028_way_back.sql`, `0033_link_ending.sql`). `LinkingService` is for a player who is logged in, `SignInService` for a new phone.
- `LinkTries`: how many sign-ins somebody may send. `LivePhones`: ends live connections.

## The calls

| Call | Session | What it does |
|---|---|---|
| `ILinkingService.GetLinks` | yes | What is linked, the other phones, unread news, and why nothing new can be linked now |
| `BeginProof` | yes | A one-time number for this player and this provider |
| `Link` | yes | Links a login. The second one needs `Confirm`: a sign-in with the first |
| `Unlink` | yes | Takes a link away. Needs `Confirm` too. It is kept as a way back for some days, see below |
| `SignOutOthers` | yes | All other phones lose their secret, session and live connection |
| `SeeNews` | yes | The news were read on this phone |
| `ISignInService.BeginSignIn` | no | A one-time number for a phone that has made a new device secret |
| `SignIn` | no | Opens the account of the login: this secret is a way in from now on. `Found = false`: the login has no account, nothing was made |

Every sign-in is the same three steps: a begin call, the window of Apple or Google with `SignInNumber.Nonce` **unchanged for both** (T-120), then the call with a `LoginProof` of number and token. The nonce is the SHA-256 of the number in small hex letters. So a token that leaks on its way does not hold the number.

## What makes a token good

| What | Rule | Source |
|---|---|---|
| Signature | RS256 and nothing else, with a key of this provider that has the name in the header, 2048 bits at least. A key inside the token is not looked at | `id_token_signing_alg_values_supported` in the `openid-configuration` of both |
| Sender | Apple `https://appleid.apple.com`, Google `accounts.google.com` with or without `https://` | Apple, "Verifying a user"; Google, "Verify the Google ID token on your server side" |
| Receiver | exactly one, and it is one of `ClientIds` | the same |
| Time | before `exp`, without grace. `iat` must be there, `nbf` if there. Two minutes of grace for a clock that is ahead | the same |
| Number | the nonce of a number that we made for this player or this new phone and this provider, minutes ago, and that no other request has used | Apple, the same page; OpenID Connect Core 15.5.2 |
| User | `sub`: 1 to 255 ASCII letters | Google, "OpenID Connect" |

- Apple's page calls the signature "E256", but its configuration and all its keys (27 December 2026) say RS256. If a real token ever comes with ES256, `Read` in `ProviderKeys` and `ValidAlgorithms` in `TokenCheck` are the two places.
- Microsoft's library checks the first four. The rest is ours, because the library does not know it.
- Whatever is wrong, the answer is `linking_not_proven` and the log says nothing. Until the login is proven no table with accounts is read at all.
- **Keys** are kept for an hour, or less if the answer says so. An unknown name of a key makes the server look again, every 30 seconds at most. While a provider is away, keys that were good are used for a day, and what is unknown gets `linking_provider_away`. The number is not used up by that, so the app repeats the same request.
- **The number** is used in a transaction of its own before the change. So it is used up also when the change is refused. Only the same request, byte for byte, may come again with it.

## Settings

| `Linking:` | |
|---|---|
| `Apple:ClientIds`, `Google:ClientIds` | Our own ids there, with `;` between them. Empty (as today): off. Apple: the bundle id, and the services id for the web and Android. Google: the id of the **web** client, which the apps give as server client id |
| `Apple:KeysAddress`, `Google:KeysAddress` | Leave them empty. Another address than that of the maker is a stand-in, and whoever answers there can open every account. A server with one does not start, unless `ASPNETCORE_ENVIRONMENT` is `Development`, and then only on `127.0.0.1` |
| the others | Limits, see `LinkingSettings.cs` |

A provider that is switched off again stays linked where it was linked, and is shown so. Nobody can sign in with it meanwhile.

## Whoever holds the phone is not always the owner

- **A second link, and taking one away, need a sign-in with a login that is linked.** Else a thief with an open phone links a login of their own, or takes away that of the owner, and signs the others out. As it is, a thief can sign out the owner, and the owner signs in again and signs out the thief.
- An account without a link belongs to whoever has the phone. Nothing can be done about that but linking.
- Whoever lost the login itself (an Apple account that was closed) and has only one link cannot take it away. That is a case for support.
- **Signing out takes the secret, not only the session.** Else the app there would log in again by itself. Its next login makes a new guest. The app must notice that `PlayerId` is another one and say so (T-119).
- **A fresh token does not prove that the owner was asked.** Whoever holds an open phone that is signed in at Apple or Google gets one with a tap or two. So `Confirm` stops only a thief who cannot open that window. The way back after such a theft is the next part.
- `ThisPhoneAsync` asks inside each change whether the phone that calls still has its session. It had one when the call came, but may have been signed out while it waited for the lock. Any new call that changes a way in must ask it too. All changes of `PrivacyService` ask it: age, deletion and the rest.
- The last way in: the phone that asks always stays. Behind it `last_way_in` in the database refuses a commit that takes the last link of an account without a login, unless the account is deleted in it.
- No table may have a foreign key to `logins`: a deleted account loses its logins first, and other triggers wait for that. `link_news` is tidied by a trigger on `logins` instead.
- More than `MostPhones` ways in: the one that logged in longest ago goes. Every new install leaves an old one behind.

## The way back

Ruling R93. A login that was taken off opens its account for `linkWayBackDays` more (`config/regions.json`, 14). It stays the same row in `account_links`, with `kept_until`. So the primary key goes on deciding who has a login, and `OwnerAsync` and `Look` know it without a second place to ask. `LinksAsync` are the links only, `WaysInAsync` also what is kept.

**Nothing that a player can call is final at once.** The server cannot tell an owner from a thief: not by who linked first, not by how often somebody came back. Each exception that was tried shut an owner out for good (`WayBackTests.TheOwnerStaysTheOwner`). As it is, whoever has a login of the account gets in, as long as they come within the days.

| What | Rule |
|---|---|
| `Unlink` | Always kept, whoever does it, with whatever proof, however often. `LinkedLogin.KeptUntilMs` says before the tap until when |
| Signing in with a kept login, `GoOn`, or `Link` in the same account | It is linked again, and all phones hear it. One of the same provider that was linked meanwhile is taken off, and so kept itself. Nothing else goes |
| `Link` of a new login beside a kept one | Only with a proof of the kept one. A link is not enough: the kept one may be a thief's, linked and hidden again, and the player would lay a new one over it in good faith. With several kept ones nothing until all but one have run out, because one call proves one login. `linking_kept_login`, and `LinksInfo.LinkWaitsUntilMs` is the day |
| `Link` in another account | `linking_login_taken` until the last moment, then it is free. Nobody has to tidy up first |
| Age | As for every new phone: `LinkDesk.LetInAsync` is the one place for `SignIn` and `GoOn` |

- **For support:** a thief who comes back within the days, again and again, is a nuisance that no player can end. And as long as their login is kept, the owner can link nothing new without it. The owner still gets in. The admin page ends such a login for good: `LoginDesk/README.md`. `LinkDesk.EndForGoodAsync` is the part of it that is done here.
- **Can a login be locked away?** Only one that was proven in that account, so by somebody who could sign in with it. Whoever holds it is not locked out: it opens the account where it is kept. They can link it elsewhere after the days.
- A kept login does not count as the last way in: it runs out.
- While a deletion waits, nothing that opened the account when it was asked for runs out. If it is taken back, a kept login stays to the last day that was promised, which can be later than its own 14 (`LinkEnding/README.md`).
- When Apple says that the player ended it there, the login is taken off and kept like by any other hand.
- Without `linkWayBackDays` (a config from before it) nothing can be taken off: `privacy_closed`.
- A kept login of a provider that is switched off is still shown, because it stands in the way of a new one.
- `LinkNumbersJob` clears away what has run out. It opens nothing from the last moment on, by the clock of the database.

## Live connections

`LivePhones` ends those in rooms at once on the server that did it. `RoomJob` ends them on all other servers with its next round (`Rooms:JobSeconds`, 10), and `MatchKeeper` ends the wait in the line for raids with its next round. A call that was already past the look at its session when the phone was signed out still finishes.

## Age

`JoinAgeAsync` takes the strictest of the account, of what its devices remember of deleted accounts (`privacy_devices`) and of what the phone says, and saves it. Never older. Then `Feature.Linking` is asked: closed under 13 and without an answer.

**An existing link always opens its account** (ruling R81), also when that counts as a child's by now, or whoever finds an open phone answers the age question as a child and has locked the owner out. Also when it is about to be deleted: only from inside can that be taken back. `JoinAgeOfNewPhoneAsync` refuses a sign-in only when the new phone itself, by what it says or what is remembered for it, would turn the account into a child's. A phone that remembers no more than the account knows changes nothing.

**A phone that is signed out keeps its band** in `privacy_devices`, as after a deletion, also when it goes because of `MostPhones`. Else its next guest could answer older. Taking a link away and signing out others is open to everybody.

## What is kept

`account_links` has the player, the provider and the user number, a number of our own for the app, after it was taken off until when it is kept, when the provider signed the last sign-in, and since when it is over there: no name, no email, no token. The days of linking, taking off and coming back stand in `link_days`, without the number of the user, and `link_phones` says which phone came in by which login: both are for support (`LoginDesk/`). The hash of a request stands in `requests` as for every call. The number of a user must never be in a log, an answer or a request id: `ProvenLogin` does not print it. The admin page shows the provider and the days, never the number.

## Getting a proven login, for T-117 and T-118

```csharp
// Before the change, never inside: the keys may have to be fetched. No connection in hand.
var login = await proofs.ProveAsync(request.Login, NumberFor.ThisPlayer(PlayerId), "AccountChoice.Look", request, Cancel);
return await ChangeAsync("AccountChoice.Look", request, async change =>
{
    var phone = await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
    var owner = await LinkDesk.OwnerAsync(change.Command, login, change.Cancel); // whose account it opens, or null
```

- The app gets the number from `BeginProof` or `BeginSignIn`. No second begin call is needed for a new feature.
- **T-117:** `Link` answers `linking_login_taken`, after the login is proven and, if the account has a link already, after `Confirm` too. The number is used up by then, so the page with both accounts asks for a fresh sign-in, or T-117 keeps for some minutes in a table of its own that this player has proven it. "Go on with the other account" is `ISignInService.SignIn` with a new device secret: it changes nothing in either account but the new way in. Nothing may update `account_links`: `never_moves` refuses it.
- **T-118** is there: `LinkEnding/README.md`. No proof opens "at once" while a login is linked or kept (R94), not one with a linked login either. New kinds of news get the next numbers in `LinkNewsKind`.
- **T-119:** `GetLinks` at each start shows the news. Nothing is pushed: a phone that is not opened hears nothing.
