# MoveAccount: "Move the account" and "I already have an account"

Design: `docs/PURCHASES_AND_LINKING.md` 3.6 and 3.7. What the server does: `server/Game.Server/Linking`, `AccountChoice` and `LinkEnding`.

- `MoveAccountPage` (place `Linking`): news, what is linked, other phones, accounts that were set aside. `TwoAccountsPage`: one login, two accounts. `EndLinksPage` (place
  `EndLinks`): after the yes to a deletion. `LoginPage` asks for a sign-in: number, window, call.
- `LinkWatch` asks once after each start what is linked. By that the menu knows whether the page is there, and Home says news and, once, the reminder (`PlayDays`).
- The first start is in `Boot` (`StartFlow`, steps `FirstStart`, `ChooseLogin`, `NothingLinked`). It is only asked when this phone has a window for a sign-in.
- The keys are in `Net/Logic/DeviceAccount.cs` and `KeyRing.cs`.

## Whose page it is

Not there under 13, without an answer about the age, and where no provider is on. There all the same when a login opens the account already (ruling R81: its owner may still take it
off and sign out others), or when an account was set aside on this phone: else its key would lie there and nobody could use it.

## The keys

All keys of the phone lie in **one** piece in the Keychain or Keystore: the one in use, those set aside, and a next one. One change of it is one step, on iOS `SecItemUpdate`, on Android a
file that is read back and then renamed over the old one. So wherever the app ends, the old piece or the new one is whole. A phone that never switched keeps its 32 bytes as before.

| Step | On the phone | The app ends right after it |
|---|---|---|
| 1. The player says yes twice | in use A, next N with the request | the next start repeats that very request |
| 2. `GoOn` is answered | the same | the same request gets the first answer |
| 3. `Arrive` | in use N, aside A | the next start tidies up first |
| 4. `StartFlow` tidies up: files, notes, waiting requests, memory | the same | it tidies up again |
| 5. The login with N, `Remember` | the switch is through | nothing |

- The choice is over or has changed: nothing happened, N is dropped, A plays on. A fault of the server is no answer, so N stays until the next start.
- `GoBack` is one step like 3. The age band stays with the phone in every case, only a deletion takes it.
- Local files of the account that is left go, also the taps of a fight that is open and which story scenes were seen. The account itself loses nothing.
- At most `DeviceAccount.MostAside` accounts are set aside. After that nobody switches further: no key is thrown away for another.
- Tokens, codes and keys lie in no file of the app: `MoveAccountTests.NoSecretLiesInAFile`.

## The real windows

`Net/Logic/LoginWindows.cs` is what the pages and the start use. Until the feature `SignIn` (T-120) is on main there are no windows, so no page offers a sign-in. Whoever joins the two adds one file here,
`"Game.SignIn"` to both `.asmdef`, and `LoginWindows.Use(new RealWindows())` to `MoveAccountFeature.Register`. `TheRealWindowsAreConnected` is red until then.

```csharp
internal sealed class RealWindows : ILoginWindows
{
    public bool Has(LoginProvider provider) => SignInFeature.Windows.IsAvailable(provider);
    public void Cancel() => SignInFeature.Windows.Cancel();
    public async Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow)
    {
        var answer = await SignInFeature.Windows.AskAsync(provider, number, serverNow);
        return new LoginAnswer((LoginEnd)Enum.Parse(typeof(LoginEnd), answer.End.ToString()), answer.Proof, answer.AppleCode);
    }
}
```

## The buttons

Apple stands first, in the same part and size as Google, on every page. The signs of both makers are missing: their files have licences of their own. They come before the first real sign-in (T-124), with
the rules of both: https://developer.apple.com/design/human-interface-guidelines/sign-in-with-apple and https://developers.google.com/identity/branding-guidelines.
