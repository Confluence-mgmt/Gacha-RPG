# Stop hook (Claude Code in a terminal)

Optional. We used neither this hook nor `/goal` in the project this kit comes from: the rules in `AGENTS.md`
and wake-ups into the same chat were enough. If you want more, try `/goal` first (end of `START.md`): it is built in and
needs no setup. This hook is the fallback.

This makes "never end a turn with work left" automatic. When the agent tries to end its
turn, the hook sends it back to work, unless the file `.loop/can-stop` exists.

## Switch it on

Copy `settings.json` from this folder to `.claude/settings.json` in the project
(or merge the "hooks" part into the one you have). Restart the session.

## Switch it off

Delete the "Stop" part from `.claude/settings.json`, or create `.loop/can-stop`.

## Limits

- It works in Claude Code. Other agents and the Claude app's cloud sessions may ignore it.
  There, the rules in `AGENTS.md` do the same job by instruction.
- It gives up after 30 blocks in a row. Every block is a paid turn, so the cap keeps a confused agent from burning usage.
- It cannot beat a usage limit.
