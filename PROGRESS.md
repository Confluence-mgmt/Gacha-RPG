Mode: away
Heartbeat: 2026-12-28T18:35Z | Five pull requests in review, T-210 first
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`), up to eight agents: the person, 27 December, "we can spin up more agents, work on more tasks", as long as correctness and quality hold.

## Now

- **New here? Read `docs/HANDOFF.md` first.** It has the order of work, the reasons and everything the old chat knew.
- Of phases 0 to 6 most of what needs no cloud server, no phone and no store account is built. 124 of 184 tickets are merged. No phase is closed yet: every finish line needs a phone (T-008, T-009).
- R102: up to 15 pull requests, builders on cloud machines. What is approved goes into main first.
- The shaky arena test is cured (PR 177). Unity on main: the run of `6528a0f1` has two red tests left and no picture fault (99 of 99). One is cured by T-167, which that run did not have yet; the other is T-169, and there the app itself works. T-169 is being built (branch `claude/T-169-portal-sound`).
- Pictures: 15.66 of 39 dollars spent, all of it on main. Only one branch buys at a time. The other nine heroes wait for the person's yes.
- The Super Arts picture of Kaeda is refused by the person (R95). The person, 27 December: **no picture is bought until a researched, fixed way of making art stands in the repo** (`docs/ART_NORTH_STAR.md`, R97). The page stands; T-170, T-171, T-172 make it real. The person sees 37 dollars at fal.ai; by our ledger 15.66 of our limit of 39 are spent.
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why: it runs. A new session took over on 27 December, 19:00Z, and is the only orchestrator.

## Agents at work

Running: builder of T-160; on extra cloud machines (the person said yes on 28 December): the sessions named below; they never message, read them with list_events (kinds result). Unity was wholly green on `bd617011` (run 52178799681). The others wait for a fresh agent; details in `docs/handoff/open-work.md`. All of it is pushed, no work folder is needed.

| Ticket | Next step | Branch |
|---|---|---|
| T-160, T-179 | PR 274 at `4b5a7f31`: not ready (squares in the fire, no blind judge yet). Ruling R107 given; local agent a1c4be0348e798a03 goes on, worktree `/home/user/Gacha-RPG-T-160`. PR 211 stays open until then | claude/T-179-film-7-fire |
| T-201, T-204 | T-201: PR 272 at `85cb4597`, green, review session_018x5PzdcBKzacucS9qxGdZF, builder session_018x5PzfQrVsvDg6yv8W7ANi. T-204 strict: PR 275 at `ab9c5d5a`, needs BOTH: review session_018x5PzdkRuoh5fhovDHZ99i, attack session_018x5PzhHVnQJotJmNnU2nnx; builder session_018x5Pze9M4srXMJMUAGK9nH | claude/T-201-loose-ends, claude/T-204-refund-loop |
| T-189 | PR 248: repair `71f1afea` is right; the join with T-200 breaks the ranking page (missing bust pictures). Builder session_018x5PzdqxYx6STvtN2JJFfv repairs; merges only after T-210, joined once more; then a look at only the change by session_018x5PzhCJ19tw7P5RxB5gkw | claude/T-189-first-session |
| Merge | PR 263 alone (task br9a8f880). Next group name away-21; order: T-210 first, then T-201, T-209, T-208, T-204, T-189 as they are approved | main |
| Unity, T-210 | MAIN IS RED since 17:13 (runs 52345394674, 52352698018, 52356384375). T-210 repairs it: PR 278 at `29fcf584`, builder session_018x5PzfwSkNVAkxhhsWrLC8, review session_018x5PzfyEQJwNNJWPTUdfzB. Merge first, then read the whole Unity run | claude/T-210-unity-green |
| T-208, T-209 | T-208: PR 276 at `94a71306`, builder session_018x5PzgZEojFXqocpzNkW37, review session_018x5Pzd4Fwa4FNmDfQCkSjx. T-209: PR 277 at `093d3cf9`, builder session_018x5PzdUdtwiR8LP3qAZCJS, review session_018x5PzfDMSx5csDYcA6Kb2C | claude/T-208-chain-look, claude/T-209-client-check-room |
| T-134 | Builder session_018x5PzeVrMQe48WBWyCCw5X | claude/T-134-kits |
| Android build | Built (105 MB) in run 52322011484; the last check stopped it for a key-like text: T-202 repairs the check, then a new phone run | main |
| T-202 | PR 263 APPROVED at `df68b2b8`, green; the person said yes on 28 December, 18:23 ("if its ready to merge and in scope ... yes it can merge to main"): merging right after PR 271 (task br9a8f880), then phone.yml. Builder session_018x5Pzf7e9Uar3LCyau6mCF | claude/T-202-phone-key |

T-031: its first part is on main (PR 155). The rest is written anew after T-158.

## Order into main

See `docs/HANDOFF.md`, part 3, then `docs/ROADMAP.md`.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-204 |
| Ruling | R107 |
| Migration | 0049 (0048 T-191, 0047 T-192, 0046 T-074, 0045 T-071, 0044 T-115, 0043 T-109, 0042 T-070, 0041 T-112, 0040 T-144, 0039 T-111, 0038 T-110, 0036 is T-108, 0037 is kept for T-177, 0035 is T-175, 0033 is T-118, 0034 is T-168, 0031 is T-174, 0024 is T-104, 0026 is T-105, 0029 is T-164, 0030 is T-148; 0027 and 0028 are on main) |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |

## Numbers

| Tickets merged | Bugs found after a merge |
|---|---|
| 172 | Three red things in Unity (handoff, part 4) |

## For the person's report

Away since 28 December, 06:42 UTC, for about 10 hours: no pings, one report when they are back. The points are collected in `docs/archive/report-2026-12-28.md`.
