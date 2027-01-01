# The test loop: why bad quality got out, and how it stops
State: main `a02c0ad3`, 1 January 2027. The person played build `a5891a12`. Marks: **[seen]** read in code, files or GitHub; **[count]** counted by script, by words in pull request texts, so give or take a few; **[think]** my judgement. Rounds 1 and 2: `docs/archive/test-loop-rounds-1-2.md`. Decisions: R117, R118.

## The answer in six lines
1. **Nobody in our process plays the app.** We test the logic without glass, and judge still pictures. Movement, sound, the swipe and "how do I get out of here" were in nobody's job.
2. **The look gate was never a gate.** 18 of 18 pull requests that report a mark against "12 of 14" have at least one page below it. All 18 were merged.
3. **We measured the things we had built, not the game.** 205 of 253 tickets are merged, and no single minute of play was ever brought to the level of the recording.
4. **We knew.** Our own round 2, filed the same morning, gave look 6.3, fight feel 6, two cut-ins 2 of 10. R110 says below 9 is not done. The build was handed over all the same.
5. **There is no sound to polish.** The app holds not one sound or music file. What one hears is made by arithmetic in code.
6. **So:** stop new breadth, build one slice (first tap to the end of stage 1-3), film it in the real app before each merge, compare with the recording moment by moment, and let only level or near-level moments through.

## 1. Each complaint, traced
| Complaint | Made by | What "done when" asked | What reviewer and judges saw | Why it passed |
|---|---|---|---|---|
| **Sound is horrible** | T-023 (PR 108), T-197 (PR 287) | T-023: seven points, none about sound although the title names it. T-197: "every moment has one" → a unit test | Nobody heard it. PR 287: "Not proved here: a real phone, and an ear" | T-197's user line is "every tap, reward and big moment has a sound". It was merged with the menus **silent** (R112), and a test holds the switch at off. Fight sounds are still struck metal and bells from `Impact/Logic/Sounds.cs`, though R74 took the bells out. The person had called the sounds awful on 28 December; the answer was to wait for somebody not yet hired |
| **Arts swipe feels horrible** | T-021, T-023, T-161, T-179, T-212 | Numbers and order of steps, each a unit test. None says "swipe with a finger and film it" | Stills, and films drawn by our own code without Unity. PR 205, 209: "Not seen in Unity or on a phone" | The Unity test of the first fight calls `Hands.Flicked(...)` itself and jumps over the finger. `Finger.Tap` calls the button's code. One test class sends a **tap** through Unity's event system (`OverlaySceneTests`); I found none that sends a **swipe** there. Our Arts cut-in is .8 s; the recording's is about 1.6 s. This was noted in PR 209 and left as an open question |
| **Abilities overlap, out of sync** | T-160, T-161, T-179, T-212 | Kaeda alone against film 7 | Film 7 shows **one** hero. `docs/MOTION.md`, "Many at once": "The film shows one hero. In a fight four act together. Proposal: ..." | The standard never covered the real case. The first fight has four heroes: only Kaeda has drawn moves, the other three are one still moved by code. Judges gave those: struck 2, cheer 2, blow 4 to 5 of 10 (PR 282). Merged. No ticket measures sound against hit |
| **The UI is the worst part** | T-040, T-076 to T-082, T-206, T-218 | Places, contrast, touch size, 12 of 14 | Stills, one page at a time. Team page 8 and 9, growing 8 and 7 (PR 310); places 6 to 10 (PR 293); cards 8 and 8 (PR 300) | R106 let pages below 12 in "when only painted art is missing", then R112 ended rounds on stand-ins. Each page is judged alone, so nobody sees that all are the same violet (63 to 81 % of the area, round 2, find 14) |
| **Stuck in the tutorial, no button** | T-189 (PR 248), T-213 (PR 301) | "Nothing else to get lost in"; "no page one cannot leave" | `SessionPage` is built with no tab, no Back, and the phone's back gesture does nothing. So **any** state that waits for something that never comes is a dead end | The exit test (`EveryPageHasAWayOut`) starts with a player who has **finished** the first session. `first-week.md` says that the line never breaks in the first session there, and "whether a finger reaches it: there is no glass here". I did not find the exact spot: see the last part |
| **Looks AI-made** | T-076, R74, R90, R112 | "A fresh judge names no copied picture" | Judges were asked whether it is copied, not whether it looks machine-made | Mixed kinds of drawing on one screen were named again and again (PR 148, 248, 283) and put down to "art that is missing". Purple-blue grounds and glow on everything are an **instant fail** in add-on 12.2, yet they are our look |
| **Only a skeleton** | The plan | Each phase adds systems | Progress was counted in merged tickets | The phases go wide: raid, arena, guilds, shop, refunds. "Polish" is phase 9 of 10. The art gate of phase 1 (T-024, T-034) is still open, and phases 3 to 7 were built past it |

