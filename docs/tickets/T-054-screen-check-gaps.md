## T-054 Four gaps in the screen check

**User:** nothing to see: a bad screen is noticed, a good one is left alone

**Lane:** parallel

**Read:** This file and `tools/ui/README.md`. Found in the second review of T-038

**Borrows:** `tools/ui/` as it is

**Owns:** `tools/ui/` `scripts/check.d/62-ui.sh`

**Stays out of:** everything else

**Blocked by:** T-038

**Done when:**
1. A lone outlined "I", ".", "!" or "Il" is not a false alarm: `beside` in `measure.py` looks 4 px outside the line box too → `test_lone_outlined_letter`
2. `painted: true` on a box that is one flat color is red, and a named color must be the one in the picture → `test_painted_is_no_way_out`
3. A text wholly behind a mask without `scroll`, and two equal boxes in one place, are red → `test_hidden_behind_mask`, `test_equal_boxes`
4. A text with faint contrast still gets its ink compared (`check.py`, `elif not f or f.value`) → `test_faint_text_ink`
5. 1,000 honest texts in Barlow Semi Condensed and Saira Condensed give no false alarm. A command of its own, not in the fast check → `tools/ui/README.md`

**Must-hold:** none
