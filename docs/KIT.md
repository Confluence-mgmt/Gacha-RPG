# Loop Kit 2 (relaxed)

A starter folder for building any project with AI agents: you say what you want, one agent leads, many build, others check
their work, and it keeps going while you are away.

It is for games, experiments and side projects. Before it holds money or real people's data, see `docs/STRICT-MODE.md`.

## How to use it

1. Copy this whole folder and give it your project's name. Take the hidden files along (`.claude`, `.gitignore`).
2. Write what you want in `SPEC.md`. Rough is fine.
3. Open the folder with your agent and paste prompt 1 from `START.md`.
4. Answer once, look at the plan, paste prompt 2. From there it goes through all phases by itself.

If everything stood still because of a usage limit or a crash: paste prompt 3. To put the project away for a while: prompt 9, and prompt 10 to go on.

You will be asked only about money, legal agreements, public or irreversible steps, and taste.

## What is new in version 2

It comes from one real project: 118 finished tickets in a few days, up to about 25 agents at once.

- **It gets up again.** With GitHub, everything is saved outside the machine after every step (without GitHub it is only on your machine), and one page says how to bring it all back. A usage limit once stopped us for 31 hours.
- **"Merged" is really merged.** A script joins, checks and merges only what a reviewer approved, then looks whether it arrived. Several changes can go in together.
- **It borrows first and decides by itself.** It looks for the best existing thing before making one, and does not ask you professional questions.
- **It remembers your taste** (`docs/VISION.md`) and its own small decisions (`docs/RULINGS.md`), so many agents build the same thing.
- **Reviews that find things.** The reviewer breaks the code on purpose to see whether a test notices. In our project reviewers found about 140 bugs before the merge. Only a few got past them.
- **A blind judge** for everything you look at: an agent who knows nothing and gives honest marks.
- **A dial for speed:** small, medium, full. More agents eat more of your usage.
- **Licences are read before the download.** We had to take back 62 sounds.
- **No stop between phases.** Version 1 stopped there and wrote tickets for one phase only. That was wrong.

## What is proven and what is a guess

All of it comes from one project, so "proven" means "worked there again and again", not "works everywhere". The add-ons mark their lines **[proven]**, **[once]** or **[guess]**. The short version:

| | |
|---|---|
| Proven | Own work folder for each agent. The reviewer who breaks things. Merging the joined state, history kept. Heavy work on GitHub's machines. Numbered rulings. No stop between phases |
| Done once | Bringing everything back after a limit. Several changes merged as one group (by hand). One builder joining big branches. The blind judge |
| Guess | Wake-ups set days ahead. The numbers behind the dial. Strict mode. `/goal` and the stop hook, which we did not use |
| New here | The scripts were written anew for this kit from the ones we used. They were tested in a pretend project with a pretend GitHub, and a fresh agent built a tiny project with them, without GitHub, through a pretend crash. Not yet with the real GitHub. Try them with one small ticket first |

## What is in the folder

| File | What it is for |
|---|---|
| `SPEC.md` | What you want built. You write this |
| `START.md` | The prompts you paste |
| `PROGRESS.md` | Where the work stands |
| `QUESTIONS.md` | What waits on you, and what was decided without you |
| `docs/VISION.md` | Your taste, in your words |
| `docs/ROADMAP.md`, `docs/tickets/` | The plan, and one file for each piece of work |
| `AGENTS.md` | The rules every agent follows. Short on purpose: long rule files get ignored |
| `docs/addons/` | More rules, read only when needed: recovery, GitHub, many agents, visual work |
| `docs/RULINGS.md`, `docs/decisions/` | Small decisions in one line, big ones on a page |
| `docs/BORROWED.md` | What came from elsewhere, and why we may use it |
| `docs/MUST-HOLD.md`, `docs/LESSONS.md` | What may never break, and traps already paid for |
| `.claude/agents/` | Worker, reviewer, judge |
| `scripts/` | The check, saving, merging, taking turns |
| `optional/` | Checks on GitHub, and a stop hook |

The scripts run on Linux and macOS, on Windows inside WSL (Linux inside Windows, from Microsoft, free). They need `git`, `python3`, and for GitHub its command line tool `gh`. The agent looks after that.

## What always stops it

Your usage limit, and everything left waiting on you. No setup avoids the first. With this kit it should cost only the waiting time, not the work.

## Where the rules come from

- One project built with version 1, and everything that broke in it.
- Anthropic, "Effective harnesses for long-running agents" and "Harness design for long-running application development".
- Claude Code docs: subagents, scheduled tasks, `/goal`, best practices.
- The Ralph loop (Geoffrey Huntley): keep going, with progress on disk.
