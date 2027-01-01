# Boot: the start of the app

`StartFlow` decides, without Unity, what comes between the start and Home. `StartPage`, `AgeQuestion` and `StartLayout` say what stands there,
`StartScreen` puts it up. Everybody else asks `Game.App.SignIn`, which is told only when all of it is read and answered.

## The way

0. A phone that never had an account, and that has a window for Apple or Google? Then "New game" or "I already have an account", before any guest is made (`MoveAccount/README.md`). The key in use is another one than at the last login? Then what the account before has on this phone goes first.
1. A deletion that is done or open? Then the first page with **Start**, and nothing is sent. Else the login.
2. After Start: is it another account now, or still the same? It is said once, and has to be read.
3. A deletion with a wait that still runs: its day, and "Keep my account". This needs only the login, so it is there also when the game itself is closed.
4. No answer yet about the age: the month and year of birth.
5. Home.

When the account is gone, whoever finds it out, the first page comes in front in every scene, also in a fight, and the menus end.

## A deletion

| What the phone knows | Page | Start |
|---|---|---|
| The server said that it is done | `AccountGone` | a new game |
| It went out and no answer came, or the session was over beside it | `AccountUnsure`: we do not know | the number of the player shows it: `StillThere` or `NewGame` |
| Its day is over, or nearer than a day (deletion with a wait) | `AccountUnsure`, with the day. As long as its hour has not come it says "is to be deleted" and not "was" | the same |
| The login brought another account, and nobody here had asked for a deletion | `NewGame` at once, also in the middle of the game. It may be deleted, or another phone signed this one out: the words say both | "Go on" |

- The day is counted by the clock of the server: the note keeps how far the clock of the phone is off, and the latest time seen. When the phone shows an
  earlier one, somebody turned it, and then Start is needed too.
- A deletion with a wait is noted before it goes out, with the day of its warning. The answer and each login put it right.
- The note "done" is written first. Each start takes away what is still there, and the note goes only after that.
- Only a login can show whether the account is there, and a login makes a new one when it is not. So it needs the tap.
- `GameConnection.DeletionMoved` comes before the deletion leaves the phone. `PhoneNotes` writes it down then, so also an app that ends right there knows it.
- A deletion at once is never kept for the next start: nothing is deleted a second time, or long after the yes. While the app runs, Retry sends the same request.
- **Gone from the phone:** the session, `account.txt`, waiting requests (also an answer about the age), the age band, kept pulls, the end of a fight that waits (`result`), the taps of an open one (`taps`), how often each cut-in was seen (`cut-ins/`), the folder of a file that is being handed over (`HandOver/README.md`). A new place on the phone that
  belongs to the account goes into `BootFeature.Make`, or its feature says it to `Game.App.AccountPlaces`; `EveryPlaceOnThePhoneIsKnown` finds whoever forgets it. What an older version may have left of it in Unity's public folder goes too (`PhoneFolder.OldOfTheAccount`), and what will not go is never brought back (`PrivateFolder.AccountIsGone`).
- **Gone from memory too**, for the app may go on running: what a feature gave to `AccountPlaces.AddMemory` (the kept end of a fight, the counts of cut-ins).
- **A file that the phone does not let go of** stops nobody: Start says twice that it did not work, and the third time the player goes on. What is left is
  noted file by file in `start/leftover.txt`, each start tries these again, and nothing of the new account is touched. The note goes with the last of them. A file that was written since then is the new account's, and stays.
- **What waited and cannot be removed** (`waiting/`) gets a mark beside it (`.gone`), and no start sends it. If not even the mark can be written Start does not go on, without a third try:
  else the age that somebody typed for the old account would count for the new one.
- What the phone keeps for itself: `comfort.json`, the speed of a fight, `cut-ins.json` (how the cut-ins are wanted).
- **The secret of the device stays** (R46, `IPrivacyService`): it opens nothing of the old account, and by it the server remembers the age band of this
  phone. Without it, deleting and starting again would be a way to another age. The page for personal data says so to the player.

## The age

- Empty at the start, every year can be typed, both once more before they go, and no word about what depends on it.
- What is typed is in memory only. With the yes, and before anything is sent, the answer goes into the folder of waiting requests, and is deleted as soon
  as the server has it or refuses it by a rule. Closing the app is so no way to another date: the next start sends the same request, with the same id,
  and asks nothing. That holds however old it is, when the clock was turned, after an update, and for a new game after a lost key. It goes with a
  deleted account, and is in no log. While the server takes no answers, or has a fault, it goes on waiting, and no other date is sent.
- **The session ends beside a deletion that nobody is sure of:** of all that waits only this answer stays. The next login shows whose it is: the same account
  gets it, and with another one it is dropped before anything goes out.
- **A broken file is asked again:** nobody can say what it was. So is an answer on a phone that had no room to keep it, when the app is closed before it arrived.
- The phone keeps the band that the server gave (`start/age-band.txt`), and says it with the first
  answer of another account on this phone. It can only make younger.
  Only a deletion takes it from the phone. Another player number alone does not, and a lost key does not: `PhoneNotes.Anew` remembers that the player
  chose the new account, until the first login with it is complete.
- No answer: no way into the game, and the server opens only what the youngest may do. If the server takes no answers now (`AgeRefused`), the game goes on like that.
- `SayCountry` is not sent here: only paid things need it, and `Purchases/README.md` sends it.

## What the stores ask

Looked up on 2026-12-26.

| Who | What | Where |
|---|---|---|
| Google | A neutral age screen: people type month, day and year freely; no date set before, and no hint that some age is needed | https://support.google.com/googleplay/android-developer/answer/9285070 |
| Google | Deletion inside the app, and also a page on the web (not built yet) | https://support.google.com/googleplay/android-developer/answer/13327111 |
| Apple | Deletion of the whole account inside the app, for guest accounts too, and a confirmation when it is done | https://developer.apple.com/support/offering-account-deletion-in-your-app/ |
| Apple | The age range that a parent shares, as another source (`PhoneSays`, not built yet) | https://developer.apple.com/documentation/declaredagerange |

We ask for month and year and not for the day: less about the person, and the server takes the later birthday (`AgeBook`).

## What it looks like until the logo comes (R112)

The name in the largest letters of a heading, a gold line, and Kaeda's painting of Home. While the app connects she stands there whole. A box is as high as its words need and ends where a test
build has its own buttons. A high box gets the name on one line and the hero higher, so that it never hides her face; where even that is not enough (many words and three buttons) she is not there (`BootFlowTests`, `StartFlowTests`).
