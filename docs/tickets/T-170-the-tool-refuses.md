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

**From the reviews of PR 171 and PR 178:** never a reference, because of a fault: `fall_nano`, `sheet_b` (upper left), `fall_flux` and `sheet_d` (weapon), `key_2b`, `showcase_super_3`, `_7`, `_8`, `_9`, `showcase_true_3`. The purse passes over a newer ruling with an odd number or title (`purse.py:21-28`): refuse every table row whose first cell is not `R<number>`, add `buy, bought, purchase, pay, paid, pictures only` to the title words. `job.py:408` needs the mirror case of `test_the_seed_survives_a_lost_download`.

**From the attacker's last look (PR 185, 28 December), for a later small repair:** (a) an amount in the ledger changed by hand to `-1`, `null` or text and committed blocks every later purchase, also after mending, with no way out named: skip such a value in old versions and count the most it can cost (`job.py`, `_past`, `elsewhere`). (b) Conflict marks in `asset.json`: `restore` stops; the README must say to take the file away first. (c) The same for a ledger reformatted by an editor. (d) No test notices when `_joined` in `reviewed.py` no longer puts a reservation before its later lines.
