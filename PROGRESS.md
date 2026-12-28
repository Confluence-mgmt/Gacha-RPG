Mode: away
Heartbeat: 2026-12-28T10:49Z | T-107 on main, T-108 and T-133 approved, T-178 started, reviews of T-110, T-135, T-160
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`), up to eight agents: the person, 27 December, "we can spin up more agents, work on more tasks", as long as correctness and quality hold.

## Now

- **New here? Read `docs/HANDOFF.md` first.** It has the order of work, the reasons and everything the old chat knew.
- Of phases 0 to 6 most of what needs no cloud server, no phone and no store account is built. 123 of 177 tickets are merged. No phase is closed yet: every finish line needs a phone (T-008, T-009).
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
| T-160 | PR 211: review running, session_018x5PzdrUYuxWTTtLLLqepW | claude/T-160-painted-effects |
| T-175 | PR 206 APPROVED at `fd5d3a18`, in the merge queue; builder session_018x5PzgKYnbjjR8HmrstyKr | claude/T-175-report-button |
| T-163 | PR 202 REFUSED at `25b9b7a5` (sideways jump at the edge): session_018x5PzhhgaYB89qtCBpecih repairs, session_018x5PzfnpqwKCfERmnJpTTr looks again | claude/T-163-enemy |
| T-041 | PR 203 APPROVED at `d40a039a`, in the merge queue | claude/T-041-outlines |
| T-118 | PR 197 APPROVED at `f4430fa2`, in the merge queue | claude/T-118-link-ending |
| T-113 | PR 201 APPROVED; its merge was cut off at 15 minutes (client-2), goes again after PR 218 | claude/T-113-app-purchase |
| T-106 | PR 199 APPROVED twice at `39331ae9`, in the merge queue | claude/T-106-apple |
| T-120 | PR 204 APPROVED at `e546cd65`, in the merge queue; Google's library stays switched off until the person's yes | claude/T-120-sign-in |
| T-132 | PR 207 APPROVED at `56dbd8ce`, in the merge queue after PR 214 | claude/T-132-faster-items |
| T-162 | PR 209 REFUSED at `ce2a28b2` (freezes after another Arts): session_018x5PzfKEAPmFT124XKM8Dq repairs, session_018x5PzeQbqxHewNUyJHo257 looks again | claude/T-162-showcases |
| T-176 | PR 208 APPROVED at `c8e27b98`, in the merge queue after T-132; builder session_018x5Pzfvf8qhV4PmxriRMMb | claude/T-176-validator |
| T-177 | PR 215 REFUSED at `a2cce873` (a test that fails now and then): session_018x5Pzh8BwQst4KGED1nk8M repairs, session_018x5Pzewq3bTrYxSu8bRk8n looks again | claude/T-177-names |
| T-133 | PR 213 APPROVED at `ab6da65b`, in the merge queue after T-132 and T-176 | claude/T-133-growing |
| T-119 | PR 212 approved twice at `60d82e8f`; session_018x5Pze3Ne2H9kb1gRpApYf repairs two lock-outs and joins T-120, then a last look | claude/T-119-move-account |
| T-108 | PR 210 APPROVED twice at `72ccdf22`, in the merge queue | claude/T-108-refund |
| T-168 | PR 195 APPROVED twice at `2c2ebd33`, in the merge queue after T-118 | claude/T-168-login-desk |
| T-110 | PR 221 at `a203a375`: two strict reviews running; builder session_018x5PzfxtaPHcKYmNcUXdJw | claude/T-110-packs |
| T-111 | PR 217, building, session_018x5PzeBpttWr38Fed5jq66 | claude/T-111-direct-pulls |
| T-112 | PR 220, building, session_018x5Pzhr9ZbCPisadj4PxpR | claude/T-112-purchase-desk |
| T-135 | PR 222 at `73d158e6`: review running; look 8 of 14 after three rounds, the person looks; builder session_018x5PzgyfiszMGthtmf1CZ4 | claude/T-135-signs |
| T-070 | building, session_018x5PzgVcXF32CVAcUeNXR6 | claude/T-070-defenders |
| T-144 | PR 219, building, session_018x5PzdSBZJVSCapXLaNYG2 | claude/T-144-one-hero-banner |
| T-109 | building on T-106, T-107, T-108, migration 0043, session_018x5PzgKWJNbE669xddW5hH | claude/T-109-notices |
| T-115 | building on T-113, T-108, migration 0044 if needed, session_018x5PzhNmncSJ4tkFaGuDHs | claude/T-115-my-purchases |
| T-178 | The sim is made faster, because the cost test is red on GitHub's slow machines: session_018x5Pzg66fNh5vD5amnLrP5 | claude/T-178-faster-tick |
| repair | PR 218 (ten parts, NUnit runs only what it is asked) goes first; PR 216 APPROVED (hero picture flat) was red only by the cost test, goes again | claude/fix-hero-picture-flat |

T-031: its first part is on main (PR 155). The rest is written anew after T-158.

## Order into main

See `docs/HANDOFF.md`, part 3, then `docs/ROADMAP.md`.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-178 |
| Ruling | R103 |
| Migration | 0038 (0036 is T-108, 0037 is kept for T-177, 0035 is T-175, 0033 is T-118, 0034 is T-168, 0031 is T-174, 0024 is T-104, 0026 is T-105, 0029 is T-164, 0030 is T-148; 0027 and 0028 are on main) |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |

## Numbers

| Tickets merged | Bugs found after a merge |
|---|---|
| 123 | Three red things in Unity (handoff, part 4) |

## For the person's report (away since 28 December, 06:42 UTC, for about 10 hours: no pings, one report when they are back)

- Their words on Kaeda: "The latest animations and Film 7 stuff look great"; the bare right side of the film puzzled them. Next film: only with effects, side by side.
- Android: PR 189 is merged. When `client` is green on a main that holds PR 184 too, start phone.yml once (terms: R101), read the result, repair, and have the file ready with short steps.
- Question for them: Google's sign-in library (T-120) stands under Google's own terms, like the SDK. May we use it (ten small libraries, for "Sign in with Google" on Android)? Until then it stays switched off and out of every build.
- Found by attackers before any player: a thief could have deleted an account 12 days too early (T-118); a paid tap could have locked the shop until a restart (T-113); the old age answer (T-098).
- Show them: the sheet of the 23 heroes as black outlines (art-src/outlines/sheet.png, PR 203); 13 of them are proposals and need their yes.
- Question for them (T-121): Unity's purchasing package `com.unity.purchasing` needs a yes to Unity's terms. It opens the real store window; without it we build two bridges of our own.
- Main compiles in Unity again since 07:20 (client run 52241016114).
- Not without them: any purchase (True Arts picture: plan ready, at most 1.00 dollar), T-009, sharing, their computer.
- They want far more than three things done in these ten hours: "20 or 30 more tickets" as a rough size. Next to start: T-162 (after T-161).
- Fault of mine: nine helpers meant for cloud machines started on the one computer here and switched the folder of the notes to another branch. Seen after a minute, stopped, nothing lost, started again in the right place.
- Unity on main was red from 08:57 on: Kaeda's movement picture came in as a cube map, so no fight could start in the real app. PR 216 repairs it.
- True Arts and Super Arts of Kaeda still show the grey stand-in in the app until their pictures are paid for and approved; a fresh judge called it unfinished.
- Signs over the fighters (T-135): all are recognised, but blind judges give the look 8 of 14. Show the person a picture and ask if drawn ones are wanted.
- This morning the check took twice as long: our test tool ran all tests twice from 2,000 on without saying so. Found and repaired (PR 218).
- To decide or be shown: her Arts painting stands .8 s by our config, 1.6 s in film 7 (T-162).
