## T-170 The picture tool refuses what the north star forbids

**User:** No credit is spent on a picture that skipped a step

**Lane:** serial

**Read:** `docs/ART_NORTH_STAR.md`, `docs/ART_EVIDENCE.md` ("Models", "Traps"), `tools/art/jobs/README.md`, rulings R89, R95, R96

**Borrows:** The purse, the ledger and the review of our own job tool

**Owns:** `tools/art/jobs/`

**Stays out of:** buying anything, `docs/RULINGS.md`, the mannequin (T-171), the judges (T-172)

**Blocked by:** T-158

**Done when:**
1. A paid job for a figure is refused without a filled brief, a mannequin that passed, and the person's yes to a sum that is not used up → `test_no_brief_no_picture`
2. The limits for one hero and step hold whatever the words or the name of the job are: 2 ideas, 8 drafts, 4 finals, 1 repair, 1 dollar → `test_the_limit_of_one_picture`
3. A reference without a passed verdict is refused, and so is a finished picture sent to be painted again as a whole → `test_no_fault_is_handed_on`
4. A repair is cut out, enlarged, painted and pasted back by our script; every pixel outside the mask is the old one → `test_nothing_outside_the_mask`
5. The draft model is known; size, quality and PNG are always named; another model in its place is switched off; the request number is written before anything is sent again → `test_what_is_sent`
6. The verdicts of step 5 are read from observations by the rules, never typed in as "good" → `test_the_rule_decides`

**Must-hold:** 1, 2

**Notes:** Everything is proven with the pretend seller, no money. A picture without a figure (menu, item, effect) needs brief and limits, not the mannequin.
