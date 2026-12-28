## T-202 The last check of the app names what it finds

**User:** I get the app to install, and nobody gets a key with it

**Lane:** parallel

**Read:** This file, `tools/phone/README.md`

**Borrows:** `tools/hygiene/`

**Owns:** `tools/phone/`

**Stays out of:** the rules of gitleaks for the repo, the Unity runs

**Blocked by:** T-173

**Done when:**
1. The file in which IL2CPP keeps all texts of the program is read by its own table: each text is looked at alone, and an unknown or cut file stops the hand-over → `test_phone.py`
2. A planted key in a text or a name is found; two harmless texts side by side are not → `test_phone.py`
3. A find names rule, length and a fingerprint, never the value
4. A phone run on main hands over `game.apk`

**Must-hold:** 1, 2

**Notes:** Run 52322011484 built both files, 105 MB each. The check stopped them for "generic-api-key" in `global-metadata.dat`. Not one value of the login was in there.
