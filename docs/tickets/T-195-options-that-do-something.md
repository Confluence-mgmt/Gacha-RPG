## T-195 Options that do something, and help

**User:** I set the text larger, the cut-ins shorter, and find help

**Lane:** parallel

**Read:** This file, spec 6.3 (cut-ins short or off), 14.2 and 14.4, T-011, `client/Assets/Game/MenuPages/README.md`, `client/Assets/Game/UiKit/README.md`, R25

**Borrows:** The values are saved since T-011, but no page sets them and nothing reads them; `SeenCutIns.Mode` is only set by tests

**Owns:** `client/Assets/Game/MenuPages/`, `client/Assets/Game/UiKit/`, `client/Assets/Game/Comfort/`, `strings/text/menu_pages.en.json`

**Stays out of:** `client/Assets/Game/Impact/` beyond its public `Mode` (T-179), the text of legal pages

**Blocked by:** none

**Done when:**
1. Cut-ins: long, short, off; the fight follows at once → `OptionsTests.CutIns`
2. Text size in three steps: every page of the app still fits at the largest, in the pictures on all three screens → `LargeTextTests.EveryPageFits`
3. Shapes beside the colours of the elements, wherever a colour alone says it today → `ShapeTests.EveryPlace`
4. Help: a page of short answers for a new player (elements, Break, Arts, growing, rooms) with true sentences only → `HelpTests`
5. Licences of everything foreign in the app, made from what is really in it, so that a missing one makes the check red → `LicencePageTests.NoneIsMissing`
6. Judged blind on the small, tall and tablet picture: 12 of 14 or more (R25)

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
