# Add-on: more than three agents at once

Marks: **[proven]** worked again and again in one project. **[once]** done once, it worked. **[guess]** our best idea, not tried.

## How many: the dial

One word in `PROGRESS.md`. The numbers count builders and reviewers together. [guess: only "full" was really lived, with up to 25 agents]

| Dial | At once | When |
|---|---|---|
| small | up to 3 | Start here. A small plan, the first tickets, or the limit is near |
| medium | 4 to 8 | Tickets are cut cleanly and the check runs elsewhere or is quick |
| full | as many as free tickets, machine and usage carry | The person said so, `remote.yml` works, wake-ups are set |

- Three things decide: free tickets that share no files, the machine, the usage left. The smallest one wins.
- Finish before starting: no new builder while three changes wait for a review. Reviewing and merging become the narrow place, not writing. [proven]
- Look after every ten merges. More bugs found after a merge, or changes that wait over an hour, means one step down.
- 25 agents used up a weekly limit and all stood still for 31 hours. Slower and steady would have been faster. [once]

## A place for each agent

```
git fetch origin && git worktree add -b claude/T-012-short-name ../<project>-T-012 origin/main
```

(Without a remote: `main` instead of `origin/main`.)

- One ticket, one branch, one work folder, one temp folder `/tmp/<project>-T-012-<role>/`. Two agents once used the same file in `/tmp`. [proven]
- Never `git stash`: all work folders share one list. [proven]
- No deleting by script. Old work folders stay until their work is on main. Then the orchestrator may remove one at a time by its name with `git worktree remove <folder>`, never with `--force`.
- `cd <folder> && <command>` in one line, never in two. [proven]

## A small machine

- Every test, build or picture goes behind `scripts/turn.sh <command>`: as many at once as there are cores, 3 minutes each. Long ones: `--long`, one at a time. [proven with two cores]
- Anything longer than a minute goes to GitHub's machines: `scripts/remote.sh <script>`. A batch of deliberate breaks is one script and one run. [proven]
- Nobody runs the full check here. `scripts/ci.sh` does it over there. [proven]
- A test that measures time goes red on a busy machine. Let it count work.

## The orchestrator's part

- **Give each agent everything it needs in one message:** ticket, work folder, temp folder, rulings, neighbours, what the report must hold.
- **Tell neighbours about each other:** "T-014 also works on the menu, in `folder/`. You own the file `x`." Tell them again when a change lands that they stand on.
- **Shared numbers** (versions, ids, ticket and ruling numbers) come from you. `PROGRESS.md` holds the next free one. A version number is given when a change lands, not when it begins. [once]
- **Write the order into main down** in `PROGRESS.md`. Small and basic changes first, big ones that touch everything last. Only the next in line takes the latest main. [proven]
- **Weigh advice.** Reviewers, judges and builders contradict each other. Decide, write a ruling, pass on the decision with its reason, not the whole report.
- **Act within minutes.** A green or red result that lies around is the biggest waste there is.

## Joining several big branches

When big branches change the same places, one builder joins them all, and nobody else touches those files meanwhile. [once, and it was still under way when this was written]

1. A new branch from main. `git merge` each approved commit, in the order written down.
2. Where git joins cleanly, nothing to report.
3. Where they had to choose between two sides, they write it down: file and line, what each side wanted, what they took, why.
4. The full check, and one test for each such place that needs both sides to work.
5. The reviewer reads only that list and those places, because the rest was approved before. `git show --remerge-diff <merge commit>` shows exactly what was decided by hand, so check that the list is complete.
6. It lands like any other change: approved commit, `merge-pr.sh`.
