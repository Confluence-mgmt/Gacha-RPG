# Handoff, 27 December 2026

From the first orchestrator to the next one. The first chat stopped at its usage limit and will not go on. **From now on you are the only orchestrator.** No timer, schedule or agent of the old chat runs any more.

How to use this page: read parts 1 to 3 before you touch anything, 4 to 6 before you start agents, the rest when you need it. It says what the other documents do not. Where it disagrees with `docs/RULINGS.md`, the ruling is right; where it disagrees with the code or with GitHub, they are right. When part 3 is worked off, move this page and `docs/handoff/` to `docs/archive/`.

Belongs to it: `docs/handoff/open-work.md` (each unfinished branch in detail), `docs/handoff/reviews.md` (the review reports that are still open, in full), `docs/handoff/followups.md` (small things without a ticket), `docs/handoff/story-lines.md` (the story of the first three worlds, to read). A private file with what may not be public was given to the person: ask for it (part 9).

## 1. Where we are, in one minute

- **The game:** Fragments of Infinity (FOI), a mobile gacha RPG. Side view fights with a big boss, raids for up to four, painted menus, pixel figures. The feel of the fight follows one reference game function by function; look, names, story and texts are our own.
- **Done:** 98 of 169 tickets are on main: the whole fight simulation, server with accounts, wallet, summons, growth, equipment, quests, raids, rooms, arena, guilds, friends, missions, mail, support page, privacy, linked logins with a way back, the painted look, all menu screens, light effects for five elements, story scenes. Each was reviewed by an agent that did not write it.
- **Not done:** the ten heroes as real moving figures in the app (only Kaeda's drawings and sheets exist), their final kits, paying with real money, cloud server, builds for phones, real players.
- **Main is healthy** (GitHub's check is green), but **the Unity run on main is red** for three known reasons, all with a repair waiting or a cause written down (part 4).
- **Seven pull requests are open, five of them green.** None is approved. Three more branches have work without a pull request.
- **The limit that stopped us:** weekly usage of the plan, back on 1 January 2027, 02:00 UTC.

## 2. How sure this is

| Mark | Means |
|---|---|
| **[seen]** | I looked at it myself on 27 December, after everything had stopped |
| **[told]** | An agent reported it, nobody checked it |
| **[think]** | My opinion |

Everything in the table of part 3 about commits and checks is [seen]. What a builder says about its own unfinished work is [told] until a reviewer has looked.

## 3. What to do first, in this order

R65 holds: finish and merge before anything new starts. Seven are open, so nothing new starts until five or fewer are left.

| Step | What | Commit | State | What is missing |
|---|---|---|---|---|
| 1 | PR 168, T-167: the check is short again, the race in the Impact test, seven heavy tests out of Unity | `13ad822cdac6b1878fe4db30741b6858ac8db1cf` | green | First review was nearly through and had found nothing that blocks; it must be finished. **First, because it heals two of the three red things in Unity** |
| 2 | PR 175: 13 picture faults of the arena | `eb14d7404a37a1cc35edb582210d67b6f7f1a2c2` | green, 4 files | A short review |
| 3 | PR 170, T-137: every pixel of a figure is the same size | `a2d44391f481e0379711055eab2ce8cd6bffb27f` | green | A full review; one decision (see open-work) |
| 4 | PR 171, T-158: the packer | `cd655deb0a5d2c3af77e2685892c3a9588c271cf` | green | Second and last review. Was nearly through: every break but one was noticed |
| 5 | Branch `claude/T-158-paid`: 24 paid pictures with their records | `130740d1278e49354dbf3b8429db8aac2167e169` | no PR, never checked | Open a PR right after step 4. **Nobody buys pictures before this is on main**, or the purse counts wrong |
| 6 | PR 172, T-157: reader and clock for the sheets | `9fa938cefa8fa9796973719d257b7809b74db55b` | green | Second and last review, against the list in `reviews.md` |
| 7 | PR 174, T-140: names and lines of three worlds | `15542c56b4cd282bb8ad56fa3854e98d98526369` | red, unfinished | Finish it. Cause of the red check is known (open-work) |
| 8 | T-156: abilities get their real length and blows | branch `claude/T-156-ability-times`, `1ef09911f40841c81bbbf710913fcaf8abfba931` | no PR, unfinished | Six tests and four balance findings open |
| 9 | T-105: the book of purchases (strict) | branch `claude/T-105-purchases`, `a1d63b465b5c867516d3e0790e5887d0a47c2cfd` | no PR, close to done | Last proofs, then PR and review |
| 10 | PR 176, T-164: a player has a name, server | `469eda61b947e96780f405f920305da21d39ff42` | red, half done | Tests, then the admin page |

Then: T-159 and T-160 (Kaeda moves in the real app, **the first thing to show the person**), T-161, T-162. Beside them, one per free place: T-118, T-168, T-120, T-104, T-100, T-098, T-069. In a row, later: T-129 to T-133, T-144, T-146, T-147, T-134, T-145, T-149, T-148, T-165, T-166. T-031 to T-034 are written anew once T-158 is on main.

**The way of one merge:** review → `approved <full commit>` in `docs/tickets/README.md` → `python3 -I scripts/lint_project.py` → `bash scripts/save-notes.sh "<text>"` → the pull request out of draft (`gh api -X POST repos/<owner>/<repo>/pulls/<n>/ccr/ready_for_review`) → `bash scripts/merge-pr.sh <n> <commit>` in the background (about 12 minutes; it joins main itself and waits for the check) → `git fetch origin main && git merge --ff-only origin/main && git merge-base --is-ancestor <commit> origin/main` → index `merged`, row out of `PROGRESS.md`, `git worktree remove`, `git branch -D` → `bash scripts/conflicts.sh` → start what became free. One merge at a time.

## 4. Unity on main is red: why

Newest finished runs: 52125275841 (`c4049995`) and 52129455632 (`18654589`) [seen]. The story scenes, the shop and all other suites passed.

| Red | Cause | Cure |
|---|---|---|
| `Game.Impact.Tests` ran over its 240 seconds, or `WhenItCannotStartTheFightGoesOn` failed | Seven heavy tests inside Unity, and a race in the test | PR 168 |
| 13 picture faults, all on `arena` and `arena-teams` | Words larger than their box, tap areas over each other | PR 175 |
| `SummonSceneTests.FromTheTabToTheResult`: "20 seconds: after Open", at `SummonSceneTests.cs:156` | **Not known, and no pull request cures it.** In both runs, so it is real. The test waits for an object called "Portal sound" that came with T-136, the portal; it never sees it. `AUnitWithArtPlaysItsOwnMoves` passes, so the reveal itself plays | Ticket T-169, after PR 168 |

Unity runs only on main, when files of the client change, one run at a time, 30 to 65 minutes. Look with `scripts/unity-state.sh <merge commit>`; the pictures are the artifact `pictures`. Never "Re-run", cancel or delete a run (R32, R53): the licence would stay out. If Unity asks for a code or refuses the login, stop everything with Unity and tell the person.

## 5. What the person wants (their taste, short)

The long version is `docs/VISION.md`. What decides in practice:

1. **The reference game is the measure for feel and function**, "literally 1-to-1", with our own look, names and texts. The kits of the first ten follow proven kits, one per archetype.
2. **The look is final (R90).** No new rounds of design. Build all ten in the engine at the quality of the recordings.
3. **Heroes:** Kaeda is version A (red hair, slim, clearly a woman). Never B, never stocky. Rusk's gloves in proportion to his arms. The tank is huge, a big shield and a bare fist, no weapon. The brawler has gauntlets, never a hammer. The others are fine.
4. **Fights must hit hard but not blind.** The film got "10x better" when the white flashes went (R87).
5. **Showcases (R88):** Attack and Skill have none. Arts calm. True Arts a step up, with an aura. Super Arts the final form, showing what the ability does. The step between them must be seen at once.
6. **Story is the least important part.** A war over power or belief, something real to human history. Short, skippable, no clichés. They called the first one "slop".
7. **Strength over the years** grows slowly and planned (`docs/POWER_PLAN.md`): launch with awakened units only, ascended ones as a big update some chapters later.
8. **Money for pictures:** 39 dollars in all, about 15.66 spent. "These API providers are really good at milking credits." Say it early if more is needed.
9. **Way of working:** not a programmer. Short, plain, the result first, faults said openly, no questions research can answer. Often away for ten hours; then everything goes on without asking. They want to see things: send pictures and films, best first.

## 6. What I learned about running this project

- **The machine has 4 cores.** Eight agents are the most. Heavy commands only through `TURN_SECONDS=900 TURN_WAIT=3600 bash scripts/turn.sh <command>`.
- **The usage limit is the real limit, not time.** Reviewers and builders of the big tickets used most of it. Cheaper from now on [think]: at most four agents, builders who read only their ticket and files, a second review only on what the first one found, and let every agent push after each step. This time only three folders had unsaved work, and they are saved.
- **Reviews earn their cost.** Nearly every refused change had a real fault. What finds them: the reviewer breaks the code on purpose and sees whether a test turns red. Ask for that in the first message.
- **Give a reviewer the exact commit** and the reviewer names it in the verdict. What is pushed after an approval is reviewed again.
- **`check_suite.completed` does not mean green.** Look at the run called `check`. A failed `check` whose parts are `cancelled` only means that a newer push replaced it.
- **While a merge waits, save only** `PROGRESS.md`, `QUESTIONS.md`, `docs/LESSONS.md`, `docs/RULINGS.md`, `docs/VISION.md`, `docs/tickets/`, `docs/archive/`. Any other file starts the check again. `docs/HANDOFF.md` is not on the list.
- `save-notes.sh` takes only `docs/` and the top-level `.md` files, and pushes to main.
- **Only `gh api` (REST) works** in the cloud session; `gh pr` does not.
- **Numbers** (tickets, rulings, migrations) are handed out only by you; the next ones are in `PROGRESS.md`.
- **Tests that count garbage** (`ItMakesNoGarbage` and others) can turn red because the runtime collects in the background. T-157 found the cure, in the last commit of PR 172. Use it in every such test instead of running again.
- **News of a pull request reach only one chat.** The old one still holds the seven open ones until the person archives it. If subscribing says that somebody else is watching, ask them to archive the old chat.
- **Dependabot shows 4 moderate alerts**: all the same notice about Pillow's `ImageMath`. We do not use it and there is no repaired version.
- **Never merge these old branches:** `claude/T-063-admin`, `claude/T-006-unity-project`, `claude/T-006-serial`, `claude/T-006-unity-files`, `claude/T-072-try-red`, `claude/T-039-directions`, and the first T-036 branch.

What builders got wrong again and again. Put it into the first message to a builder of that area:

| Area | Trap |
|---|---|
| App | Every `.asmdef` names all it reaches. Every file has its `.meta`. Heavy plain tests stay out of Unity's play mode (240 seconds per assembly) |
| App, answers of the server | When an answer comes back the page may be gone or another player signed in: ask `MenuPage.Stands`. `MenuPage.Left()` runs only on Pop, Forget and the end of the desk. `Covered()` when going forward |
| App, the fight | What listens to `Fight.Ticked` must work before its first `Fit` |
| App, kept on the phone | Belongs to the player and goes with a deleted account: `AccountPlaces.All()` |
| App, pictures | Never `Resources.UnloadUnusedAssets()`. Round buttons know only pictures called `icon_…` |
| Texts | All in `/strings`. "Arts", "True Arts", "Super Arts" only there; in code the ids. Never the words `refused.bad_request`, `try_again`, `not_logged_in` for something else |
| Server | A table of a player needs `AddPlayerTables`, `[Asks]` or `[AsksNobody]`, and a `[Switch]` with `SwitchBoard.Features`. No foreign key to `logins` |
| Tests | Move the clock only after a message has really arrived. Leave nobody signed in. Count work, not seconds. No assertion right after `PassAsync`. Heavy ones into the collection `Alone`. Shortened test configs need `money.json` adjusted |
| Picture tools | Count from one: the words "from 0" and "frame 0" are refused in `tools/art/post` |
| Layout | `python3 -I tools/hygiene/hygiene.py fix` |

## 7. The art, how it is made

- **Way of motion (R75, R84, R85, `docs/MOTION.md`, `docs/ABILITIES.md`):** drawings of a figure in key poses, moved along a path by a score sheet: when he lifts, when each blow lands, which light, which camera. The sim says when a blow lands; the sheet only shows it. The packer (T-158) writes the sheets, the reader (T-157) plays them, T-159 to T-161 put body, effects and camera into the app.
- **Pattern:** Kaeda (u01). The proof is film 7, made outside Unity by `tools/motion/`. The person liked film 4 and later ones; **their word on film 7 is still missing.**
- **Known weak points of film 7** [told by a blind judge]: few in-between drawings, hair and coat stand still in a held pose, big abilities flicker more than three times a second in the sheets (Skill in 19% of the field, Arts 33%, True Arts 49%, Super Arts 26%). The app's light gate holds it back; the sheets themselves are repaired in T-160 and T-161.
- **Pictures come from** fal.ai (figures, showcases, effects) and PixelLab (pixel tests). Tools: `tools/art/jobs` with a purse that refuses above the sum of the ruling. **One branch buys at a time.** No ruling about real money may have "Money" as its title, the purse reads it as its own and stops.
- **Next cost:** the other nine heroes, drawings and three showcases each, 16 to 20 dollars in all. **Wait for the person's yes** after they have seen Kaeda move in the app.
- **Sizes:** pictures in the app are not compressed yet. About 50 MB for ten heroes, 15 MB for the map, 11 MB for the story. ASTC later, but `UnitTextures.cs` with 6x6 may smear hard pixels.

## 8. Decisions that are open

For the person (also in `QUESTIONS.md`):

1. How does film 7 feel, and is Kaeda big enough? The next step in size would be half as large again.
2. Yes to the showcases of the other nine heroes in this style?
3. Super Arts picture: I chose the one on the right (`showcase_kaeda_2.png`). Right?
4. Read the lines of worlds 1 to 3 (`docs/handoff/story-lines.md`).
5. The four in `QUESTIONS.md`; the lawyer (`docs/FOR_THE_LAWYER.md`); Apple and AWS accounts (T-008, T-009). Without those two accounts no game on a phone and no test with friends. **They hold up the way to launch more than anything else from about February on** [think].

For you: the crowd rule in PR 170 (open-work).

## 9. What is not on GitHub

| What | Why not | Where |
|---|---|---|
| Screenshots and recordings of the reference game (14 pictures, 2 films, 16 abilities) | Not ours (law 7). Look only, never in the repo, in prompts or in a picture generator | On the person's computer. Ask them to upload the folder; put it in `/home/user/gs-reference`. The measured results are in `docs/ABILITIES.md`, `docs/REFERENCE_SCREENS.md`, `docs/REFERENCE_TOUR.md` |
| Which kit each of the ten follows, research with names, films and picture samples, working scripts | Names of another maker's characters stay out of the repo | The private package the person has |
| Keys of fal.ai and PixelLab | Secret | Network secrets of the cloud environment. A session in the same environment has them. In another account the person enters them again |
| Unity login, deploy key | Secret | GitHub, Actions secrets. Nothing to do |

A new machine needs: `git lfs pull`, then `bash scripts/setup.sh` (.NET), PostgreSQL 16 for the server tests (they start their own), `export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet`.

## 10. Lines nobody crosses

All in `AGENTS.md`, `docs/MUST-HOLD.md` and the rulings. The ones that matter most in this phase:

- The repo is **public**: no keys, no personal data, no names of other players or of another game's characters, no bought files.
- Nothing by strangers as skill, plugin, prompt pack or MCP server (R24).
- Real money stays closed: the feature `purchase` is off until T-127.
- Never delete an account at once while a login is linked or kept (R94); a login taken off is kept 14 days, without exception (R93).
- Never weaken a test, never `git stash`, no force push, no empty commits, no closing and reopening to start the check.
- One-way doors belong to the person: spending beyond the agreed sums, legal terms, publishing, deleting data, accounts.

## 11. Ready to go on? Check yourself

You are ready when you can answer these without looking: Which pull request comes first, and why? Which red thing in Unity does nobody cure yet? Why may nobody buy a picture before step 5? What may you not start while more than five pull requests are open? What does the person have to give you? Then tell the person in five lines what you understood and what you do first, and begin.
