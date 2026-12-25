# Recovery: bring everything back

Always on. Follow this at the start of a session and after a limit, a crash or a restart.
Marks: **[proven]** worked again and again in one project. **[once]** done once, it worked. **[guess]** our best idea, not tried.

## Before it happens

1. **After every step: commit and push.** `scripts/save-work.sh "<what>"` for work, `scripts/save-notes.sh "<what is going on>"` for the notes. [once: after 31 hours of standstill nothing was lost, but five builders had work that was not committed and three had commits only on that machine. The scripts came afterwards]
2. **Write down who does what:** agent, branch and work folder in `PROGRESS.md`, and `approved <commit>` in the ticket index. What only the chat knows is gone when the chat is.
3. **Set wake-ups ahead, into this same chat**, if your tool can send a later message to itself. [guess: made a rule after the standstill, not yet tested by a second one]
   - One about 50 minutes ahead. When it arrives, set the next one. [proven for short silences. It did not bring us back after the usage limit, hence the ladder]
   - A ladder further ahead: 6 hours, 1, 2, 3, 5 and 7 days. A limit also stops the turn that would have set the next one, so these must exist before. Some limits last a week.
   - Text: "Wake-up. If agents are running, renew the wake-ups and end the turn. If nothing runs, follow docs/addons/RECOVERY.md."
   - The person pauses the project, or it is finished: cancel them all.
   - No such tool: tell the person once that they have to paste prompt 3 from `START.md` after a limit.
4. **Never a schedule that opens a new chat.** It did, and two chats ran one project. [proven]
5. **Watch the limit.** If your tool shows usage, turn the dial down in time, and let everybody save before it runs out. [guess]

## After it happened: in this order

**1. Read** `PROGRESS.md`, then `docs/tickets/README.md`. `Mode: paused` means stop here.
Is another chat running the loop? Assume yes if the Heartbeat is under 90 minutes old and not yours: change nothing, ask the person. But if the person pasted prompt 3 or 10, or said that you are the only orchestrator, that is the answer: go on. After a crash the Heartbeat is always fresh.

**2. Look.** This changes no work:

```
scripts/status.sh
```

Without GitHub only files that are not committed are marked: a commit on a branch is as safe as it gets here. Tell the person once that a second copy of the folder elsewhere would help.

A new machine has no old work folders. Then only what was pushed is left, and the branches on GitHub are the place to look.

**3. Is main healthy?** `status.sh` shows its check. Without GitHub run `scripts/check.sh` on main. Repairing main comes before everything else.

**4. Save what lies around.** For each folder marked `AT-RISK`, in one line, so that nothing runs in the wrong place:

```
cd <folder> && scripts/save-work.sh "Saved after a stop, not finished"
```

If the folder says "no branch": `cd <folder> && git switch -c <new branch name>` first, then the same.
If it stopped in the middle of a clash, read it before you do anything. The main folder's notes go with `save-notes.sh`.
A branch that has commits only here and no folder: `git push -u origin <branch>`.

**5. List the open changes** and give each its next step: approved and unchanged, goes to main. Green without a review, needs a reviewer. Red, needs its builder. Aimed at another branch than main, correct the target.

**6. Wake the agents.** Send each one from the table in `PROGRESS.md` a message: "We were stopped. Your work is saved at `<commit>` on `<branch>`. Read it, say in one line where you are, go on." They still know what they were thinking. [once]
Where that is refused or the agent is gone, start a new one on the same branch, with the ticket and that same sentence. Never two agents on one branch. Not all at once: respect the dial.

**7. Merge what is approved**, together if there are several: `scripts/merge-group.sh`. Only commits whose approval is written down. If you cannot find the approval, have it reviewed again.

**8. Start the free tickets**, set the wake-ups anew, write the Heartbeat.

**9. Write the lesson** in `docs/LESSONS.md`: how long, why, what was at risk, what stops it next time. Then tell the person in three lines: it runs again, what was lost (or nothing), what goes on now.

## A pause the person asks for

[once]

1. Everybody finishes the step they are on, saves, pushes, and reports: commit, done, open, next step. No new starts. Reviews under way give their verdict.
2. Merge what is approved and green. Leave the rest on its branch. Do not rush a half thing into main.
3. Cancel all wake-ups. They would start the work again.
4. Copy what lies only in `/tmp` or on this machine and is still worth something.
5. Write `docs/HANDOVER.md` for somebody who knows nothing: what works on main, a row for each open branch (commit, state, verdict, next step), the order into main, traps, questions for the person, what lies only on which machine. Mark each approval with its commit.
6. `Mode: paused` in `PROGRESS.md`, `scripts/save-notes.sh`, `scripts/status.sh`: nothing may be at risk.
