# FEEL, round 2

State read: commit 90eaec67. **Film** = measured in the recording (30 pictures a second, so ±.03 s). **Ours** = read from code and its numbers; nothing of ours was seen moving, so every grade of ours is a reading, not a look. Seconds in brackets are film seconds. Ours counts fights in ticks (30 a second).
Left out because a ticket holds it: T-145, T-206, T-216 to T-223, T-225, T-231 to T-233, T-240 to T-242.

## Moments

| Moment | Film (measured) | Ours (read) | Gap | Grade |
|---|---|---|---|---|
| Button answers | 38 % darker in the first picture (.03 s), bright again after ~.07 s; ring from the same moment, gone after .23 to .33 (326.7) | 4 % smaller and at most 18 % darker over .08 s; ring .35 s | too faint | 7 |
| Page leaves | stands .13 to .17 after the press, then out to the right in .13 to .17, faster and faster | goes at once, out to the right in .20 | none to feel | 9 |
| Empty time between pages | .14 to .64 (its server) | the question to the server starts only when the old page is gone: .20 + the server's time | .2 on each page | 6 |
| Page comes | one block from the right, ~.17, nearly even | .17, strong ease-out | small | 9 |
| List comes | rows .05 apart | rows .05 apart, but grey rows come first and the real ones come in again | double entry | 6 |
| Grid of units comes | one block, .17 (327.17) | row after row, up to .3 | small | 8 |
| Tab inside a page | tab at once, old rows out to the right .13 to .17, short gap, new ones in from the right; tabs stand (27.3, 28.9) | old rows vanish, new ones come in from the right | no exit | 6 |
| Filter | grid swapped in one picture, ~.1 after the press (369.6) | entry by rows | small | 8 |
| Pop-up opens / closes | one picture / one picture, the dark with it (15.6, 33.9, 18.4) | .20 / .20 | slower, but soft | 8 |
| Number in the top bar | not seen changing in the menus | number runs .4 to .9, its bar jumps | bar | 7 |
| Home, hero change | only after a touch (ring seen each time), slide ~.4 to .65 (6.9, 10.1, 12.6) | .65, also by itself every 5.5 s | ours livelier | 9 |
| Home, banner | slide ~.27, every 1.5 to 3 s | .28 every 4.5 s | rarer | 8 |
| Home, standing | the painting does not move at all (0 % of its pixels); one side card moves always | painting breathes 1.2 %, light pulses | ours livelier | 9 |
| Team strip, standing | never still: figures sway, sparks rise, light runs over the wall every ~2.4 s, the leader's word pulses (313 to 316) | nothing moves | whole gap | 3 |
| Unit grid, mission list, menu, text pages | still for .9 to 2.5 s and more | still | none | 9 |
| Town, going on | ~.5, even slide (298.4) | .25, soft end | quicker | 8 |
| World map | glides in every direction, ~.3 each time | up and down free, sideways in jumps when enlarged | small | 7 |
| Summon, next banner | ~.33 (434.27) | T-220 | – | – |
| Growing | see "Growing" in test-loop; fire .4, ribbons .3, flash .2, word .2, a step each 1.1 | fire .38, flash at 1.5, word .26, a step each .9 | very near | 9 |
| Growing, before the tap | values and bar pulse without end, ~1 s (339 to 353) | three beats, arrows only, then rest | small | 7 |
| Start of a fight | wipe to black from the right .27; name after 1.2 with a run of light .4; field by hard cut; a circle of light per hero .2 apart; green words of what the team brings ~1 s; first action 3.7 s after the field shows (150 to 158.5) | card at least 2 s, still lines; then 1.4 s with "Battle 1/2" | shorter is fine, but nobody arrives | 6 |
| Item used | circle of light round the user ~.3, name over the user, place dull at once (158.6) | name .87 s, place turns into its waiting form, 4 % smaller while pressed; no effect on the field at all | user does not answer | 6 |
| Enemy falls | burst covers it and it is gone within ~.1; its chest lies there at once (160.1); the boss bursts as a star of light ~.25 (240.0) | lies .47, then fades .27, boss and hound alike | no beat | 5 |
| Wave change | line fades in .13, stands .65, mark slides .5; dark **wipes from the left** in .4, black .4, light from the left .45; party comes in from the right edge (162.5 to 164.5) | 3.0 s in all, line and mark alike; dark falls evenly over 1 s, light back in .27; party stands idle | wipe, arrival | 6 |
| Boss comes | strip and rules with the light; boss stands alone ~.5; white circle of light round it .4; the word sweeps in over it .33, stands ~1.3, bursts .3 (164.1 to 166.6) | strip and rules at 2.07 s, word at 2.6 s for 1.55 s; the boss itself comes like any enemy | no entrance | 5 |
| Camera | backdrop stands still in all stretches looked at; large blows fill the picture instead | moves only for the player's own Arts and up, at most 35 % nearer | ours richer, on purpose | 8 |
| Walking | both sides start ~a third of the field apart; the steps were too short and too covered to measure | – | not measured | – |
| Victory | stands 3.7, two lines spin in .7, leave letter by letter .63, black .3 | stands 2.2, word, stands 1.8, black .5; can be skipped after .6 | near (T-221) | 8 |
| Result numbers | run ≥ 2 s | 2.2 s, even | none | 9 |
| Chests | first falls at ~.55, .1 apart, closed ~1.5 (T-223) | .6, .09, 1.2 | none | 9 |
| Ten results of a summon | not in the recording | all ten stand there at once | own judgement | 5 |

