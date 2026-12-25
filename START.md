# Prompts to paste

The two you need most: **1** to begin, **3** when everything stood still. To put it away for a while: **9**, and later **10**.

A few words you will meet: the *orchestrator* is the agent that leads. *Main* is the finished version of the project, a *branch* is somebody's copy with unfinished work. A *commit* is a saved step, *push* sends it to GitHub. *Merge* puts a branch into main. An *add-on* is a page of extra rules.

## 1. Kick-off (first message in a new project)

```
You are the orchestrator for this project. Read AGENTS.md, SPEC.md and
docs/LESSONS.md.

Do these in order:
1. Ask me at most two questions about how we work, in one message together
   with step 2:
   - Is the code on GitHub, and is it public or private? Or no GitHub: then
     tell me that nothing is saved outside this machine.
   - How much of my usage may this take: small, medium or full?
   Decide the add-ons yourself from my answers and the spec, and write them and
   the dial into the first lines of PROGRESS.md.
2. Ask everything else you need to build this, in the same message. Only where
   a wrong guess would cost real rework, and only things I can answer: what I
   want, money, legal, public steps, taste. Professional questions you decide.
3. No git repository yet? `git init -b main`. Fill in part 2 of
   scripts/check.sh, so one command builds the project and runs its tests. No
   test exists yet: add one tiny placeholder, the first ticket removes it. Show
   that the check goes red when you break something, and green again after.
4. Fill in docs/MUST-HOLD.md. Move the kit's README.md to docs/KIT.md and write
   a short README for this project. Then, once, commit everything on main as
   the setup commit, scripts and hidden files too, and push it if there is
   GitHub. From then on main changes only as AGENTS.md says.
5. Write docs/ROADMAP.md: all phases, each with a finish line I can check.
   Write my taste into docs/VISION.md, in my words.
6. Write the tickets of the first phase, cut so that several can be built at
   once, and a rough list for the second. Save with scripts/save-notes.sh.
7. Show me the plan in plain words, on one page. Wait for my go once.
```

## 2. Go (after you like the plan)

```
Go. This covers every phase in the roadmap: no stop between phases. Run the
loop as AGENTS.md describes. Never end a turn while a ticket is free and
nothing is running. Set the wake-ups from docs/addons/RECOVERY.md now, into
this same chat. Stop only for the reasons listed in AGENTS.md.
```

## 3. A limit or a crash stopped everything

```
We were stopped, by the usage limit, a crash or a restart. Bring everything
back. Follow docs/addons/RECOVERY.md step by step: read PROGRESS.md, run
scripts/status.sh, see that main is healthy, save and push what lies in the
work folders, list the open changes, wake the agents or start new ones on the
same branches, merge what is approved, set the wake-ups, write the lesson.
Then go on with the loop. Tell me in three lines what was lost, if anything,
and what is running now.
```

If the old chat is gone, open a new one in the same project, tell it that it is now the only orchestrator, and paste the same prompt.

## 4. Before you go away (once per phase is enough)

```
I am away for <N> hours. Away mode. Before I go: list every tool, site and
kind of action the coming work needs that was not used yet in this chat, and
use each once now, while I can approve it. Tell me what will still stop and
ask. Write "Mode: away since <time>, main at <commit>" in PROGRESS.md.

Standing approvals for this project: you may edit any file in the project
folder, in its work folders beside it (<project>-T-...) and in your temp
folders under /tmp, run its build and test commands, commit, push any branch of this
project's own repository, and merge changes that passed the check and an
independent review. Anything else that is blocked: park it, write it in
QUESTIONS.md, and keep going. Do not wait for me.
```

## 5. Back

```
I am back. Set "Mode: here" in PROGRESS.md. Short and in plain words, since
the commit where I left: what works now that did not before, what went wrong,
what you decided without me, and what needs my answer.
```

## 6. My feedback (say it as it comes)

```
Here is what I think, as it comes: <...>
Write what is about taste or direction into docs/VISION.md, in my words. Turn
the rest into tickets. Tell me in a few lines what you understood.
```

## 7. It went quiet, but there was no limit

```
The loop stopped with work left. First start every free ticket. Then tell me
when and why the last turn ended, which rule in "Keeping the loop alive" was
broken, and what you changed so that it does not happen again.
```

## 8. Speed check (after ten or so merged tickets)

```
Do not stop what is running. For the last ten merged tickets: where did the
time go? Writing, waiting for the check, review, repairs after a red check,
waiting in line to merge, waiting for me. Then take the change that gains most
without losing correctness, tell me which and why, and measure again after ten
more. Tell me if the dial should go up or down.
```

## 9. More or fewer agents, or a pause

```
Set the dial to <small | medium | full>.
```

```
Pause. Let everybody finish the step they are on, save and push. Start nothing
new. Merge what is approved. Cancel the wake-ups. Then write docs/HANDOVER.md
as docs/addons/RECOVERY.md describes, "Mode: paused" in PROGRESS.md, and tell
me when nothing is at risk.
```

## 10. Go on after a pause

```
We go on. Read AGENTS.md, PROGRESS.md and docs/HANDOVER.md, look with
scripts/status.sh whether they are still true, set "Mode: here", and go on
with the loop in the order written there. You are the only orchestrator. Tell
me in three lines where we are and what you start first.
```

## Optional: /goal in Claude Code

A separate small model looks after every turn whether the condition is met and starts the next turn if not. We did not use it in the project this kit comes from, so we cannot say how well it does. If you try it, type this yourself instead of prompt 2:

```
/goal every ticket in docs/tickets/README.md is merged or waits on the person, shown by printing that index, and the check of main is green, or stop after 150 turns
```
