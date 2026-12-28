## T-173 The first Android build

**User:** I install the game on Android from a file and play it

**Lane:** serial

**Read:** `docs/tickets/T-008-phone-builds.md` (its notes hold here too), `client/Assets/Editor/ClientBuild.cs`, `client/README.md`, rulings R3, R8, R24, R99

**Borrows:** Unity's own command line and Android module, Google's own `apksigner` and `bundletool`

**Owns:** `client/Assets/Editor/` `tools/phone/` `.github/workflows/phone.yml` `tools/hygiene/`

**Stays out of:** `.github/workflows/check.yml`, `.github/workflows/client.yml`, a store account, anything public, a server that costs

**Blocked by:** none

**Done when:**
1. One start by hand makes an installable `.apk` for tests and the `.aab` that Google Play wants, out of the same commit → `phone.yml`
2. Neither file nor log holds a key; the finished files are unpacked and searched before anybody gets them → `test_finished_files_hold_no_key`
3. The build number always goes up, and the commit shows in the app → `BuildInfoTests.NumberAndCommit`
4. 64-bit ARM is in it, and it is made for the Android version Google asks of new apps → `test_what_google_asks`
5. The address of the server is given at the build, never committed → `BuildInfoTests.TheAddressIsGiven`
6. A page in plain words: how the person installs it in BlueStacks and on an Android phone → `tools/phone/README.md`

**Must-hold:** 2

**Notes:** `applicationIdentifier` is empty today: a fixed id is set before anybody gets the app, because a later change loses the data on the phone. Google asks for API level 36 of new apps since 31 August 2026 (https://developer.android.com/google/play/requirements/target-sdk), read it again. BlueStacks lets each instance choose its CPU type, ARM 64 bit among them (https://support.bluestacks.com/hc/en-us/articles/360058929011-What-is-Application-Binary-Interface-ABI-in-BlueStacks-5). Unity does not support Android inside an emulator officially, so a fault there may be the emulator's: BlueStacks shows look, menus and feel; speed, heat, battery and touch need a real Android phone (borrowed or an old one is enough). No agent taps in BlueStacks without the person's word. The signing key is made once, is a secret and is never lost: without it no update. The person decides where it is kept. The app needs a server that it can reach (T-009); before that a build only proves that it starts and says "No connection".

**Changed on 28 December (R100):** it no longer waits for T-159: the build is made by a way of its own, whatever main holds goes in. Test builds carry an id of their own, apart from the one for the store, so the id for the store stays open. There is no server to reach yet: a test build therefore offers one fight that runs on the phone alone, from the config, with no account; the build for the store does not contain it.
