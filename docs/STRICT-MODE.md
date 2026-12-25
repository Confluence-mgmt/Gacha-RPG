# Turning the dials up

This kit is relaxed on purpose. Turn these up **before** the first ticket that stores a real person's data, takes money, or
opens the thing to the public. Mark that ticket in the roadmap now, so nobody runs past it.

| Dial | Relaxed (this kit) | Strict |
|---|---|---|
| Repo | Anything | Private, main protected on the host |
| Merge | The agent merges an approved commit | The host demands the check on an up-to-date branch. A person approves what touches money or user data |
| Notes | `save-notes.sh` pushes them to main | They go through a pull request too, because a protected main refuses the push |
| Review | One reviewer | One more, who thinks like an attacker, on risky code |
| After a fix | The new commits are reviewed | The whole change is reviewed again |
| Checks | One command | The same, plus static analysis and a check of the libraries used for known holes |
| Must-hold list | Three to five lines | Every line has a test, and the reviewer breaks each touched line on purpose |
| Decisions | Rulings, and a page for hard-to-undo ones | A page for each decision, with options and evidence |
| Borrowed things | A row in `docs/BORROWED.md` | The same, checked by a second agent before the commit |
| Secrets | Never in files or messages, common ones found by the lint | A real secret scanner, over the whole history. A secret that was public once is replaced, not only deleted |
| Making a private repo public | The person | The same, after a scan of the whole history: old commits become public too |
| Another model as a judge | Fine for taste and bugs | Never counts as the person or the real testers a gate names |

We have not run this kit in strict mode ourselves. The strict column is our best guess.
