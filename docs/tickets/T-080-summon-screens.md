## T-080 Summon

**User:** Sees what a banner gives, pulls, and has a moment

**Lane:** parallel

**Read:** This file, `docs/REFERENCE_TOUR.md` (the measures) and the recording it names, at the seconds of these screens. Spec 9 and add-on 8. Rulings that apply:

- R59: The build of every screen follows the recording one to one, the pictures are ours
- R58: One plain look now. The look itself comes in T-076
- R28, R30: Look, never copy. The reference stays outside the repo
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity runs after the merge

**Borrows:** Parts and tokens of T-040, the net code of T-007

**Owns:** `client/Assets/Game/SummonScreens/`

**Stays out of:** `client/Assets/Game/Menu/`

**Blocked by:** T-028, T-077

**Done when:**
1. List, banner with its stage of pages, live Skill and Arts of the new units, counter, exchange → `SummonScreenTests.Banner`
2. All chances, the guarantee and the counter one tap away, exactly as the server uses them → `SummonScreenTests.Chances`
3. Paid and free crystals apart, the price on the button, ask before spending → `SummonScreenTests.Price`
4. Reveal as in add-on 8, skippable, best last; a lost answer shows the same pull again → `RevealTests.Order`, `RevealTests.LostAnswer`
5. Where the law or an age forbids it, there is no paid pull → `SummonScreenTests.Closed`
6. Captures, each beside its second of the recording, outside the repo: every part has its partner in the same place, and no picture, frame or word is theirs → `client/Assets/Game/SummonScreens/README.md`

**Must-hold:** none

**Notes:** Texts in a file of its own, see T-077. On the banner page `FigureView` would lie behind the page: use `ActionPlayer` with `SpriteOf` (T-028, README there). `SummonService.Pull` must ask the switch `NeedPullAsync`: check it is on main, else add it here with a test. Everything of value is decided by the server; the screen asks and shows (law 1). Words only from `/strings`. A feature that is switched off or not unlocked says so in the words of the server. A thing of the recording that we do not have gets no button, its place stays free.
