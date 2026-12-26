## T-081 Shop, menu, friends and town

**User:** Finds shop, friends, settings and help where he expects them

**Lane:** parallel

**Read:** This file, `docs/REFERENCE_TOUR.md` (the measures) and the recording it names, at the seconds of these screens. Spec 11, 13.5, 13.6, 14.4 and 18. Rulings that apply:

- R59: The build of every screen follows the recording one to one, the pictures are ours
- R58: One plain look now. The look itself comes in T-076
- R28, R30: Look, never copy. The reference stays outside the repo
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity runs after the merge

**Borrows:** Parts and tokens of T-040, the net code of T-007

**Owns:** `client/Assets/Game/ShopScreens/` `client/Assets/Game/MenuPages/` `client/Assets/Game/Town/`

**Stays out of:** `client/Assets/Game/Menu/`, real money

**Blocked by:** T-077

**Done when:**
1. Shop in groups that swipe, with what is inside, how often, until when → `ShopScreenTests.Offers`
2. Exchanges and crafting behind the houses of the town → `TownTests.Houses`
3. Menu: player, friends, options, login rewards, moving the account, support, deleting the account → `MenuPageTests.Every`
4. Friends: find, ask, accept, remove, block. Guild: found, join, chat, leave → `SocialScreenTests.Friends`, `SocialScreenTests.Guild`
5. Age, export and deletion as the server asks → `MenuPageTests.Privacy`
6. Captures, each beside its second of the recording, outside the repo: every part has its partner in the same place, and no picture, frame or word is theirs → `client/Assets/Game/ShopScreens/README.md`

**Must-hold:** none

**Notes:** The option "sell by itself" is T-084. Texts in a file of its own, see T-077. Offers for real money wait for the accounts of Apple and Google: their groups are not there until then. Everything of value is decided by the server; the screen asks and shows (law 1). Words only from `/strings`. A feature that is switched off or not unlocked says so in the words of the server. A thing of the recording that we do not have gets no button, its place stays free.
