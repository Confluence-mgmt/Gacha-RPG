# SignIn: the windows of Apple and Google

The player signs in with the window that they know from their phone. This folder opens it and brings back what our server checks. It decides nothing: a token is only worth
something after the server has looked at it (`server/Game.Server/Linking/README.md`).

```csharp
var windows = SignInFeature.Windows;
if (!windows.IsAvailable(LoginProvider.Google)) { /* say plainly that it is not available */ }
var number = await linking.BeginProof(...);                                     // fresh, for this provider
var answer = await windows.AskAsync(LoginProvider.Google, number, serverNow);    // never throws, always ends
if (answer.End == SignInEnd.Done) await linking.Link(... answer.Proof ...);
```

- From the main thread, one at a time. `Cancel()` when the page is left. `Use(...)` gives a test of another feature windows of its own.
- The namespace is `Game.PhoneSignIn`: a namespace `Game.SignIn` would hide the class `Game.App.SignIn` from every other feature.
- `serverNow` is the time of the server, never that of the phone.
- Keep the answer nowhere. Only `End` and `Why` are fit for a log.
- `AppleCode` is Apple's fresh code, with which T-118 ends the link when an account is deleted. No call of the server takes it yet.

## The ends

| End | When | What to tell the player |
|---|---|---|
| `Done` | there is a token | go on |
| `Cancelled` | they closed the window, or the page was left | nothing |
| `NoAccount` | Android: no Google account that can be used. **A build that is not registered at Google can end like this too:** Google's library says "no credential" for nearly every fault of the first step | add an account in the settings of the phone |
| `NoNetwork` | the phone has none | the usual words |
| `NotAvailable` | no settings in this build, switched off (Android), or Google Play is missing or too old | not available here |
| `TooLate` | no answer before the one-time number ran out (10 minutes on the server), from Apple within 3 minutes | begin again |
| `Failed` | anything else, nonsense too | try again |

**Never a hang.** Google's library can stay silent: it does so when its own window answers out of turn. So there are two limits: the end of the one-time number, and on Android 30 seconds
in which the game is in front and no window lies over it. On an iPhone nobody says whether Apple's window takes the focus, so Apple's window has 3 minutes (`ISignInPhone.Patience`), Google's web page until the number ends, and there is `Cancel()`.

## Settings

`Resources/sign-in-settings.json`, written before a build like `app-settings.json`. As committed all is empty, and then sign-in is not available. A broken file stops the build
(`Editor/SignInBuild.cs`); in an app it means "not available". Client ids are no secrets. **A client secret never goes in there**: an entry that nobody knows is refused.

| Entry | What | The server needs it too |
|---|---|---|
| `googleServerClientId` | Android. Google's client of the kind **Web application**, not the one of the kind Android. The one of the kind Android must exist as well, with the id of the app and the SHA-1 of its key | `Linking:Google:ClientIds` |
| `googleIphoneClientId` | iPhone. Google's client of the kind **iOS** | `Linking:Google:ClientIds` |
| `appleIsSetUp` | `true` when the id of the app has "Sign in with Apple" at Apple. The build then gets the right for it | `Linking:Apple:ClientIds`: the id of the app |

Apple on Android goes through the web and needs an address of ours: T-124. Until then it is not available there.

## What we ask for

The constant number of the player, and nothing else. Apple: `requestedScopes` is empty. Google on an iPhone: the scope is `openid` alone. Google on Android has no switch for it: its library
gives name, email and picture to the app unasked, and `GoogleSignIn.java` reads only the token. In the token of Google the email can stand; the server keeps only `sub`.

The one-time number: `SignInNumber.Nonce` goes into the window **unchanged for both**. It is a hash already. `SignInNumber.Number` goes to our server only.

## Google on an iPhone

Compared on 28 December 2026.

| | Google's package GoogleSignIn-iOS 10.1.0 | The sign-in window of iOS, `ASWebAuthenticationSession` |
|---|---|---|
| Comes into the app | GoogleSignIn, AppAuth, GTMAppAuth, GTMSessionFetcher and what they need. CocoaPods has ended (10.1.0 was the last there), so only through Swift packages, which Unity's Xcode project must be taught | nothing: a part of iOS |
| Asks for | since 6.0.0 "always requests basic profile scopes": name, email, picture | what we write: `openid` |
| One-time number | yes, since 9.0.0; 10.1.0 repaired that it could get lost | yes, a part of the address |
| Code of ours | little | about 130 lines, tested without a phone (`Logic/GoogleOnIphone.cs`) |
| Looks like | the same web page of Google in the same window of iOS | the same |
| Upkeep | a new main version about each year | an open standard (RFC 8252, RFC 7636) |

