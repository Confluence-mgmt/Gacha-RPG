## T-152 Proof for the art tools that make the figures

**User:** Every hero comes out of the tools as it was approved

**Lane:** parallel

**Read:** This file is enough. It holds what the review of PR 150 (T-030) left over.

**Borrows:** T-030

**Owns:** `tools/art/post/`

**Stays out of:** `client/`, `art-src/`, buying pictures. The missing record of `art-src/u01/finishes/` comes with T-031

**Blocked by:** T-030

**Done when:**
1. The `grid` command takes `rows`, `frame` and `crown` from `figure.json`; leaving out any of them turns a test red → `test_grid_command_uses_figure`
2. The papers of a still need prompt, model, date, terms and cost; where the picture is present, the canvas, the rows and at most 48 colors are checked → `test_the_first_ten_stills_have_their_papers`
3. `feet` is checked against `frame`, or 256 when it is missing; a wrong kind gives a clear word, no crash → `test_feet_are_always_checked`
4. `rows` of 0 is refused, and merging two colors keeps the count → `test_grid_edges`

**Must-hold:** 1, 2