### The counts
| Question | Answer |
|---|---|
| Merged pull requests | 323; **162** of them change app files that are not tests [count] |
| ... that say somebody watched them moving in the real app before the merge | **0 found** [count]. 54 of the 162 say in some form that Unity or a phone is still to come. Films exist, but drawn by our code without Unity |
| ... that say somebody **listened** to them in the app; that mention a judge at all | **0 found**; 24 of 162 [count] |
| ... that report a mark against 12 of 14 | 18; **all 18 missed it on at least one page** [seen]: PR 222, 234, 242, 248 to 252, 256, 260, 266, 276, 283, 293, 296, 300, 310, 317 |
| First session, last round of judges | 12, 9, 10, 10, 10, 10, 11, 8, 9, 8. **One of ten pages passed.** So the marks were 8 to 12, not 10 to 12. Open layout faults were named in the text, which R106 does not excuse |
| Unity runs on main | 155: **27 green, 89 red**, 39 cancelled [seen]. "A red run is repaired before the next change" was not kept |
| Sound files in the app; builds made for the person | **0**; 3 |

**Pages without a Unity picture.** `client/ci/screens.txt` has 83 real screens and 35 samples of the kit.
- **The whole first session has none:** giant, three lessons, choice of hero, "for ever?", free summon, team, level, item. The test says why: "its time for them is used up". Kit samples got the time, and the first ten minutes of the game did not.
- By name these have none either, about 45 in all: the summon reveal, news, login and account pages, guild, player, help, licences, support, event, giant and story lists, arena entrance and end, report after repeated fights, exchange, crafting, material choice.

### Is the judges' scale too kind? Yes, in five ways
1. **The bar melted.** Add-on 12.1 asks 14 of 16 with no zero. Tickets made it 12 of 14. R106 accepted 10. R112 ended the rounds. Each step had a reason; together there was no gate.
2. **"Life" was thrown out.** It is the one row about movement and answer. It fell away because judges get stills. We removed the question that the person then asked.
3. **No row for** feel, sound, timing, flow from page to page, or "as good as the recording".
4. **Before against after.** T-244 to T-250 and T-252 ask "after is better". Better than bad is still bad. Only T-076 was laid beside the reference; its real fight got 5, 6, 4, 5 of 10 and went in.
5. **Repairs after the last round were not judged again**, in at least ten of these pull requests.

**What works and stays:** reviewers who plant faults, the robot on the real server, balance, money safety, layout checks. They answer "is it correct". Nobody asked "is it good".

