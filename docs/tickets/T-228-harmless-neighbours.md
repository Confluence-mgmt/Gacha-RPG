## T-228 The app is handed over when only harmless neighbours look like a key

**User:** I get the app to install, and nobody gets a key with it

**Lane:** serial

**Read:** This file, T-202, `tools/phone/README.md`, `tools/phone/check_app.py`

**Borrows:** `public()`, `tell_across()` and `NEIGHBOURS` of the check

**Owns:** `tools/phone/`

**Stays out of:** the rules of gitleaks, the look at each text alone, the search for the login and the licence

**Blocked by:** T-211

**Done when:**
1. The find of run 52366169472 (`generic-api-key`, `16373cf0b18f`, twelve texts, each public) no longer stops the hand-over → `test_phone.py`
2. Another version of the app, whose texts stand in another order, is not stopped by a new find of the same harmless kind. What passes: each text over which it goes stands whole in Unity's own files or in the commit of our public repo, and none of it is a value of the login. The log still says each time what passed and why → `test_phone.py`
3. Still stops: one text that is not public, one that could not be read, more texts than were looked up, a key that stands whole in one text (also in one of our own), a login value cut over two texts → `test_phone.py`
4. The next phone run on main hands over `game.apk`

**Must-hold:** 2, 3

**Notes:** Run 52366169472 built both files; the last check was the only red step. Each try costs about an hour of a Unity machine. Reason for 2: a text that everybody can read already gives nothing away through the app; a key in our own repo is the task of the check of the repo, which looks at each commit. If the reviewer finds a hole in that thought, only 1 is built. Built beside T-211 by order of the coordinator: only the merge waits, because both touch `check_app.py`.
