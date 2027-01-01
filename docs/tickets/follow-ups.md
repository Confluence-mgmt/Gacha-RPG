# Small finds of reviewers

None of them stopped a merge. Whoever next works in the file takes them along and deletes the line.

| From | Place | Find |
|---|---|---|
| T-241 | `BodyShow.cs` | `Shoulder = 0` turns no test red |
| T-223 | `BetweenFights.cs:84` | Event goods missing between two fights turn no test red |
| T-249 | `Offer.cs:90` | After a purchase an offer of another group in the same currency stays bright |
| T-249 | `Offer.cs:85` | With three prices 12,999 shows as 12K, too low |
| T-249 | `ShopPictureTests.cs:106` | Great Seeds look like normal ones; three currencies share one gold star |
| T-249 | `TownWaits.cs:48` | `_visited` is not cleared when the account changes |
| T-249 | `ExchangePage.cs:30` | Repeats the rule of `OpenShops.Exchanges` |
| T-145 | its ticket | Four heroes reach the cap on day 20, the spec wants day 45 to 90: decide with T-226 |
| T-240 | `tools/motion/face.py` | Another likeness formula turns no test red |
| T-230 | `RankingList.cs:127,133,199` | Page edge, clean-up after shrinking, two leaps in one load: no tests |
| T-221 | `Numbers.cs` | `next.Longer` set to 0 turns no test red; on a small phone a single hero's word finds no place in solo fights |
| T-217 | `u10`, `u15`, `u03` showcase | In Super Arts on a tall phone part of the weapon is off the glass; `sign` of u10 back on the blade |
| T-243 | HDR switched off | Compare in Unity |
| 368 | `AssemblyWallsTests.Unclear` | `using global::Game.One;` is missed, a using inside the namespace is a wrong alarm; neither is in our code |
