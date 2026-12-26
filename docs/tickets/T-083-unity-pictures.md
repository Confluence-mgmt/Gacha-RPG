## T-083 Real pictures out of Unity

**User:** Sees his app as it is, not a drawing of it

**Lane:** serial

**Read:** This file, `client/README.md` (how Unity runs on GitHub), `client/Assets/Game/UiKit/README.md`, `tools/ui/README.md`. Rulings that apply:

- R53, R32: Unity runs on GitHub for each app change on main, one at a time, the licence goes back always
- R25: Every screen is captured and checked
- R59: Captures stand beside the recording

**Borrows:** Mesa's software drawing and Xvfb from Ubuntu's own packages, `tools/ui`, the upload that is there

**Owns:** `client/ci/unity-tests.sh` `client/ci/handover.py` `.github/workflows/client.yml` `client/Assets/Game/UiKit/Tests/`

**Stays out of:** Screens, server, the sign-in to Unity

**Blocked by:** T-040

**Done when:**
1. Unity draws on GitHub without a graphics card, only for the tests that need pictures; the others stay as fast as they are → the run after the merge, time before and after in `client/README.md`
2. Each registered screen in three sizes, bare and with content, is there to download, looked through like everything else and without anything secret → `HandoverTests.Captures`
3. `tools/ui` runs over them, and a fault turns the run red → `client/README.md`, one run that was red on purpose is not needed: the check is tested with a made-up folder
4. A screen registers itself with one line, so that T-077 to T-082 get their captures without touching this → `ScreenshotTests`
5. No picture is ever taken into the repo by this → `git status` in the run

**Must-hold:** none

**Notes:** Also small (from T-011): in a fresh work folder `meta.py check` is red ("Assets/Plugins.meta belongs to nothing") until `client/ci/prepare.sh` ran; let it say so, and `client/README.md` too. The tests of today use `-nographics`, so `ScreenshotTests.Gallery` gives only `layout.json`. Known way: `xvfb-run`, `-force-glcore`, `LIBGL_ALWAYS_SOFTWARE=true` (research first whether 6000.3 has something better, R19). Pictures of a screen are text too: the scan looks at names and texts of the layout file, and no test shows an account. Keep the whole run under 12 minutes.
