# Questions

## Waiting on you

Only money, legal agreements, public or irreversible steps, and taste.

| # | Question | Why it matters | My suggestion |
|---|---|---|---|
| 1 | Optional, two minutes: on GitHub under Settings, Environments, open `unity`, allow only the branch `main`, and move the Unity secrets there | Until then, anybody with write access to the repo could read the login | Today that is only you and this project's agents, so it can wait |
| 2 | Optional, one minute: on GitHub under Settings, Actions, General, "Approval for running fork pull request workflows": choose "Require approval for all external contributors" | The repo is public. Without it a stranger may be able to cut off a running Unity test. They cannot read anything | Do it together with number 1 |
| 3 | Later, no hurry: may we use Unity's own package for purchases? It means accepting Unity's terms for it, and it sends data about each purchase to Unity, with no documented way to switch that off | The part of the app that opens the real store window (T-121) waits for it, nothing else | Yes, the newest version, named openly in the privacy text. Writing payment code ourselves would be the bigger risk. It can be replaced later |
| 4 | Later, no hurry: a company for the shops. The Android test comes first, because an installable file needs no store account | Seen on 27 December: Apple turns a personal account into a company account on request, for a founder with a D-U-N-S number, without a fixed time. A new personal account at Google needs 12 testers for 14 days in a row before the public launch, a company account does not | Pay for nothing now. Found the company before real purchases and the public launch, with several months to spare; ask a tax adviser or lawyer about the form. If an iPhone test is wanted earlier, a personal Apple account is enough for it |
| 5 | Answered: film 7 is right in movement, abilities and size (R98). Only its Super Arts picture is refused, as known | The other nine heroes are made after her pattern | Nothing to do now |
| 6 | Answered: first deep research and a fixed way of making art, then money. The next question comes with the finished guide | No picture is bought before that | Nothing to do now |
| 7 | The story of worlds 1 to 3 is written: `docs/handoff/story-lines.md`. Anything that sounds wrong? | You found the first version bad, so you should see this one | Read chapter 1, that is enough to judge |

## Decided while you were away

| # | What came up | What I chose | How to undo it |
|---|---|---|---|
| 1 | Unity refused the Personal licence on GitHub | You decided to use the serial from your licence file. It worked on 25 December. It goes against a sentence in Unity's terms (ruling R32), so the risk is that Unity stops the licence | Delete the three Unity secrets on GitHub, then choose Unity Build Automation or Pro |
| 2 | The recording shows units being swapped in large raids | Stays an update after launch, as in the spec | Say so, and it gets a ticket in Phase 6 |
| 3 | On auto, the cheap Arts ate the gauge, so True Arts never came | A setting for each unit: Arts, True Arts or Super Arts, as in the original. New units start on True Arts (ruling R38) | One value in the config changes the start setting |
| 4 | Three stuns in turn could still hold a boss 86% of the time | The same stun lands twice on a boss, then not again until 20 s have passed without it (ruling R40) | One value in the config |
| 5 | A US case was stricter than our spec: no spending at all from 13 to 15 without a parent | Players under 16 cannot buy anything with real money, until a lawyer has answered (ruling R46) | One value in the config opens purchases at 13 |
| 6 | On auto with everything on Boss only, as in the original, a new team loses the first wave every time | New units use their Skill and items at once and keep their Arts for the boss (ruling R48). Players can still change it for each unit | One value in the config |
| 7 | Idle players in co-op would earn like everybody else | They get half of the rewards, and their guaranteed item waits (ruling R50) | One value in the config |
| 8 | A new config could have ended an event earlier than players were told | An end that was shown never moves earlier. For an emergency there is a switch on the admin page (ruling R52) | Tell me, it is one check on the server |
| 9 | A review script sent a few test requests to outside websites by mistake | They held only made-up test data, no real key and nothing about players. Attack tests may now only reach this machine (`docs/STRICT-MODE.md`) | Nothing to undo |
| 10 | Settled: you liked none of the first looks, then said yes to the painted look (direction A, finish B: "the source of truth for our entire app") | The painted look comes into the app with ticket T-076, the rest of the pages follow with T-136 and T-137 | Say what you want different |
| 11 | Your full recording says "1-to-1". The design add-on wanted some screens simpler (fewer buttons on Home, other tabs, three buttons for units) | The recording wins: same screens, same places, same ways and times, with our own pictures, names and frames (ruling R59). Only in the fight the limits for numbers and signs stay, so it can be read | Say which screen should differ |
| 12 | Events need dates, and an event that has begun cannot be shortened | Eight events one after the other, 4 January to 26 April 2027, for now. Nothing is live before launch, so it does no harm. The dates are set again before launch, and there must be new events before the last one ends, or free crystals drop by about 60 a month | The dates in the config |
| 13 | Arena fights: the design asks for 40 to 90 seconds and for 60% damage, and with 60% most are over in one second | The 40 to 90 seconds count, so damage goes far down (R63). Attackers still win nearly always, until defending teams play as cleverly as attackers do. That is planned before the first real player (R64, T-070) | One number in the config |
| 14 | How much a free player gets in the first month | About 600 crystals, as the spec says. Who saves all of it has the main unit of the first banner in about 74 of 100 cases after one week and almost for sure (99.6%) after the month. After that about 224 a month | Two gifts and the event shops in the config |
| 15 | A new EU proposal (November 2026) would forbid random pulls for money under 18 | Purchases stay from 16 for now; the lawyer decides for the EU before the shop opens (R46, R68) | One value in the config |
| 16 | In refund disputes the stores ask how much a player has used | We send them nothing at launch: it is personal data, and a refund takes the crystals back anyway | One small ticket later |
| 17 | You do not want bells, but the whole story was built around great bells that hold up the sky | Great portals take their place: they join the floating islands, heroes step through them, and one after the other they go dark. The rest of the story stays (ruling R74) | Say so. No story text is written yet, so changing it costs nothing |
| 18 | "Make all these 1:1": in our fights an ability lasted half a second to a second and a half, with one hit | Now as long and with as many hits as in your recordings: Skill about 1.5 s, Arts about 2.7 s, Super Arts about 5 s, 1 to 12 hits. The strength stays the same (ruling R92) | The old lengths in the config |
| 19 | What the Starter Pack holds besides crystals, and which heroes its ticket offers | 10 large experience items, 20 small upgrade stones, a choice of four heroes; Kaeda is not one of them, because the first limited banner features her | One file, until the shop opens |

## Stopped at a one-way door

| # | What is ready | The last step that is yours |
|---|---|---|