Not in the recording: waking/evolving, the reveal of a summon. What is said about them is judgement, not measure.

## Finds, by effect on a player

Paths are under `client/Assets/Game/`.

1. **The team stands like a photo.** *annoys* · Units, Quests/PreparePage, Equip · `Units/Logic/TeamStrip.cs:99` draws a still `stand_` picture; no page with the strip moves it (`UnitsPage.cs:128`, `PreparePage.cs:94` only wait for data). The film's strip never rests, and it is the page seen most after Home. Should: idle of each figure, started .2 to .4 s apart; a soft light over the wall every 2.4 s; the leader's word pulses, ~1 s. Smallest repair: play the `idle` action the heroes already have for the fight (`client/Assets/Art/Units/u03/animation.json`: 48 pictures, 24 a second) in the kit's `art` part; where a hero has none, rise and sink by 2 pixels. One builder, all three pages use the one strip. Off with the calm setting.
2. **Every page waits .2 s too long.** *annoys* · Menu · `Menu/Logic/MenuDesk.cs:533-555`: `Leave()` lets the old page go, and only `Enter()` calls `LoadAsync`. Should: ask at the tap, so that the .2 s run while the server works. Trap: `LoadAsync` at 590 counts an answer only when the page `Stands`; the page on its way must count too, and a tap on Back during the slide must drop the answer.
3. **Lists come in twice.** *annoys* · Menu, UiKit · pages show grey rows "Coming i" (for example `Home/Logic/MissionsPage.cs:48`, `Quests/Logic/ExploringPage.cs:69`, `MenuPages/Logic/SocialPage.cs:108`), then rows with other ids, which `Menu/Logic/Layer.cs:47` opens as a new screen: both slide in. Should: one entry. Smallest repair, in one place: grey rows appear only after .3 s without an answer, by fading in .1 s; the real rows then take their place without a slide. With find 2 most pages never show them.
4. **A boss comes like any other enemy.** *annoys* · BattleView, BattleOverlay · `BattleOverlay/Logic/Overlay.cs:24` has only the strip and the word. Should: light is back, boss alone .5 s, a circle of light round it .4 s (bright rim, no white screen: R85, R87), and the word sweeps in while the circle fades. Smallest repair: one ring effect at the boss's feet, from tick 64 + 15, and `LastFrom` 78 → 82.
5. **A beaten enemy gives no satisfaction.** *annoys* · BattleView, after T-241 (same folder; T-241 draws the falling) · `BattleView/Logic/Figure.cs:11,161`: 14 ticks lying, 8 fading, the same for all. Should: ordinary enemy falls and is gone in ≤ .35 s with a burst of its element's pieces; boss: .25 s star of light, then ~.8 s of sinking. Smallest repair: `LieTicks` 14 → 4, `FadeTicks` for enemies 6, a burst on `UnitDied`; `Impact/Logic/ImpactShow.cs:365` already knows who fell. R85 counts the burst.
6. **Tabs and swipes inside a page have no way out, and always the same side.** *annoys* · UiKit, Menu · `Menu/Logic/Layer.cs:96` drops the old screen as soon as the new one is ready; `UiKit/Logic/Motion.cs:213-214` lets everything enter from the right. So on Items the rows vanish, and the **previous** team comes from the same side as the next one (`Units/Logic/UnitsPage.cs:120`, `Quests/Logic/PreparePage.cs:148`), unlike our own Town, shop and Home. Should: old part out in .15 s, new one in .17 s; for a swipe both at once and in its direction. Smallest repair: `Show` takes a side (-1, 1), the old screen leaves with it, parts with the same id stay. The side for "previous" is judgement: the film shows only "next".
7. **The wave change is a lamp that goes out.** *annoys* · BattleView, Motion · `BattleView/Logic/Moment.cs:25,49-54` darkens evenly; `Motion/Logic/Play/BodyShow.cs:513` lets the party stand idle. Should: the dark runs from left to right in .4 s with a soft edge, stands .4, the light comes from the left in .45; the party walks in from the right edge ~.4 s. Smallest repair: the one dark picture gets a soft edge and moves; the party gets its walk while it arrives. Length of 3.0 s stays.
8. **The button hardly darkens.** *small, but on each tap* · UiKit · `UiKit/Logic/Motion.cs:60`: .18 over .08 s. Should: ~.38 in the first picture, back within .1 s. Smallest repair: .18 → .38 and no easing in on the way down. `MotionTests.cs:17` asks only for more than .1.
9. **Using an item does not show who used it.** *annoys* · BattleOverlay (after T-221) · only the name appears (`BattleOverlay/Logic/Overlay.cs:538`), since `Effects/Logic/EffectShow.cs:292` leaves items out on purpose; the place only shrinks while pressed (`ItemPanel.cs:93`). Should: circle of light round the user, .3 s, growing, and a short light on the place used. T-221 holds the burst on the cards, not this. Smallest repair: the tap ring, large, in the item's color at the user's feet.
10. **Nobody arrives at the start of a fight.** *small* · BattleView, BattleOverlay · `Moment.cs:21-22`: heroes fade in .23 s apart, 1.4 s in all. Should: a circle of light per hero (~.4 s, .2 apart), and green words for what the team brings with it, ~1 s. Our shorter time is good: keep it under 2 s. Same effect as finds 4 and 9: build one circle, use it three times.
11. **Ten heroes appear as a table.** *small* · SummonScreens (after T-220) · `SummonScreens/Logic/RevealPopUp.cs:260`: all cards at once. Should (judgement, not in the recording): .06 s apart, each from 115 % to 100 % in .12 s, the best one last with a ring; a tap shows all. 
12. **Energy and rank bars jump while their neighbours run.** *small* · Menu · `Menu/Logic/TopBar.cs:106`. Should: run .4 to .9 s like the numbers, over the end and on from 0 at a new rank.
13. **The name of the stage is a still card.** *small* · BattleView · `BattleView/Logic/Places/StageCard.cs:60-70`. Should: black wipes in from the right .27 s, a light runs once along both lines, .4 s. Not on repeats.
14. **Growing stops inviting after three beats.** *small* · Units · `Units/Logic/GrowPage.cs:441-442`. Should: values and the gain on the bar pulse for as long as material lies there, ~1 s each, by brightness, not by place. Off with the calm setting.
15. **The map moves in jumps.** *small* · Quests · `Quests/Logic/MapPage.cs:78-83`: enlarged, up and down it scrolls freely, but a sideways swipe jumps to left, middle or right. Should: glide there in ~.3 s, as the film's map does in every direction (110 to 112).
16. **Unit grids come row by row.** *small* · UiKit · `UiKit/Logic/Motion.cs:82,146`. Should: one block, .17 s. Smallest repair: index 0 for rows with more than one part beside each other.

## Checked and dropped
- "Home needs more life": wrong. The film's painting stands still; ours already does more.
- "Hero page must move": its painting is the same kind as on Home; the film does not ask for it.
- Pop-up of .2 s instead of one picture: softer, hardly slower; leave it.
- Fewer seconds before the first action and after victory than the film: better for somebody who plays 50 fights a day.

## Who can work at the same time
- **A** Menu + UiKit: 2, 3, 6, 8, 12, 16 (one builder; same files)
- **B** Units (TeamStrip) and the kit's moving picture: 1, 14. Touches one UiKit part: agree on it with A first. T-225 and T-242 own the same folder.
- **C** BattleView + Motion: 4, 5, 7, 10, 13, after T-241
- **D** BattleOverlay: 9 and the word's time in 4, after T-221; uses C's circle
- **E** SummonScreens: 11, after T-220
- **F** Quests: 15, free now
