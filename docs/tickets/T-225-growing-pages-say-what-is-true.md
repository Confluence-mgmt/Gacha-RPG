## T-225 The pages for growing say what is true

**User:** I understand what my hero needs, where to get it, and what I get for it

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md` (growing), `client/Assets/Game/Units/README.md`, R110

**Borrows:** What is there

**Owns:** `client/Assets/Game/Units/`, `client/Assets/Game/Equip/`, `strings/text/units.en.json`, `strings/text/home.en.json`

**Stays out of:** any purchase, balance (T-134)

**Blocked by:** T-134, T-212, T-215, T-218, T-235

**Done when:**
1. The filter by stars compares what the hero is now, not the last possible rank; "5 stars" finds the 5-star heroes -> `TheStarFilterFindsWhatItSays`
2. Limit break takes several copies or stones at once, as the server does since T-087 -> `SeveralBreaksAtOnce`
3. "Equipment limit" shows what the next break really changes, and new numbers appear after each
4. The third item place is locked with "Opens with 2 limit breaks" or awakening as long as nothing fits it
5. Awakening opens on the way that can be earned now; a tap on a material says where it comes from, with a button that goes there
6. Words: Enhance does not promise Luck; an awakened hero at the highest level reads that it is the highest; the lock of awakening names the stage; materials without use yet say so
7. A line that drops during Auto equip, and Auto team with an empty box, get plain words
8. The power number stands on the team and equipment pages with one line that explains it

**Must-hold:** 1, 2, 4

**Notes:** Finds 2 to 11 of the tester Growth.

From T-238 (29 December): on Evolve, "No connection" closed with Close and not Retry leaves a dead button "One moment"; the same on the sister pages, repaired at the common cause -> `ClosedNoConnectionLeavesNoDeadButton`. The power number (point 8) and the item's "minus" are done by T-218 and T-235.
