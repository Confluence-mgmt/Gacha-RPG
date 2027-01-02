## T-275 No picture too many, and a heavy hit weighs

**User:** Nothing flickers when a fight begins, and when my Arts strike I see at once how hard

**Lane:** serial

**Read:** This file, `client/Assets/Game/UiKit/README.md`, `client/Assets/Game/BattleOverlay/README.md` (Numbers), R59, R119, `docs/pictures/T-254/third-build/README.md` on branch `claude/T-254-first-play`

**Borrows:** What is there: the roles and colors of the kit, the texts "Critical" and "Super critical", the board that says who gives way

**Owns:** `docs/pictures/T-275/`

**Stays out of:** hold and shake (`Impact/`, T-264, T-222), the big words (T-274), `OpeningLessons.cs`

**Blocked by:** T-270, T-264

**Done when:**
1. Nothing of the card before a fight is drawn after its fade, in no picture until it is destroyed. `LiveScreenTests.NothingOfItComesBackAfterTheFade`; in Unity `BattleSceneTests.NothingOfTheCardComesBackAfterItsFade`
2. The sum of an Arts is at least a third of the field wide on a phone, whole at once, and larger the more it took. `SumTests.ASumIsAThirdOfTheField`
3. It comes on no face, stands still while it is read, and has left before it lies on a face for long. `SumTests.NoSumComesOnAFace`, `ASumStandsStill`
4. A critical hit has its own word in red, and so has a sum of which half was critical. `SumTests.ACriticalHitHasItsWordInRed`, `ASumSaysWhatItWas`. A sum is what all its blows did: `EverySumIsWhatItsBlowsDid`
5. Pictures, before and after: `docs/pictures/T-275/`

**Must-hold:** One running number for each of our heroes stays (R119). `NoMoreClutterThanBefore`, `NothingCoversANumber` and `NumbersStayReadable` stay as they are

**Notes:** The flash. In the film the card is not seen for two pictures and stands there whole in the third: the one in which `KitScreen` destroys itself. How thin a part was hung only on the `CanvasGroup` around it, and each picture and letter under it was solid by itself. That Unity takes the groups away before what they hold is concluded from that, not proven: Unity runs on main only. So whatever has faded is made clear by itself, and is switched off before it is destroyed. The sum: on a tablet it is as large as on a phone, as who fights there is, so less than a third of the wider glass. Where the field is low and full (eight heroes on a small phone) it takes the largest size that leaves every face free, and that can be less than a third too. A great hit asks for its whole room when it comes, or each digit would push the name over it (`ANameDoesNotTremble`).
