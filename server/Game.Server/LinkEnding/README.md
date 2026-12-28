# The end of a link

What a deletion does to a login at Apple or Google. Rulings R93 and R94, `docs/PURCHASES_AND_LINKING.md` 3.6. The links themselves are in `Linking/`, whose `LinkDesk` has all SQL for them, and the deletion is in `Privacy/`.

- `LinkEndingService`: the call with the code. `LinkPartners`: asks the provider, with a time limit. `ILinkPartner`: what a real one has to do.
- `AppleNotices`: what Apple tells us by itself.

## The wait

- **While a login opens the account, linked or kept, there is no "at once"**: `privacy_has_login`, before the tap and at it. Whose login it is does not matter, and no proof opens it: a proof could be a thief's.
- **Whatever opened the account when the deletion was asked for opens it to the end.** `privacy_deletions.asked_at` is that moment, and `LinkDesk.Opens` compares with it instead of now. So nothing has to be moved or put back, and a job that is late shuts nobody out. Taken back, each of these logins stays to the last day that was promised (`LinkDesk.KeepToThePromisedDayAsync`). Else a thief asks shortly before the owner's login runs out, takes it back shortly after, and deletes at once.
- The other phones get `LinkNewsKind.DeletionPlanned`, and every phone sees the deletion in `GetPrivacy`. Taken back, unread news of it go, and they get `DeletionTakenBack`: or a thief quietly keeps an account that the owner wanted gone.
- A deletion at once for support or by law goes through the admin page (R94). That page has no button for it yet.

## The end at the provider

The deletion never asks a provider and never waits for one. The app first asks for the deletion, then opens the window of each provider in `DeletionInfo.EndsWithCode` and sends the code with `ILinkEndingService.EndLogin`.

1. A look, and its connection goes back: is a deletion running, and which logins are there? A repeat of an answered request ends here.
2. The provider trades the code, always, also when the link had ended: whoever has a code has just opened the window there, and so it lives again. Whose login is it? If nobody knows, all of that provider count as alive, but for one whose account Apple said is going: a code that is worth nothing does not undo that word.
3. The provider ends it. `LinkEnding:PartnerSeconds` (4) for each of the two questions, so that the app, which waits 10, hears the end of it.
4. A change that notes `account_links.provider_ended_at`, unless anything happened to that row since step 2, such as a sign-in. Not the code, not the token. The store of requests keeps a check sum of the request, as for every call.

| What goes wrong | What the player gets |
|---|---|
| No answer, an error, too slow | `linking_provider_away`. `LiveLinks` still names it |
| The code is not good, or used | `linking_not_proven` |
| It is of another login | `linking_not_linked`. Nothing is ended: that login may open another account |
| No partner for this provider | `linking_off`, and it is never in `EndsWithCode` |
| It ended there, and our note of it failed | It is still named. Better once too often by hand than never |

`DeletionInfo.LiveLinks` is what may still live there, and nothing leaves it without the word of the provider. A login that ran out leaves its provider in `link_left`, so an account that goes at once says it too. A new sign-in makes a link live again (`LoginProofs`).

**Messages overtake each other.** `signed_in_at` is when the provider signed the last sign-in, by its clock (`iat`). A notice counts only if it is about something later (`event_time`), and a sign-in makes alive only what ended before it. The same second counts as alive.

 The words for the player come with T-119.

**The login goes on opening the account here**, also after it ended there: Apple gives the same user number again after a new consent, and the player must be able to take the deletion back.

## Notices of Apple

They come in at `/apple/logins`, at the same web door as those about purchases (`StoreNotices/AppleDoor.cs`, setting `StoreNotices:ApplePort`), with the text in `payload`. `AppleNotices.TakeAsync` does all of it before the answer, so nothing is kept for later.

| Answer | When |
|---|---|
| 200 | Apple's: done, or nothing to do, also when it is too old |
| 400 | Not signed by Apple for one of our `Linking:Apple:ClientIds`, or no such notice. Nobody hears what was wrong. A line in the log, ten a minute at most |
| 404 | Another path, or logins of Apple are off: then nobody can make us ask Apple for its keys |
| 429 | Too many: `AppleNoticesPerSecond` together with the purchases, and eight at one moment here. The purchases have eight of their own |
| 503 | Apple's keys or our database cannot be had. Nothing was done |

- **Apple's page does not say that it sends one again** (read on 28 December 2026). What it does if we answer 503 is to be seen in T-124. If one is lost, nobody loses an account: the login goes on opening it, and `LiveLinks` goes on naming the link.
- **To put it online:** Apple's developer account, Sign in with Apple, "Server-to-Server Notification Endpoint": `https://<our name>/apple/logins`, one address for each group of apps, TLS 1.2 or newer. The program with the certificate has to pass this path on, beside `/apple/notices`.
- The door opens only with the settings `StoreApple` too (`NoticeSettings`).

| Notice | What happens |
|---|---|
| `consent-revoked` | The login is taken off and kept for the days, as by any other hand (R93: no exception). With an open phone a thief can end it at Apple as well, and the owner can still sign in with it. TN3194 also says that Apple sends one after our own call: if we have noted the end already, nothing changes |
| `account-deleted` (`account-delete` is read too) | The same. Apple sends it when the player asks for that, and they can still change their mind there, so it is not final at once here either. But most likely nobody can prove this login again, so it does not stand in the way of a new one, which needs no `Confirm` for it |
| others | Nothing. They are about mail addresses, and we have none |

The account of the game is never deleted by a notice. The phones get `LinkNewsKind.EndedByProvider`, and `LinksInfo.OnlyThisPhone` says when to link another login. A notice counts once: its number is the name of a job (`RunForJobAsync`). One that is older than the store of requests remembers is not used, and is an error line.

## The real partners

None is on main, so today everything is ended by hand. What they need, by the pages of the makers, read on 28 December 2026:

| | Apple | Google |
|---|---|---|
| Trade | `POST https://appleid.apple.com/auth/token` with `client_id`, `client_secret`, `code`, `grant_type=authorization_code` | `POST https://oauth2.googleapis.com/token`, the same fields |
| End | `POST https://appleid.apple.com/auth/revoke` with `client_id`, `client_secret`, `token` (the refresh token), `token_type_hint=refresh_token`. 200 is done | `POST https://oauth2.googleapis.com/revoke` with `token` |
| Secret | The Sign in with Apple key (`.p8`) with its key id and the team id. It signs the `client_secret`, a JWT of six months at most | The client secret of the web client |

- `Subject` and `SignedInAt` are the `sub` and `iat` of the identity token in the answer to the trade. Check that token with `TokenCheck.SignedAsync`.
- `client_id` is the one for which the app got the code: the bundle id on iPhones, the services id elsewhere.
- No redirect, no cookies, nothing of an answer in a log or an error, as in `ProviderKeys`.