**The choice: the window of iOS.** It asks for less, which the ticket wants, and brings no package that an iPhone build could stumble over. Undo: another `ISignInPhone` in `SignInFeature.Phones`.

**Only a real account can show (T-124):** that Google takes `openid` without `profile` and `email`. Its page on OpenID Connect says that the scope "must begin with the openid value and then
include the profile value, the email value, or both". If it refuses, `email` is the smallest addition. Its page for installed apps calls schemes like ours no longer supported, but it
speaks of desktop apps; the page for iOS still tells us to use the client id backwards.

## The library for Android

**Switched off.** Google's libraries stand under the licence of the Android SDK, and R101 does not cover them. So `Plugins/GoogleSignIn.androidlib/build.gradle` says `def googleSignIn = false`:
Gradle fetches nothing of them, the class of `src/off` stands in for that of `src/google`, and the app says "not available", whatever the settings are.

**To switch it on,** after the yes of the owner, one change by one person: `true` in that line, and in `docs/BORROWED.md` the yes in place of "NOT ACCEPTED YET". A test refuses one without the other.
From then on the app also has two more permissions, `USE_BIOMETRIC` and `USE_FINGERPRINT`: `androidx.biometric`, which `androidx.credentials` brings, adds them. Android asks the player for neither.

The library has a `build.gradle` of its own, or Unity's would lose the manifest without a word (T-100, T-173). It names three libraries with exact versions; Unity's `settings.gradle` names the
places they come from. `keep.pro` keeps the class that Unity calls by name.

**Proved without Unity on 28 December 2026,** in a project made by hand with the switch on and off: Gradle 9.3.1 with
the plug-in 9.1.1 builds the library, `GoogleSignIn.java` compiles against the real `androidx.credentials` 1.6.0, and the finished `.aar` holds the manifest, the class and the rule of `keep.pro`. Switched off, Gradle asks for none of these libraries (only for `kotlin-stdlib`, which the plug-in 9 adds by itself).
Instead of Google's SDK it had the open classes of Android 16 (Apache-2.0), and instead of `googleid` two classes of ours after Google's reference, because R101 accepts Google's terms only for
`phone.yml`. So these stay open until that build runs: the real `googleid`, how all manifests come together, and what Google's libraries add to the size.

The check itself needs none of this: `SignInBuildTests` runs the Java against stand-ins that end in every way, and lets clang read `SignIn.mm` against declarations of ours (`Tests/Native~`).

## The makers' pages

Looked up on 28 December 2026.

| What | Where |
|---|---|
| Google's sign-in on Android, the flow of the button | https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation |
| What each fault means | https://developer.android.com/identity/sign-in/credential-manager-troubleshooting-guide |
| When the library says "no credential", "interrupted" or nothing | the source of `credentials-play-services-auth` 1.6.0, `CredentialProviderGetSignInIntentController.kt` |
| Versions | https://developer.android.com/jetpack/androidx/releases/credentials |
| A library with its own `build.gradle`; Gradle for each Unity | https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/android/developing/plugins-for/plugin-types/aarplugins/library-plugin-create, https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/android/introducing/gradle-overview/version-compatibility |
| Apple's window, its one-time number | https://developer.apple.com/documentation/authenticationservices/asauthorizationcontroller, https://developer.apple.com/documentation/authenticationservices/asauthorizationopenidrequest/nonce |
| The window of iOS for a web page | https://developer.apple.com/documentation/authenticationservices/aswebauthenticationsession |
| Google for installed apps, OpenID Connect, Google's package | https://developers.google.com/identity/protocols/oauth2/native-app, https://developers.google.com/identity/openid-connect/openid-connect, https://developers.google.com/identity/sign-in/ios/release |
| The right for Apple in the Xcode project | https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/ios/xcode/projectcapabilitymanager/addsigninwithapple |

Not on Google's pages: "[16] Account reauth failed." comes as a cancellation after the player has chosen an account, mostly when the app is not registered with its key. It counts as `Failed`.

## To try on real phones (T-124)

Each once: sign in, cancel, sweep the window away, no network, no account, Google Play switched off (Android), the game in the background for a minute, a build with the wrong key.
On an iPhone also whether `Application.isFocused` goes away under Apple's window: then the 30 seconds can hold there too.
