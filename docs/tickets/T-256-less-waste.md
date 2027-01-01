## T-256 The same work, without the waste

**User:** The work goes on faster and the plan lasts longer, while every change is tested, reviewed and checked as before

**Lane:** parallel

**Read:** This file, `AGENTS.md`, `.claude/agents/`, `scripts/`, T-072

**Borrows:** GitHub's own `workflow_dispatch`. Claude Code's own setting `subagentPromptCacheTtl` (https://code.claude.com/docs/en/settings-reference)

**Owns:** `.claude/settings.json`, `.claude/agents/scout.md`, `.claude/agents/worker.md`, `.claude/agents/reviewer.md`, `AGENTS.md`, `.github/workflows/check.yml`, `optional/github/check.yml`, `scripts/save-work.sh`, `scripts/save-notes.sh`, `scripts/ci.sh`, `scripts/lib.sh`, `scripts/merge-pr.sh`, `scripts/merge-group.sh`, `scripts/status.sh`, `scripts/proof.py`, `scripts/usage.py`, `scripts/remote.sh`, `scripts/short.sh`, `scripts/check.d/lib.sh`, `scripts/check.d/15-scripts.sh`, `scripts/tests/`, `docs/addons/GITHUB.md`, `docs/tickets/cloud-machines.md`

**Stays out of:** the tests of the game, every time limit, permissions, the choice of model for code, tests, review and judging

**Blocked by:** none

**Done when:**
1. Helpers keep their prompt cache for an hour → `test_usage.py`
2. Saving pushes every time and starts no check. `ci.sh` (risky work) and the merge scripts ask for the full one, once for each commit → `test_merge.py`
3. Nobody can merge unchecked: without a green full check of exactly this commit both merge scripts refuse, and no commit message and no title makes main skip its check → `test_merge.py`, `test_check_parts.py`
4. A green step says one line, a red one its failures, and the whole log is in a named file → `test_check_parts.py`
5. The rules for using less stand in `AGENTS.md`, and a helper for collecting and lists exists → `test_usage.py`
6. `scripts/usage.py` says what each agent used, and never a word of a conversation → `test_usage.py`
7. The merge train: two to six approved commits, one full check of exactly the joined files. Red: it names the parts and the changes that touch them, and takes halves apart until the guilty one is out. Nothing red is checked again → `test_merge.py`
8. Main does not repeat what is proved for the same files, notes alone start only the parts that read them, any doubt and once a day starts everything → `test_proof.py`, `test_check_parts.py`
9. What stands in GitHub's queue is waited for, up to two hours, and called a queue. Nobody waits for the last job → `test_merge.py`

**Must-hold:** 1

**Notes:** Measured on 1 January: 239 helpers wrote 507 million tokens to the cache, 409 million of them again after a pause of more than 5 minutes. Of the last 300 runs of `check` 205 were cancelled, nearly all by the next save.
