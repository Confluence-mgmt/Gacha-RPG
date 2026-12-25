# Questions

## Waiting on you

Only money, legal agreements, public or irreversible steps, and taste.

| # | Question | Why it matters | My suggestion |
|---|---|---|---|
| 1 | Unity sign-in: you approved it, but this session's own permission check blocked it, and I do not go round that check. Reply "Run the Unity sign-in" and approve it if a prompt appears | Without it nothing in Unity can be checked: app, screens, phone builds | It is written and tested with a made-up serial, one push away. Before it runs, a stronger filter for the logs goes in (being built). Safer still, two minutes for you: on GitHub under Settings, Environments, make one named `unity`, allow only the branch `main`, put the three Unity secrets there and delete them from the repository secrets. Then no other branch can read them. If Unity refuses it: Unity Build Automation, 100 free Mac and 200 free Windows minutes a month on Personal. Everything else goes on |

## Decided while you were away

| # | What came up | What I chose | How to undo it |
|---|---|---|---|
| 1 | Unity refused the Personal licence on GitHub | You decided to use the serial from your licence file. Not tried yet, see above. It goes against a sentence in Unity's terms (ruling R32), so the risk is that Unity stops the licence | Delete the three Unity secrets on GitHub, then choose Unity Build Automation or Pro |
| 2 | The recording shows units being swapped in large raids | Stays an update after launch, as in the spec | Say so, and it gets a ticket in Phase 6 |
| 3 | On auto, the cheap Arts ate the gauge, so True Arts never came | A setting for each unit: Arts, True Arts or Super Arts, as in the original. New units start on True Arts (ruling R38) | One value in the config changes the start setting |
| 4 | Three stuns in turn could still hold a boss 86% of the time | The same stun lands twice on a boss, then not again until 20 s have passed without it (ruling R40) | One value in the config |
| 5 | A US case was stricter than our spec: no spending at all from 13 to 15 without a parent | Players under 16 cannot buy anything with real money, until a lawyer has answered (ruling R46) | One value in the config opens purchases at 13 |
| 6 | On auto with everything on Boss only, as in the original, a new team loses the first wave every time | New units use their Skill and items at once and keep their Arts for the boss (ruling R48). Players can still change it for each unit | One value in the config |
| 7 | Idle players in co-op would earn like everybody else | They get half of the rewards, and their guaranteed item waits (ruling R50) | One value in the config |
| 8 | A new config could have ended an event earlier than players were told | An end that was shown never moves earlier. For an emergency there is a switch on the admin page (ruling R52) | Tell me, it is one check on the server |
| 9 | A review script sent a few test requests to outside websites by mistake | They held only made-up test data, no real key and nothing about players. Attack tests may now only reach this machine (`docs/STRICT-MODE.md`) | Nothing to undo |

## Stopped at a one-way door

| # | What is ready | The last step that is yours |
|---|---|---|
