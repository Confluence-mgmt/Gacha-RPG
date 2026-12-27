## T-152 Proof for the art tools that make the figures

**User:** Every hero comes out of the tools as it was approved

**Lane:** parallel

**Read:** This file is enough. It holds what the review of PR 150 (T-030) and of PR 155 (Kaeda's showcases) left over.

**Borrows:** T-030

**Owns:** `tools/art/post/`, `tools/art/jobs/`

**Stays out of:** `client/`, `art-src/`, buying pictures. The missing record of `art-src/u01/finishes/` comes with T-031

**Blocked by:** T-030

**Done when:**
1. The `grid` command takes `rows`, `frame` and `crown` from `figure.json`; leaving out any of them turns a test red → `test_grid_command_uses_figure`
2. The papers of a still need prompt, model, date, terms and cost; where the picture is present, the canvas, the rows and at most 48 colors are checked → `test_the_first_ten_stills_have_their_papers`
3. `feet` is checked against `frame`, or 256 when it is missing; a wrong kind gives a clear word, no crash → `test_feet_are_always_checked`
4. `rows` of 0 is refused, and merging two colors keeps the count → `test_grid_edges`
5. The purse is guarded: raising `usd_trial` without a ruling named beside it, or setting `trial_open` to false so that a job escapes the limit, turns a test red; a job over what is left is refused before anything is sent → `test_the_purse_holds`
6. Size, quality and price of a model belong together: a dear picture is never asked for in the small size or the low quality → `test_paid_size_is_sent_size`

**Must-hold:** 1, 2, 5
