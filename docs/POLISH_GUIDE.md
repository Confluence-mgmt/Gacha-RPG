# Polish guide: what makes a game feel finished

Research of 1 January 2027. It adds to `docs/DESIGN_ADDON.md` and `docs/REFERENCE_TOUR.md` and overrules nothing: where a rule here meets a ruling (R59, R85, R87, R98, R103, R107, R112), the ruling wins and the line says so.

**How to read a line.** The rule, then how to test it, then the mark, the source, and where it applies.
- `[new]`: our documents say nothing. `[sharper than X]`: X says something weaker or vaguer.
- `[our guess]`: no source gives that number. It is a starting value to tune on a phone.
- A source beside a guess supports the idea, not the number.
- "px" is our canvas, 1080 wide. On a phone 360 dp wide 1 dp is 3 px; on one 393 pt wide 1 pt is 2.75 px; on one 375 pt wide 2.88 px.
- "Code today" is what the checkout showed on 1 January. Look again before making a ticket.

## The 15 with the largest effect

1. **Heat is a budget: a frame in a normal fight takes at most 11 ms of work, not 16.7.** Unity advises about 35% idle time in each frame. Test: middle value of CPU and of GPU time, each, in minute 15 of fights in a row. [sharper than spec 19.3, which names 60 frames and no heat] [source](https://unity.com/how-to/best-practices-for-profiling-game-performance) Battle.
2. **No slow session: fewer than 25% of frames over 34 ms, and under 5% [our guess] over 16.7 ms.** Google counts a session slow above 25%, at 50 ms and at 34 ms, and says Play will steer people away from games that cannot hold 20 frames. Test: 10 minutes of play on the weakest phone we support. [new] [source](https://developer.android.com/topic/performance/vitals/slow-session) Whole app.
3. **First picture of our own in under 2 s [our guess], never 5 s; Home in 5 s [our guess], 8 s at worst.** Android calls a cold start of 5 s or more excessive, a warm one from 2 s, a hot one from 1.5 s. Test: `adb shell am start -S -W`, ten times, mid-range phone. [sharper than spec 19.3, "8 seconds to Home"] [source](https://developer.android.com/google/play/vitals/launch-time) Boot.
4. **Nothing is compiled or loaded in the middle of a fight: no frame over 50 ms in the first fight after an install.** Record the graphics states on a real phone, warm them up bit by bit behind the stage name. Test: fresh install, first Arts of each hero. [new] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-loading-stalls-hitches) Battle loading, `Effects`, `Impact`. Code today: no warm-up found.
5. **A repeated ceremony has a 2-second version.** The art director of a large card game names about two seconds as the sweet spot between "special" and "tiring at the fiftieth". Test: from the second pull of a session on, touch to first result takes at most 2 s. [sharper than add-on 8, where steps 2 to 4 take 2.6 s each time] [source](https://www.pcgamer.com/behind-the-addictive-psychology-and-seductive-art-of-loot-boxes/) Summon, chests, level up.
6. **A tap skips to the next beat, not to the end, and after a beat has been seen.** One large game has four such stops in one ceremony: about 30 s in full, 5 to 6 s with taps. Each new fact stands for .3 s [our guess] before a tap may pass it. Test: tap as fast as you can, then name what you got. [sharper than add-on 8, "skip is always visible"] [source](https://gamebiz.jp/news/435698) Summon, results, growth.
7. **Touch is answered in the next picture: the change is on the glass within 69 ms, a dragged thing within 2 frames [our guess].** In a study people noticed a late answer to a tap from 69 ms and to a drag from 11 ms. Test: film at 240 pictures a second. [sharper than add-on 7.1, "within 80 ms" and nothing about dragging] [source](https://arxiv.org/pdf/2408.02525) All buttons, items dragged in a fight, the summon crystal.
8. **The struck one trembles while everything is frozen, the striker hardly; strongest at first, then fading to nothing.** Side to side on the ground, up and down in the air; its hit area does not move. Width: 6 px for a skill, 12 px for an Arts [our guess]. Test: step through the pictures of a freeze; the target is never in the same place twice. [sharper than add-on 7.2, which only says "freeze"] [source](https://nintendowire.com/news/2022/12/12/this-week-in-sakurai-12-5-12-11-fine-tuning-hit-stop-and-cheating-the-system/) [and](https://sourcegaming.info/2015/11/11/thoughts-on-hitstop-sakurais-famitsu-column-vol-490-1/) `Impact`, `Motion/Enemy`.
9. **Loudness of effects follows success.** In an experiment with 1,699 players of an action RPG, feedback tied to succeeding raised every motive, simply making it bigger lowered them. Test: put basic, skill, critical, Arts, Break side by side without sound; five people out of five put them in order. [new] [source](https://spiral.imperial.ac.uk/entities/publication/253c32f5-d124-4a23-88b5-9aaaf114608d) Battle. Calm the basic hit before enlarging the Arts.
10. **Win before you lose: the first 3 real fights are won by at least 99% of new players [our guess].** One studio gained 2 to 3% next-day return from a safe first win, and 5 to 6% from faster loading plus an easier tutorial. Test: server counts. [sharper than spec 5.1, where only the opening fight cannot be lost] [source](https://services.google.com/fh/files/events/googleplay_games_that_retain_nov_2021.pdf) Stages 1-1 to 1-3.
11. **The first session has a good place to stop every 3 minutes.** The middle mobile game has sessions of 3.1 to 3.5 minutes, the best quarter 5.2; ours is planned for 12. Test: close the app after each step; you come back to the next step, never to one you finished, in under 10 s [our guess]. [sharper than spec 5.1] [source](https://investgame.net/wp-content/uploads/2026/01/2026-01-27-2026-mobile-pc-benchmarks_compressed.pdf) `FirstSession`.
12. **First download under 200 MB on iPhone.** Above it the store asks before using mobile data. On Play, 200 MB is where a game needs asset packs. Test: the size in App Store Connect for one phone, not the size of the file we upload. [sharper than spec 19.3, "250 MB"] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-reduce-build-size) [and](https://developer.android.com/guide/playcore/asset-delivery) Builds.
13. **Real touch areas of 144 px on a 360 dp phone.** Android asks for 48 dp; our 124 px are only 41 dp there. Enlarge the invisible area where the reference layout fixes the drawing (R59). Test: script over all captures at 360 and 375 wide. [sharper than add-on 4.3, "124 px, about 44 points"] [source](https://developer.android.com/guide/topics/ui/accessibility/apps) `UiKit` token `tap`.
14. **Smallest text 33 px, and 48 px for sentences people read.** Apple: least 11 pt, normal 17 pt. Our 30 px are 10.4 pt on a 375 wide phone and our 40 px are 14 pt. Test: script, and read a skill text at arm's length. [sharper than add-on 4.3, "30 and 40 px"] [source](https://developer.apple.com/design/human-interface-guidelines/designing-for-games) `look.json` sizes `smallest`, `body`.
15. **Sight, sound and hand as one blow: sound begins within 1 frame before and 5 frames after the picture of contact [our guess].** People notice sound that is 45 ms early or 125 ms late (measured with speech). Test: film the phone with sound at 240 pictures a second, 20 hits. [new] [source](https://www.itu.int/dms_pubrec/itu-r/rec/bt/R-REC-BT.1359-1-199811-I%21%21PDF-E.pdf) `Impact`, `Sound`.

## 1. Menu motion

- Things come in with a soft end, leave with a fast end, never at even speed. Curves of a large design system: in (.05, .7, .1, 1), out (.3, 0, .8, .15). Test: script, no linear ease except for fades and spinning. [new: as a check] [source](https://github.com/material-components/material-components-android/blob/master/docs/theming/Motion.md) All `Motion` curves. Code today: fits.
- Leaving is shorter than arriving: about 195 ms against 225 ms. [sharper than add-on 7.1, which gives two numbers for screens only] [source](https://m1.material.io/motion/duration-easing.html) Pop-ups, side sheets, toasts.
- No way from page to page takes longer than 400 ms in all; one that fills the screen may take 375. Test: tap to last thing at rest. [sharper than the tour: .2 out, then .3 for the list, has no sum] [source](https://m1.material.io/motion/duration-easing.html) All pages. Code today: 200 out and up to 300 in, so about 500 for lists. R59 wins; the content of the first row must stand by 400.
- Small answers (tick, switch, tab light) take about 100 ms; a box or sheet 200 to 300. Nothing that is no ceremony takes 500. Test: list all times in the tokens. [sharper than add-on 7.1] [source](https://www.nngroup.com/articles/animation-duration/) `UiKit`.
- Rows follow each other by 20 ms in the published guide; the reference game measures 50. Keep 50 for up to 6 rows, all in place by 300 ms. [sharper than the tour, which has no upper number of rows] [source](https://m1.material.io/motion/choreography.html) Lists.
- The list starts in one clear direction; a grid fills left to right, then down. Never all at once, never from the middle. [new] [source](https://m1.material.io/motion/choreography.html) Unit list, items, shop.
- On a tablet, movement over the whole screen takes about 30% longer. [new] [source](https://m1.material.io/motion/duration-easing.html) Tablet layout.
- A tap during a movement always counts, and the movement jumps to its end. Test: robot taps every button 50 ms after a page opens; all arrive. [sharper than add-on 7.1, "can always act": now a test] [source](https://developer.apple.com/design/human-interface-guidelines/motion) All pages.
- Overshoot only on two things: a released button and a reward. Much bouncing makes the whole game look like a toy. Test: count overshoots on a page, at most 1 at a time. [new] [source](https://gamebiz.jp/news/435698) `UiKit`.
- The light of the chosen tab travels to the new tab instead of going out here and on there. 200 ms [our guess]. [new] [source](https://gamebiz.jp/news/435698) Tab bar, tabs in pages.
- Four grades of effect for menus (small, middle, large, feast), each with one sample. Each event is given one by how often it comes and how much it matters. A daily event never gets a feast. Test: table with all events. [new] [source](https://gamebiz.jp/news/435698) `UiKit` gallery.
- Number running up: length grows with the size of the change, 400 to 900 ms, soft end, digits of equal width, last value exact. Tick sounds at most 15 a second, rising in pitch [our guess]. Test: 9 to 10 and 0 to 1,000,000 both look right. [sharper than add-on 7.1: tick rate] No primary source found. Results, growth, currency.
- Several numbers start 100 ms apart and the most important one ends last; all are done in 2 s, a tap ends all [our guess]. [new] Results page 1, growth.
- The counter in the top bar starts to run when the first coin arrives, not when it leaves. Test: picture by picture. [new] [our guess] `RewardFlight`.
- "Less movement" is a switch of its own: slides become fades, no parallax, no idle sway. Test: switch on, film all pages, nothing moves more than 24 px [our guess]. [new] [source](https://developer.apple.com/design/human-interface-guidelines/accessibility) Options. Code today: pages reuse "reduced shake"; take the phone's own setting as the first value.

## 2. Fight feel

- Freeze both, striker and struck, for the same time. Longer for harder blows, with a cap that nothing breaks (ours is 200 ms). [sharper than add-on 7.2: same time and a cap] [source](https://sourcegaming.info/2015/11/11/thoughts-on-hitstop-sakurais-famitsu-column-vol-490-1/) `Impact`.
- Shots and spells thrown from afar freeze less than a blade. Start at 60% [our guess]. [new] [source](https://sourcegaming.info/2015/11/11/thoughts-on-hitstop-sakurais-famitsu-column-vol-490-1/) Mages, archers.
- During the freeze the striker still creeps a little, 1 to 2 px [our guess], and cloth goes on. A frozen picture must not look like a fault. [new] [source](https://nintendowire.com/news/2022/12/12/this-week-in-sakurai-12-5-12-11-fine-tuning-hit-stop-and-cheating-the-system/) Heroes.
- Ease into the pain pose over the first 4 pictures of the freeze instead of snapping. [new] [source](https://sourcegaming.info/2015/11/11/thoughts-on-hitstop-sakurais-famitsu-column-vol-490-1/) Enemies. In true pixels that means one drawing between, not a blend.
- The tremble grows when the camera is far and shrinks when it is near, so that it looks equal. [new] [source](https://nintendowire.com/news/2022/12/12/this-week-in-sakurai-12-5-12-11-fine-tuning-hit-stop-and-cheating-the-system/) Giant bosses, cut-in zoom.
- Camera shake adds up: each blow adds to one value from 0 to 1, the shake is that value squared, it falls in a straight line. .3, .6 and .9 then give 3, 22 and 73% shake. Test: unit test. [sharper than add-on 7.2, where each blow has its own shake] [source](http://www.mathforgameprogrammers.com/gdc2016/GDC2016_Eiserloh_Squirrel_JuicingYourCameras.pdf) `HitShow.Shake`. R98 wins for the heroes' own film timing.
- In 2D, shake moves and turns; turn at most .6 degrees [our guess]. [new] [source](http://www.mathforgameprogrammers.com/gdc2016/GDC2016_Eiserloh_Squirrel_JuicingYourCameras.pdf) Only the field, never cards, text or buttons. Off for pixel figures if the turn makes their edges crawl.
- Use smooth noise instead of a new random point, so that slow motion and pause still look right. [sharper than the code: a new point each 67 ms] [source](http://www.mathforgameprogrammers.com/gdc2016/GDC2016_Eiserloh_Squirrel_JuicingYourCameras.pdf) Compare both on film first: the 67 ms were measured.
- The largest shake is used less than once in 10 s [our guess]. "Shake is like salt." Test: count in ten recorded fights. [new] [source](http://www.mathforgameprogrammers.com/gdc2016/GDC2016_Eiserloh_Squirrel_JuicingYourCameras.pdf) Battle.
- Every blow has a wind-up that can be read: at least 150 ms for a hero's blow, 2 s for a boss's big one (spec 6). Test: stop the film before the blow, five people say who will strike. [sharper than add-on 9.2, which gives pictures only] [our guess for 150 ms, from the held wind-ups in `docs/MOTION.md`] Battle.
- A cut-in of 2 s is enough to show who someone is, and the eye needs a path: face or weapon stays in one third of the picture. [sharper than add-on 7.3: path of the eye] [source](https://www.4gamer.net/games/387/G038749/20200905006/) Cut-ins. R95 and the lengths in `combat.cutIn` stay.
- A damage number shows its value by the second picture, is largest then, and has reached normal size by 120 ms. It stays still for half of its life. [new] [our guess] `Numbers`. Code today: eight at most, joined within .3 s, already good.
- A number never covers the face of the target or the spot of impact. Test: script over captures of ten fights. [sharper than the limits of R87, which speak of light only] [our guess] `Numbers`.
- After a loud second comes a quiet one: 300 ms without light, shake or number before the final blow [our guess]. [sharper than add-on 7.3, "still beat", which is for cut-ins only] Break, last enemy.
- Players found a large card game slow when its makers made every effect long to be clear; they then sped up everything before release. Test: with Auto at 2x nobody waits for a picture longer than 500 ms [our guess]. [new] [source](https://gamebiz.jp/news/192687) Battle.
- At 2x the order of sizes must still be readable: at least 2 pictures of freeze for a skill, 4 for an Arts [our guess]. [new] Code today: halves all.

## 3. Dense pages on small phones

- Look at each page on a real phone before approval; on a monitor everything seems readable. Test: the judge gets the capture at the true size in hand, 65 to 70 mm wide. [sharper than add-on 12, where the judge sees captures of no fixed size] [source](https://www.famitsu.com/news/202208/27273673.html) All UI tickets.
- Three ranks of text and no more in one card: value, name, rest. Neighbours differ by at least 1.25 in size or clearly in weight [our guess]. Test: blur the capture by 12 px; the value is still found first. [new] [source](https://www.famitsu.com/news/202208/27273673.html) Unit cards, shop rows, results.
- 4.5 to 1 for text, 3 to 1 for text from 18 pt (50 px) or bold from 14 pt (39 px). [sharper than add-on 0.1: the large case] [source](https://developer.android.com/guide/topics/ui/accessibility/apps) All.
- 3 to 1 for icons, bars, frames of buttons and the edge that says "chosen". Test: script on captures. [new] [source](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast.html) Element signs, gauges, tabs.
- Measure contrast on the lightest and the darkest place behind the text, not on the average. Text over a painting gets a plate or a dark edge of 4 px. Test: worst place in the capture passes. [sharper than add-on 12 step 6] [our guess for the edge] Home, banners, platforms.
- About 12 pt (33 px) between buttons with a frame, 24 pt (66 px) around bare icons. Where R59 fixes less, the two touch areas meet in the middle and never overlap. [new] [source](https://developer.apple.com/design/human-interface-guidelines/accessibility) Item rows in the fight, Home.
- Yes and "spend" are never under the place the last tap was on. Test: double tap on each button that opens a box spends nothing. [new] [our guess] Shop, summon "Again", energy.
- One thing on a page moves to call for a tap, and it is the one we want. Eyes go to what moves. Test: 3-second film, count. [sharper than add-on 5.4, "one, not five"] [source](https://www.famitsu.com/news/202208/27273673.html) Home, Results.
- Keep empty space round the main thing: at least 40 px on all sides [our guess]. [new] [source](https://www.famitsu.com/news/202208/27273673.html) Growth, summon banner.
- A list cut by the edge shows at least a third of the next row [our guess], so one sees that it goes on. Test: captures at three heights. [new] Lists.
- Large numbers are shortened from six digits on (123.4K), and one tap shows all of it; damage keeps all digits [our guess]. [new] Top bar, shop.
- Long work has a shortcut: do all, take all, repeat. Test: daily round in at most 15 taps [our guess]. [sharper than add-on 2, "claim all"] [source](https://www.famitsu.com/news/202208/27273673.html) Missions, gifts, growth.
- What branches off a page opens over it, so that the place is not lost. At most two levels deep. [sharper than the tour: now a limit] [source](https://gamebiz.jp/news/218678) Units, stages.
- The page you see most gets the most of its own pictures, the third level only parts of the kit. This also loads faster. [new] [source](https://gamebiz.jp/news/218678) All pages, and for the artist's list (R112).

## 4. Life on Home and hero pages

- Breathing: one breath in 3.3 to 5 s (people: 12 to 18 a minute). Chest and shoulders move, feet stay; at most 1.2% in height [our guess, as the painted giant has]. Test: film, count. [sharper than add-on 5.4, "a figure breathing"] [source](https://my.clevelandclinic.org/health/articles/10881-vital-signs) Home, Units.
- Eyes blink about 17 times a minute (the average of people at rest), each for about 150 ms [our guess], never at even distances. Test: no two pauses alike within a minute. [new] [source](https://pubmed.ncbi.nlm.nih.gov/9399231/) Painted heroes, if the artist delivers closed eyes (R112: ask for that layer).
- Three clocks that do not fit into each other: breath, cloth, light. So the whole never looks like a loop. Test: first and tenth loop differ. [new] [our guess: 4.0, 5.3 and 7.1 s] Home.
- Cloth and hair follow the body 2 to 3 pictures later, also in the painted figure. [sharper than add-on 9.2, which speaks of fights] Home.
- Depth: 3 layers, and the far one moves a third of the near one. At most 24 px to each side when the phone is tilted, soft, back to the middle in 1 s; no answer to shaking on a bus [all our guess]. [new] Home, hero page. Off with "less movement".
- A tap on the figure is answered in 100 ms by a movement, the voice may come later. Three answers at least, never the same twice in a row [our guess]. [sharper than add-on 5.3, "reacts with a voice line"] Home.
- Small lights and dust: at most 20 at a time [our guess], all drifting in the direction of the light of the painting, none in front of a face or a word. [sharper than add-on 12.2, "no particle without a cause"] Home.
- Movement that belongs to somebody: wind moves cloth, leaves and smoke in one direction. Test: still picture with arrows. [new] [our guess] Home, Town.
- After 30 s without a touch the figure does one larger thing, then rests [our guess]. [new] Home.
- Nothing moves in a waiting pop-up's background; it stands still and dark. Saves heat, and the box is alone. [new] [our guess] All pop-ups. Code today: look whether pages behind still draw.
- Idle movement is not drawn by rebuilding the page: what moves lies on its own mesh or canvas. [new] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-ui) Home, top bar timers.

## 5. Rewards and the summon

- The player does the first thing with the hand, and the hand feels weight: the crystal follows the finger, slower the farther it goes. [sharper than add-on 8 step 1: resistance] [source](https://www.pcgamer.com/behind-the-addictive-psychology-and-seductive-art-of-loot-boxes/) Summon. Code today: pull of 400 units, good.
- Do not show the rank too early. One studio removed colours that came before the reward because they "killed the anticipation". The first sign comes after the strike, and for one unit at a time. Test: cover the sound; nobody knows the rank in the first .4 s. [sharper than add-on 8] [source](https://kotaku.com/why-opening-loot-boxes-feels-like-christmas-according-1793446800) Ten pulls: the rings speak for this unit, not for all.
- Sign, then pause, then thing. The pause before a 5-star or higher is twice that of a 3-star, .4 against .2 s [our guess]. [new] Summon.
- Every rank has its own sound and hand signal, so that one knows with closed eyes. Test: five of five name the rank without looking. [new] [our guess] Summon.
- The one shown last is the best, and the page after it shows all, at rest, for as long as one likes. [sharper: order] Code today: fits. Summon.
- First time in full, later at half. What is a once-in-a-life event may refuse the skip for its first 1.5 s [our guess]. [sharper than add-on 7.3, which has this for cut-ins] [source](https://gamebiz.jp/news/435698) First Ascended, first clear of a boss. Apple wants motion that can be cancelled, so keep it that short.
- The peak of a movement comes at about 40% of its time, and the rest lets it ring out. In a large card game: picture 30 of 80. Test: mark the peak in each ceremony. [new] [source](https://gamebiz.jp/news/192687) Level up, evolve, chests.
- Chests land 80 to 120 ms apart, each a little higher in tone, and one pause before the rare one [our guess]. [new] Results page 2, T-223.
- A reward is named, shown and counted before it flies: 400 ms at rest [our guess]. [sharper than add-on 7.1] Claims.
- Defeat gets care too: two things that would help, each with a button, and no more than 1.5 s of sad picture [our guess]. [new] `Results-lost`.
- After a win of worth, one quiet moment for the heroes before the numbers begin, .6 s [our guess]. [sharper than the tour: win words first] [source](https://www.famitsu.com/news/202208/27273673.html) Results.

## 6. Sound and hand

- No vibration in the game today, so: one small list, the same signal for the same thing everywhere. Light: main button, tab. Middle: critical, chest. Heavy: Break, last blow. Success: level up, summon. Test: table with at most 8 entries [our guess]. [new] [source](https://developer.apple.com/design/human-interface-guidelines/playing-haptics) New `Haptics` beside `Cues`.
- Frequent things get very weak signals or none; basic hits none. At most 2 a second in a fight [our guess]. [new] [source](https://developer.android.com/develop/ui/views/haptics/haptics-principles) Battle.
- Strength and sharpness follow the picture: hard blow, sharp; magic, round. [new] [source](https://developer.apple.com/design/human-interface-guidelines/playing-haptics) Battle.
- On Android use the built-in effects, never a plain `vibrate(ms)`; the motor rings on for 20 to 50 ms. A phone that can only buzz gets nothing. [new] [source](https://developer.android.com/develop/ui/views/haptics/haptics-principles) Native bridge.
- Own switch in the options, and the phone's setting counts. [new] [source](https://developer.apple.com/design/human-interface-guidelines/playing-haptics) Options.
- Sound waits for no long buffer: 512 samples instead of 1024, 10.7 ms instead of 21.3 for each. Test for crackling on three cheap phones, go back if it does. [new] [source](https://docs.unity.com/en-us/engine/6000.0/manual/audio/optimization/audio-threads/buffer-size-sample-rate) `AudioManager.asset`. Code today: 1024.
- Short sounds are unpacked at load and in mono, music streams. Test: script over import settings. [sharper than the Sound README, which has music only] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-reduce-memory) `Resources/Cues`.
- No silence at the head of a sound file: the first loud sample within 5 ms [our guess]. Test: script. [new] All cues; put it into the order for the sound maker (R112).
- Whole game at -16 LUFS on average, peaks not over -1 dB. Test: ten minutes recorded and measured. [new] [source](https://www.audiogang.org/wp-content/uploads/2015/04/IESD-Mix-Ref-Levels-v03.02.pdf) Order for the sound maker. Another old guide says -18 for handhelds.
- One heavy blow pushes the music down by 6 dB for 200 ms and lets it return in 400 ms [our guess]. [sharper than add-on 7.2, "sound drops out" at a Break] Battle.
- At least 3 versions of each sound that comes more than ten times a minute, and never one twice in a row; the 8% of pitch alone is not enough [our guess]. [sharper than add-on 7.2] Basic hits, taps.
- Every sound that carries news is also seen. Test: play a stage without sound. [new] [source](https://developer.apple.com/design/human-interface-guidelines/motion) Battle warnings.

## 7. Speed, heat, loading, size

- When the phone says it is getting hot, step down one thing at a time: resolution of the field to 80%, then fewer sparks, then 30 frames. Buttons and text stay sharp. Test: 30 minutes at 30 degrees. [new] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-rendering) Whole app. Code today: only the saver switch.
- Ask Android for its heat at most once in 10 s; act at .85, not at 1. [new] [source](https://developer.android.com/games/optimize/adpf/thermal) Whole app.
- A page at rest for 10 s [our guess] draws 30 pictures a second, and is back at 60 with the touch. [sharper than spec 14.4, where a switch does it] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-rendering) Menus, story, room. Test: no slow first picture after the touch.
- Phones with more than 1080 points across draw the field at no more than 1080. [new] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-rendering) Battle. Pixel figures must still land on whole points.
- A long list makes only what is on the glass, 10 to 15 rows, and uses them again. Unity measured over 600 ms before and 50 after. [new: as a number] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-ui) Unit list, items, gifts. Test: 500 units, open in under 100 ms [our guess].
- What changes each second stands apart from what does not. [new] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-ui) Timers, top bar.
- Only one camera draws. [new] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-optimize-rendering) Battle with menu over it. Test: frame debugger.
- High colour range (HDR) off unless an effect needs it. [new] [our guess: measure both] `Pipeline.asset`. Code today: on.
- Memory: the app stays under 900 MB (spec) also after 20 fights and 50 page changes, and grows by less than 30 MB from fight 5 to 20 [our guess]. [sharper than spec 19.3: leaks] [source](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/mobile-performance-optimization/mobile-reduce-memory) Whole app.
- Crashes seen by players under 1.09% and "not responding" under .47% of daily users; above it Play shows the game to fewer people. On one phone model the limit is 8%. [sharper than spec 19.3, "99.5% of sessions": another measure] [source](https://developer.android.com/google/play/vitals) Release gate.
- No frame over 700 ms outside loading, no work over 100 ms [our guess] in one go on the main thread. [new] [source](https://developer.android.com/topic/performance/vitals/render) Login, config, decoding pictures.
- Waiting: under .1 s nothing; up to 1 s the button says so; from 1 s the shape of the page; from 10 s a true percentage and a way out. [sharper than add-on 5.10] [source](https://www.nngroup.com/articles/response-times-3-important-limits/) All calls to the server.
- Something always moves while loading. A screen that stands still feels longer and looks broken. [sharper than the tour: stage name between two lines] [source](https://gamebiz.jp/news/435698) Battle loading, updates.
- The launch picture looks like the first page, without logo and words. [new] [source](https://developer.apple.com/design/human-interface-guidelines/launching) Boot.
- The new player never waits for a second download: all of the first session is in the first package, the rest loads behind it. Test: flight mode off only at login, slow net of 1 Mbit/s. [sharper than spec 19.3, "other art streams later"] [source](https://developer.apple.com/design/human-interface-guidelines/designing-for-games) Builds.
- Each 6 MB cost small apps about 1% of installs, each 200 MB about 1% for games of 500 MB and more. So 20 MB less are worth little, 100 MB something. [new] [source](https://medium.com/googleplaydev/shrinking-apks-growing-installs-5d3fcba23ce2) Priorities. A link, not a proof; one studio saw no gain.
- Return from the background shows the same page in under 1.5 s. [new] [source](https://developer.android.com/google/play/vitals/launch-time) `Resume`.

## 8. First ten minutes and coming back

- Measure to beat: of 100 new players 22 return the next day in the middle game, over 30 in the best quarter; on day 7 just under 4, and 6 to 7. All kinds of games, 2025. [sharper than spec 19.4, which collects and has no goal] [source](https://investgame.net/wp-content/uploads/2026/01/2026-01-27-2026-mobile-pc-benchmarks_compressed.pdf) First test with players.
- Touch to the first own blow in under 60 s from the first start, age question included [our guess]. [sharper than spec 5.1: step order only] [source](https://developer.apple.com/design/human-interface-guidelines/onboarding) `FirstSession`.
- No page of text, logo film or notice before the first fight. What the law asks for stays. [sharper than spec 5.1] [source](https://developer.apple.com/app-store/onboarding-for-games/) Boot.
- One new thing at a time, done by hand, then once without help. Test: each lesson has a second time without hint, and 80% pass it [our guess]. [sharper than spec 5.1] [source](https://developer.apple.com/app-store/onboarding-for-games/) `OpeningLessons`.
- Lessons come when they are needed, not all at the start: several short ones. [sharper than spec 5.2] [source](https://developer.apple.com/app-store/onboarding-for-games/) Growth, raid, arena.
- A hint appears only after 3 s without the right touch [our guess]. Whoever knows the kind of game sees none. [new] [source](https://developer.apple.com/app-store/onboarding-for-games/) `CoachScreen`.
- Every step is counted with its time; a step that loses more than 5% of those who began it gets a ticket [our guess]. Watch five people on film: one studio found that a single jump was too hard, slowed it, and nearly all finished. [sharper than spec 19.4] [source](https://services.google.com/fh/files/events/googleplay_games_that_retain_nov_2021.pdf) First session.
- Show early what comes late: the strongest picture of the game within the first 2 minutes. The opening fight does this. [spec 5.1 has it; the source backs it] [source](https://services.google.com/fh/files/events/googleplay_games_that_retain_nov_2021.pdf)
- The day ends with something that is not finished: one thing half full, one thing ready tomorrow, both seen on the last page [our guess]. [new] Results, Home.
- Ask for messages, ratings and money only after the first session. [sharper than spec 5.1: ratings too] [source](https://developer.apple.com/design/human-interface-guidelines/onboarding) Boot, Home.
- The first summon ends in use: the new hero stands in the team and in the next fight without a single tap. [sharper than spec 5.1: by itself] [our guess] `FirstSession`. Code today: a team made by itself.

## 9. Small faults that look cheap, and the cure

Each is `[new]` as a check unless marked. Cures without a link are `[our guess]`. Make a script where "script" stands.

| Fault | Cure, with a test |
|---|---|
| Pixels of two sizes side by side | One pixel of art is 2 px everywhere (R75). On glass 720, 1170 or 1440 wide draw at a whole multiple, then scale once. Script: widths of pixels in captures of four phones |
| Pixel figures crawl or shimmer when moving | [Point filter, same pixels per unit, pivots on whole pixels](https://docs.unity.com/en-us/engine/6000.0/manual/unity2d/2d-urp/2d-pixelperfect/prep-sprites); rest position always on a whole point |
| Blurred figure at rest after a zoom | The camera returns to exactly 1.000. Unit test |
| A figure slides over the ground | Foot on the ground moves less than 2 px in a step, measured on the sheet |
| No contact with the ground | Shadow under each figure; it gets smaller and lighter in a jump, and comes back in the picture of landing |
| Light on a figure from another side than in the painting | One direction for each place, in its file; the judge names it from figure and ground apart |
| Everything fades in the same way | Each thing comes from where it belongs (add-on 7.1). At most one plain fade a page |
| Two things move with different curves at once | Script: only the two curves of the tokens |
| Numbers jump sideways while they run | Digits of equal width (add-on 4.3). Script: width of "1111" equals "0000" |
| A value snaps after an answer of the server | It rolls or bumps; going back is shown as well, never silent |
| A page shows 0 or an empty frame for one picture | Shapes until data is there. Film of each opening, picture by picture |
| A picture pops in late | Fade of 100 ms, place held at its true size from the start |
| The scroll position is lost after Back | It is kept, to the row. Robot test on all lists |
| A list stops dead at its end | Gives by up to 80 px and returns in 250 ms |
| Scrolling starts a tap | No tap after 24 px of movement; the pressed look ends at once |
| A pressed button stays dark after the finger slid off | Returns in 120 ms, does nothing |
| Double tap buys twice or opens two boxes | First tap locks. Robot: two taps 30 ms apart on all buttons |
| Grey button without a reason | A tap says what is missing and leads there (add-on 5.9) |
| Text touches its frame | At least 16 px inside, longest word in three languages. Script |
| Text shrinks to fit, so each button has another size | Shorter words, not smaller letters. Script: one size for each role |
| Icon looks off center | Centered by weight, not by box; checked at true size |
| Lines of 1 px vanish or flicker | 2 px at least. Script on a 720 wide phone |
| Dark bands in soft gradients | Noise of 1 step of 255, or a finer texture format; look at night pages in the dark |
| Blocks in large paintings | Finer ASTC (4x4 or 5x5) for faces and sky, 6x6 elsewhere. Compare at true size |
| Seams between stretched parts of a frame | 2 px of overlap in the atlas, captures at four widths |
| Everything glows | At most one glowing thing on a page (add-on 4.2) |
| Sparks all alike and straight | Three sizes, different lives, slowed by air, colored by the cause |
| An effect ends at once | Smoke or dust stays 300 to 500 ms; lights obey R85 |
| The idle loops of a team move in step | Start each at a random place. Test: four of the same hero |
| Idle starts anew after each blow | Comes back in the phase it left, or through one drawing between |
| Music restarts on each page | It goes on; change over 600 ms; the same track never begins anew |
| A sound is cut off | Fade of 10 ms at least, at each stop |
| Ten equal sounds in one picture | At most 2 of a kind within 50 ms, the rest is dropped |
| Notch or round corner eats a button | Captures with the cut-out shape of five phones drawn over them. Script |
| The system bar flashes at start | Full screen before the first picture |
| Black picture between two scenes | The old one stays until the new one is drawn. Film of each way |
| Raw error, code or English word in another language | Script: no word outside `/strings`. Each error has a sentence and a way on |
| Time shown wrong after a pause | Comes from the server's clock at each return |
| A red sign that never goes | It goes with the visit (add-on 5.5). Robot visits all, counts 0 |
| Letters of two families in one number or price | Script over captures of the shop |
| Test words, build number, debug frame in the shop build | Script refuses the release |

## Where sources disagree, and what we could not find

- **Rows 20 or 50 ms apart:** the guide says 20, the recording 50. R59: keep 50.
- **Skip:** Apple wants all motion to be cancelled; one large game refuses it the first time. Proposed: at most 1.5 s, only for firsts.
- **Rank before the reveal:** one studio removed the early sign, another keeps a glow on the card. Ours comes after the strike, one unit at a time.
- **Menus at 30 or 60:** Unity advises 30, our goal is 60. Proposed: 60 while anything is touched or moves, 30 at rest.
- **Not found in a primary source:** length of a good idle loop, strength of parallax, size and life of damage numbers, rate of tick sounds, length of a first summon, number of draw calls. All such numbers here are guesses.
- **Second hand:** the eight techniques for the freeze come from a written summary of a talk and a fan translation of a column. The limits for sound come from television with speech.
- **Return rates** are for all kinds of games; no free figure for RPGs was found. Gains in percent come from single studios, told by Google.
- **Nothing here was measured on a phone of ours.**
