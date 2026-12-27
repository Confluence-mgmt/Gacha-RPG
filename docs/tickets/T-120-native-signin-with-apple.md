## T-120 Native sign-in with Apple and Google

**User:** I sign in with the window I know from my phone, without typing a password

**Lane:** parallel

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.1, 2.2, 3.6; `client/Assets/Game/Net/Plugins/` as the example of our own bridges; makers' pages on AuthenticationServices and Credential Manager

**Borrows:** Apple's AuthenticationServices; Google's Credential Manager; our own Keychain and Keystore bridges

**Owns:** `client/Assets/Game/SignIn/`

**Stays out of:** screens, the server, Unity's own account service

**Blocked by:** T-116

**Done when:**
1. One interface for both providers; a stand-in for the editor and tests that is not in a release build → `SignInTests.StandInStaysOut`
2. Cancelled, no account on the phone, no network, nonsense from the system: each ends in one of our states, never in a hang → `SignInTests.EveryEnd`
3. The one-time number of the server goes in unchanged or hashed, as each provider wants it → `SignInTests.NumberGoesThrough`
4. We ask for no name and no email → `SignInTests.AsksForNothingMore`
5. The project builds for Android; the iOS part is compiled by the build check as far as that runs without an Apple account → `SignInBuildTests.BridgesAreInTheBuild`
6. For Google on an iPhone the ticket compares Google's package (10.1.0) with the sign-in window of iOS and writes the choice with its reason into the README of the folder → `SignInTests.GoogleOnIphone`

**Must-hold:** 1, 2, 6

**Notes:** Every new package pinned, with licence, in `docs/BORROWED.md`. Apple on Android goes through the web and needs an address of ours and Apple's account: T-124. Nothing here proves that a real sign-in works. Strict review (R11).
