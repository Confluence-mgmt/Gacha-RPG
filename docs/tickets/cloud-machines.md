# For everybody who works on a cloud machine of their own

One orchestrator plans, has reviewed and merges. You have one ticket. This page and your brief are the frame; `AGENTS.md`, your role in `.claude/agents/` and the ticket hold as always.

**Speaking.** Never use `send_message`: it waits for an approval in the app, and nobody is there. Write questions and the report as your last normal message and end the turn; the orchestrator reads it there. A question does not stop you: take the smallest safe way, name it, go on. Stop only when the ticket itself would be changed, or at a one-way door (money, legal terms, publishing, deleting data, accounts, keys, messages to others).

**Files.** Needed files outside "Owns": the smallest change, named in the report. Never touch `PROGRESS.md`, `QUESTIONS.md`, `docs/tickets/README.md`, `docs/RULINGS.md`, `docs/LESSONS.md`.

**Builders**
- Only your branch, from the newest `origin/main`; join main again before the last push. Test first, red, then the smallest code. Never weaken, skip or quarantine a test. At least 10 breaks of your own.
- A draft pull request against main (`gh api`, REST only). The tests near the change are green on the final commit. Risky work (the list in `AGENTS.md`) also `bash scripts/ci.sh` until green: a save starts no check. Do not merge.
- In `client/`: no NUnit attribute newer than Unity's NUnit 3.5; check each Unity call against the version in `client/ProjectSettings/ProjectVersion.txt`.
- Commits end with the two lines from your brief, the pull request with its footer. No name of a model anywhere.
- Report, at most 12 lines: full commit, link, each "Done when" with its test, breaks, what you decided, files outside "Owns", what the next ticket must know, what is open, what only Unity or a phone can show.

**Reviewers**
- Change, push and comment nothing; breaks only in a local copy. Look at everything in round 1: round 2 sees only the repair (R100).
- What stops a merge: a wrong result for players, lost or wrongly spent money, private data, danger to health, a broken build, something visibly wrong. The rest is one line each for the follow-ups.
- Try a throwaway merge with the newest main. At least 10 breaks; name those that no test notices.
- Verdict, at most 16 lines: APPROVE or REQUEST CHANGES with the full commit, blockers first with the smallest repair, follow-ups, breaks, what was not checked.

**Everybody.** No money and no paid service, although this environment could. No key, no personal data, no name of another game. No third-party skill, plugin, action or MCP server (R24). No `git stash`, no force push, no deleting by script. Never start, repeat or cancel a workflow, except the check through `scripts/ci.sh`. Attacks only against a server you started on 127.0.0.1. Stop only processes you started, by their id.

**Tools.** `bash scripts/setup.sh` if something is missing; `export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet`; `client/ci/prepare.sh` before client tests; pictures come by Git LFS. Narrow filters while building.

**Commands that ask for a permission stand still for ever**, because nobody answers in the app. So: plain paths, no `..` behind a `*`, read files with Read and Grep, stay inside the repo and your scratchpad. What still asks is left out and named under "not checked".