## 2. How others do it
| Practice | Source | What we take |
|---|---|---|
| **First a small piece at the quality of the finished game**, then width. Mark Cerny: pre-production ends with a "publishable first playable", and one that is not publishable does not get better by itself in production | [Slides of the Method](https://www.slideshare.net/holtt/cerny-method) | The slice below. It decides about everything else |
| **Cut size before quality:** "a smaller slice is better than a stretched one" | [Juego](https://www.juegostudio.com/blog/vertical-slice-vs-prototype-vs-mvp) | Fewer heroes and pages, all of them finished |
| **Watch somebody new play, every week**, and change what you saw | [Portal, Valve](https://www.gamedeveloper.com/design/thinking-with-portals-creating-valve-s-new-ip) | A fresh player agent each round |
| **Polish is planned time with a known bar**, not what is left over | [Developers on polish](https://www.gamedeveloper.com/design/the-art-of-game-polish-developers-speak) | No polish phase at the end |
| **Friction log**: one scenario, each step as a newcomer, green, yellow, red. Red: "you would have given up" | [Guide](https://developerrelations.com/guides/an-introduction-to-friction-logging) | The form of our log |
| **Playability heuristics** for mobile games: usability, mobility, play | [Korhonen and Koivisto](https://doi.org/10.1145/1152215.1152218) | Questions for the player agent |
| **Play agents** find where one gets stuck | [EA SEED](https://arxiv.org/abs/2103.13798) | The dead-end hunt. I found no study in which a bot judges feel |
| **Picture comparison on devices** | [Unity Graphics Test Framework](https://docs.unity3d.com/Packages/com.unity.testframework.graphics@9.0/manual/index.html) | Only to notice unwanted change, never as proof of quality |
| **Models are weak at film**: up to 78 % on glitches in video, weak on bodies, clipping and the exact moment | [VideoGameQA-Bench](https://arxiv.org/html/2505.15952v2) | Scripts measure time. Judges see strips of pictures, and planted faults test the judges |
| Sound against picture is noticed from 45 ms early or 125 ms late | [ITU-R BT.1359](https://www.itu.int/dms_pubrec/itu-r/rec/bt/R-REC-BT.1359-1-199811-I!!PDF-E.pdf) | Our limits are tighter |
| An answer within .1 s feels direct | [Nielsen Norman Group](https://www.nngroup.com/videos/3-response-time-limits-interaction-design/) | Limit for each tap |

I found no source in which a studio publishes a "definition of done" for feel. Ours below is my own.
## 3. The new loop
### The slice
**From the first tap to Home after stage 1-3, then once: Home, Units, one growth, one summon, one giant fight.** About ten minutes. All of it at the level of the recording: three to five heroes with drawn moves, drawn enemies, real sounds, one music track each for Home and fight.

### Roles
| Role | Does | Never |
|---|---|---|
| **Player** (new agent each round) | Plays the real app by tap and swipe from pictures alone. Writes the friction log: what I see, what I think I should do, what I did, what came, green, yellow or red | Reads code, tickets or the last log. Uses names of parts to find a button |
| **Breaker** | Same build: waits, taps wrong, swipes badly, kills the app, cuts the line at each step | Repairs |
| **Meter** (script, no agent) | Measures every number below from film, sound track and event log | Has opinions |
| **Matcher, Judges** (here only; judges new and blind) | The first cuts both films at the same moments into pairs; the others say which side is better and how far behind the other is | Send anything out. Judges see no ticket, author or last round |
| **Orchestrator** | Turns finds into tickets, holds the gate | Waves a moment through "because art is missing" |

### The walkthrough
Part A has no partner in the recording (it has no first start), so each step is compared with the nearest moment of the same kind. Part B follows `docs/REFERENCE_TOUR.md` in its order, with an account filled by "Gifts". Numbers in brackets are seconds of the recording.

| Step | What the player does | Compared with |
|---|---|---|
| A1 | Cold start, age question | Nothing; time limits only |
| A2 | First fight: lesson Skill (tap), Arts (swipe), Break; then free until the win | Fight 155 to 243 |
| A3, A4 | Story scene, read two lines, then skip; choose a hero, look at all three, "for ever?" | Nothing; then team strip 313 |
| A5 | Free summon, reveal, draw again, keep | Banner 394 to 450; the reveal has no partner |
| A6 | Team page, fight 1-1, result | 146 to 274 |
| A7 | One level up, one item | Growing 332 to 362, equipment 317 |
| A8 | Fights 1-2 and 1-3, arrive on Home, follow the glowing button | Home 0 to 20 |
| B1, B2 | Home: gifts, news, items, missions; then raid page, stage list, chapter, map, Exploring, alone or together | 0 to 50; 89 to 135 |
| B3 | Prepare, giant fight with 2 Arts in a row and 4 heroes acting, result, drops, details | 146 to 274 |
| B4, B5 | Town, Units, equipment columns, growing, list with filter; then shop, summon banner, Menu, back to Home | 296 to 383; 386 to 456 |

At each step the Breaker also does: nothing for 30 s; 20 taps beside the button; the app killed and opened again; the line cut and closed with Close, not Retry; the back gesture.

### What is captured
Film at 30 pictures a second with the sound track; a log with the time of each touch, page change, hit, sound and cut-in; a picture before and after each touch; the friction log; commit and machine.

**A trap:** the container draws on the processor. If the game runs slower than real time there, its film proves nothing about sync. Either the run holds 30 pictures a second, or the game runs on a fixed step and Unity's [AudioRenderer](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiorenderer) writes the sound for each picture. Smoothness, heat and the delay of a real finger are measured on BlueStacks or a phone only.

### Limits a script checks
| What | Pass | Fail | From |
|---|---|---|---|
| A touch changes the picture | within 67 ms | over 100 ms | recording: .03 s; Nielsen |
| Tap until the next page can be used, server at home | .5 s | over 1 s without a waiting sign | recording: .14 to .64 s empty |
| Swipe up is understood: short, long, slow, slanted, begun low on the card | 50 of 50, by real touches | one miss | [think] |
| Swipe until something visible starts | 100 ms | over 150 ms | [think] |
| Arts cut-in | 1.3 to 1.9 s, a second one in a row shorter | outside | recording: about 1.6 s |
| Sound of a hit against its picture | 40 ms early to 60 ms late | outside, or no sound | tighter than ITU |
| Events with their sound: tap, page, reward, hit, Arts, win | all | one silent | [think] |
| Loudest peak; same kind of sound | below -1 dB; within 6 dB | clipping, jumps | [think] |
| Nothing moves, in a fight, at Home, on the team page | never over .5 s in a fight (wanted holds are listed), 1 s elsewhere | longer | recording; lists may rest |
| A hero's ability hidden by another hero's body or effect | at most 20 % of it | more, for over .3 s | [think], set on the first film |
| Full-size cut-ins at once; words cut off or over each other | 1; 0 | 2; 1 | recording; layout check |
| **A state with no way on within 10 s** | **0** | **1, stops everything** | [think] |
| Taps from Home to a fight | as the recording | more | R59 |

A limit that the recording itself misses is wrong: **run the meter over the recording first** and correct the table once, in writing. After that it only moves by a ruling.

### Side by side, here only
- Our film comes **to** this machine. The recording, its pictures, pairs and strips stay under the folder `gs-reference` outside the repo, never in the repo, a cloud session, a generator or an upload. Out go only words and numbers, and no names from it. The repo is public.
- `moments.json` (here) lists 24 moments with the second in the recording and the event in our log that starts ours: press, page change, list, Home at rest, team strip, party walks in, skill, item, Arts, True Arts, two Arts in a row, Break, wave change, boss arrives, last hit, win words, result numbers, chests, growing, summon banner, map, town, shop, pop-up.
- For each: 2 to 6 s from both sides, same size, status bar and names covered, left and right by chance, as a strip of 12 pictures. Sound of the recording cannot be compared: the long one is digitally silent; the 59-second fight clip has a faint track (-40 dB on average) that somebody should listen to once. T-197 says that the recordings carry no sound.

### Marks
For each moment the judge answers three questions: Which would you rather keep playing? What is the largest difference, with its place? How far behind is the weaker one: **0** level, **1** a detail, **2** seen at once, **3** another class, **4** broken? Our mark is that distance. No marks from 0 to 14 any more, and no "better than before".

- Two judges; if they differ by 2 or more, a third.
- **The judges pass an exam each round:** two pairs of the recording with itself, and two with a planted fault (figures frozen, heroes on top of each other). Who misses a planted fault, or puts a pair of equals apart by more than 1, does not count.
- Judges here see strips. They cannot hear. **Whether a sound is beautiful no agent can say**: a person must.

### When a find becomes a ticket
- **Dead end, lost progress, crash:** at once. Nothing else is merged until it is gone.
- **Distance 3 or 4, or a limit missed in the slice:** a ticket the same day. Distance 2: a ticket, grouped by cause, not by page.
- **Distance 1:** a list; nobody works on it while a 2 exists. Outside the slice: written down, not built. Found three times: the cause gets an automatic check.
- A find needs a time in the film and a picture. Its "done when" is the same moment, filmed again, with its distance.

### When it stops
The slice is done when **two rounds in a row** with fresh players have: no dead end, no limit missed, no moment at 2 or more, at least 16 of 24 at 0, and no red line in the friction log. Then the person plays ten minutes. Each thing they find that we did not becomes a new moment or limit. **Two rounds without progress on a moment:** change the approach or the material (buy, borrow, hire), do not polish on.

### The first test is of the loop itself
Run it on `a5891a12`. **It must find by itself what the person found:** the dead end, the sound, the Arts swipe, the overlap, the UI. If it misses one, the loop is not ready, whatever it says about later builds.

### Where and how often
| Where | What | How often |
|---|---|---|
| GitHub, Unity, one run at a time, 40 to 75 minutes | One build of a **train**: 3 to 6 approved changes joined | 4 to 6 a day, never one for each ticket |
| Cloud containers | Player, Breaker and Meter on that one build, several at once | Each train; the touched moments first, the whole of part A always |
| This machine | Matcher and judges | Touched moments each train; all 24 once a day |
| The person, BlueStacks or a phone | Ten minutes of play, smoothness, delay, a sound reel of 60 s | Once a week, after a round without red; until then named as not checked |

### The gate
**Every ticket that changes what a player sees, hears or touches passes this before main:**
1. Plain check green and independent code review, as today. In a train: part A played to the end, no dead end, no limit newly missed.
2. Its own moments filmed in the real app. Distance 0 or 1, or, if it was 3 or 4 before, better by at least 1 **and** the rest is an open ticket in the same group.
3. The reviewer has watched the film and writes the second of each thing they checked. "Not seen in Unity" is a refusal, not a footnote. A change after the film needs a new film.

**An obstacle to decide first:** Unity may run on main only (R32, R53, the person's rule). A train needs one branch `candidate`, pushed by the orchestrator alone. Until a ruling allows it: merge the train, film main at once, and hold all further visible merges until it passes; what fails is taken back with a normal revert. Weaker, but it works today.

## 4. Stop doing
- Merging below the bar with an explanation. **Strike R106.** Ask the person to change R112 (it is their ruling): a stand-in in the slice is a fault, not a place for somebody later.
- Blind marks for stills as proof of a look, "after is better than before", and "done when" lines with only a test's name for something one should feel or hear.
- Tests that call the code behind the finger as the only proof of a control.
- Counting merged tickets as progress. Count moments at distance 0 or 1, of 24.
- Handing the person a build in which our own round found a 2 of 10, and visible merges on a red Unity run.
- Grades for feel "read from the code" (rounds 1 and 2).

## 5. Should new breadth pause? Yes, now
Until the slice passes. Most complaints lie in the first ten minutes, and everything new inherits the same kit, sounds and fight.
- **Go on, it is in the slice:** T-217, T-221, T-222, T-223, T-240 with T-253, T-241, T-243, T-244, T-246, T-247, T-250 to T-252, T-254, the summon half of T-220. All through the new gate. Settle T-250 (the violet kit) **early, not last**: otherwise every page is judged twice.
- **Finish the branch, do not merge:** T-231 pass, T-232 expedition, T-145, T-249, the raid half of T-220.
- **Do not start:** T-141, T-148, T-149, T-196, T-226, T-248 and everything for the shop.
- **New, first:** the dead end; the first session in `screens.txt` (take out kit samples); real touches in tests; four heroes acting at once as a standard of its own; real sounds. "Borrow first" already allows sounds with a free licence: 20 to 30 would cover the slice. Nobody needs to be hired for that.
- **At most four builders** while the slice is open. Eight builders and one Unity run make a queue in which nobody looks.

## What I could not check
- **Where exactly the person got stuck.** In the code every waiting view I read has a way on after a while, and the lessons hold the fight until the card is used. The likely places are a lesson whose swipe is not taken, or the page after it. Only the film on `a5891a12` can say.
- I did not play the app or hear it, and I have not seen T-254; it is not on GitHub yet. How fast the container draws is unknown, and much depends on it.
- The counts from pull request texts miss what nobody wrote down; a review in a chat may have seen more. The 45 pages without a picture are matched by name. Limits marked [think] are starting values.
- Whether a `candidate` branch is acceptable for the Unity licence is the person's to say.
