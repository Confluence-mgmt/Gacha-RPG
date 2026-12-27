# Strength over the years

How heroes, levels and items may grow from the launch on, so that a new hero is worth having and an old one stays worth having (rulings R79, R82 to R84). The campaign gives the dates (`CAMPAIGN.md`), `config/power.json` holds the limits, the check refuses what breaks them, `POWER_DASHBOARD.md` watches the real game.
**[M]** measured with a trial of the balance tool, **[R]** reckoned, **[G]** a guess that the test market has to prove.

**In five lines**
1. The launch ends at Awakened. All heroes are of one class; no one is better by birth.
2. A new hero is *different*: best in one kind of fight, weak in another, never best everywhere.
3. The middle rises by at most 3% a year. Big steps are rare, announced, and lift the heroes one owns.
4. Old heroes are raised free, on a public calendar. Nobody is quietly made weaker.
5. No fight ever needs a hero younger than 12 months. The ten of the launch count as old from the first day.

## 1. The ladder

| Step | When | What is new | How much stronger |
|---|---|---|---|
| 3 to 5 stars | launch | Arts, items, breaks | the start |
| **Awakened** | launch, opens with chapter 2 | True Arts, third passive, **Super Arts**, gauge of 300 | the top of the launch era |
| Level cap opens | with every chapter | see below | about 0.5% damage and 1.1% health a level [R] |
| **Ascended** | about month 12, window 9 to 15 | a new kind of move, the Vow (part 8) | +25 to 35%, once |
| Crests and own weapons (spec 12.3) | year 2 | small choices, not a new class | at most +5% together, part of the free growth |
| Second form of a favourite | year 4 to 5: chapters 33, 34, 37, 38, 39 | the hero as somebody else | inside the budget of that year |
| Next big step | not before month 30 | a rule, never only a number | +25% at most, once |

**The level cap opens with the chapters.** Today an awakened hero may go to 90 at once. A free daily player then has five awakened heroes at 90 **on day 30** [M, economy tool], while the campaign reaches level 80 after ten months: eleven months with nothing to grow and a story that is too easy. So:

| Newest chapter | 5 (launch) | 6 | 7 | 8 | 9 | 10 | 11 | 12 to 13 | 14 to 15 | 16 to 17 | 18 to 20 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Month, about | 0 | 2 | 4 | 6 | 7 | 9 | 11 | 13, 15 | 17, 19 | 20, 22 | 24 to 28 |
| Cap, awakened | 75 | 77 | 78 | 79 | 80 | 81 | 82 | 84 | 86 | 88 | 90 |

The cap is a number in `growth.json` that goes live with the chapter. From the first big update on, an ascended hero may go 5 levels over the cap, in the end to **100, not 120**: 120 alone would bring 53% more health and 22% more damage and eat the whole step [R].

## 2. The budget of a hero

Every hero has **100 points**. One point is about 1% of what a full hero does for a team.

| Column | One point is | Counted from |
|---|---|---|
| Damage | 33% of attack a second, at 3 gauge a second, with the best button and the hero's own lasting bonuses; wide area on every button 8 more | the kit |
| Break | 10 break a second; a shorter bar at arrival 0.45 for each percent | the kit |
| Gauge | 1 a second for all is 12, for oneself 3; 25 for all at the start 4 | the kit |
| Support | 1.5% more damage of the whole team, over the whole fight; half if only one element or kind of damage has it | by hand, second reader |
| Survival | healing, barriers, taking blows, standing up again | by hand, second reader |
| Price or ease | below 0: pays health, needs time or a condition; above 0: works without any thought | by hand, second reader |

**Limits at launch.** Columns only as far as the role needs them; what is not named is 12 at most.

| Role | Sum | High columns |
|---|---|---|
| Fighter | 90 to 105 | damage 90, support 12 |
| Breaker | 90 to 105 | break 35, damage 45, support 22 |
| Generator, supporter | 90 to 105 | gauge 32, support 28, damage 50 |
| Healer, tank | 90 to 105 | survival 55, break 25, damage 30, gauge 15 |
| Debuffer | 90 to 105 | support 32, damage 55 |
| 4 stars, awakened | 75 to 85 | as the role, times 0.8 |

- **Effects:** at most 14 in a kit, 3 on a button. The ten of the launch have 9 to 14, middle 10. One more a year, never more than 20. That is what the game we learn from grew by, and it is what makes kits unreadable.
- **Head room:** no Super Arts above 150,000% of the span of 180,000%, no True Arts above 60,000% of 100,000%, no Arts above 25,000% of 30,000%. The rest belongs to later years.
- **Gauge that never ends is refused:** a generator that adds up (`independent`) stands only on a passive. In the trial one on a True Arts added up with itself until its hero had more than 20 a second [M].
- **No bonus without an end** in the same bucket: two layers at most.

## 3. The ruler

**Four reference heroes**, frozen as they are on launch day: **Kaeda** (damage), **Rusk** (break), **Maren** (support), **Oriel** (keeps alive; the tank is held against her too). Their copy lies in the balance tool and never changes, so strength of year 5 is still measured with the ruler of year 1.

**Eight reference fights** at level 90, no element: usual boss, short, long, waves, a boss without a break bar, one that is only hurt while Broken, hard hits, the wall (blows that a healer alone cannot hold). For each hero the tool swaps out the reference hero of the same role and compares the pace.

**A new hero may ship when**
- usual boss: 95 to 105% of the middle of the role (launch: 75 to 105% of the reference hero, since supporters, tank and debuffer do more in their own team);
- its one best kind of fight: up to 120%, waves up to 125%;
- at least one kind of fight: 90% or less;
- the best team with it is at most 5% quicker than the best team without it;
- break, time Broken, gauge and healing are each at most 5% over the best that exists.

It is released at the strength it shall have in a year. No "strong at first, weaker later".

## 4. Best somewhere, poor somewhere

A kit names **one** `best` and **one** `poor` before it is drawn, from this list: short, long, waves, no break bar, only while Broken, hard hits, wall, no healer, one element, one kind of damage, ailments, arena, raid with four players. Two heroes of one role never have the same `best` within a year. The table of the ten stands in `docs/tickets/first-ten.md`.

A new hero may be best at what nobody does yet. It may not do two things of two old heroes at once: that is how old ones die.

## 5. What fights may ask

- **Every fight is won by a team of heroes who are all 12 months old or older**, at the cap, by hand, 95% of the time. Tested before each chapter with the ruler and with the ten.
- No enemy resists one element or kind of damage by more than 50%, none is safe from all but one.
- Harder means a new question (N1 to N5 of the campaign), not a bigger number. Health of new bosses grows only with the **free** growth: cap and items. Not with new heroes, not with bought things.
- After a big step the old difficulties stay as they are. The new ones get a name of their own and are not needed for the story.
- **The table of the spec is far too low from the awakened on.** It says a team does 13,700 damage a second at level 90. The kits of today do about 56,000 in the trial, the ten as first written did 118,000, the ten as they stand now about 106,000 [M]. Every boss above level 70 would fall in seconds. T-147 measures the rows anew before chapter 4 and later get their numbers.

## 6. Levels and items over three years

| | Launch | Year 1 | Year 2 | Year 3 |
|---|---|---|---|---|
| Cap awakened | 75 | 82 | 90 | 90 |
| Cap ascended | | 87 | 95 | 100 |
| Breaks | 5 | 5 | 5, ascended 6 | 5, ascended 7 |
| Items | 5 stars, level 10, 10 breaks | same; new *kinds* of items, not stronger ones | own weapon for one hero a month, 3% | crests, 2% |
| Free growth of a whole team, damage / health | | +4% / +8% | +5% / +9%, and the step | about +3% / +5% |
| Middle of new heroes, a year | 100 | 103 | 106, and the step | 109 |

**Work per hero stays the same.** In the game we learn from players left over the cost of growing one more hero sooner than over strength. A new hero is awakened and at the cap within 10 days of a free daily player [G], in year 3 as in year 1. When a step is added, the step below gets cheaper by half.

## 7. How it earns money

**What is sold, in this order**
1. **Being first, and for sure.** The limited banner has one new hero: 1.0%, rising from summon 80 on, sure at 90; on average 57 summons, about what a free player saves in five weeks. After 182 days the hero is in the standard banner too. Same class as all others.
2. **Liking.** Looks, victory scenes, the hero's own story, the figure on the home screen.
3. **Comfort.** Monthly Card, places in the box, a pass for each eight-week world.
4. **Width.** More heroes means more fights in which one has the best of them. That is why part 4 matters for money.

**What is never sold:** a level, tier, Vow or rule that a free player cannot reach; a fix for a hero that was made weak; the only answer to a boss.

**Why this earns:** each hero gives a reason of its own, not only the newest; old heroes that are raised bring their banners back; nobody has to fear that a purchase is dead in three months. No public study proves that slow growth earns more or less than fast growth [G]: the dashboard shows it for us. Warning light: if new heroes bring over 70% of the income, we live from power.

**Growth in a straight line** therefore comes from more worlds, more heroes and more players, not from bigger numbers: two banners, one free hero and one world every eight weeks, every year.

**Still open:** the limited banner cannot open with these ten alone. 93% of its summons are 4-star heroes, and none exists. It needs at least four, better six, before the worldwide launch.

## 8. Ascended: the Vow (one page, not built now)

Every hero carries a piece of Infinity. Until now they only use what leaks out of it. An ascended hero *says aloud what the power is for*, and the piece answers. The war is about belief; the move is the belief. **The move is called a Vow.**

**Charge.** Not the gauge: a **shard** beside it, one for the whole team. It fills by 1 a second, by 2 for each Arts, 5 for True Arts, 8 for Super Arts, 10 when a boss breaks. Full at 100: about 60 to 70 s in a usual fight [R]. Whoever is ascended may use it; then it is empty for all. So a team has one or two Vows in a fight, and *who* speaks is the choice.

**Two kinds.** A hero has one of them.
- **Own Vow:** one blow or deed of the hero, up to 300,000%, or a rescue. No lasting bonus. Costs all of the hero's own gauge.
- **World Vow:** for 20 seconds another rule holds for **both sides**. Each one has a price:

| Vow | For 20 s | The price |
|---|---|---|
| Open Gates | all heroes get 3 gauge a second | the boss charges 30% quicker |
| No Mercy | everybody does 30% more damage, enemies too | nobody is healed |
| The Long Wall | the team takes 40% less damage | and does 25% less |
| Broken Crown | twice the break, 5 s longer Broken | 20% less damage while the boss stands |
| Borrowed Hours | items and skills come twice as quickly | each use costs 3% health |
| Blood for All | nobody of the team can fall | everybody loses 3% health a second and stops healing after it for 10 s |
| One Faith | allies of the speaker's element do 45% more | all others 20% less |
| Silence | no ailment lands on anybody | all bonuses of both sides end |

**Rules.** One World Vow at a time, a new one ends the old one. It ends when its speaker falls. Its last 5 seconds are shown. In the arena each side has its own shard. In a raid of four one player speaks at a time.

**How it looks.** The world loses its color for a moment; only the hero keeps it. Three words of the hero's vow stand in white with a violet edge, the light of the pieces. Then the ground, the sky and the frame of the screen carry the color of the rule until it ends: one always sees which rule holds. At most 1.6 s, can be skipped, in co-op no pause.

**How strong.** The whole step 25 to 35% [R]: 10% more stats and five more levels make 8% more damage and 15% more health, the Vow 12 to 20% of a team's work.

**Who and when.** It opens when **both** hold: half of the players who are active and older than 90 days own four fully awakened heroes (at the cap, 5 breaks, three 5-star items), and 70% own one hero of the first group. Never before month 9, at month 15 also without it. Announced 60 days ahead *together with the way of the old heroes*. First group: four launch heroes, two by vote, two by least use; **one of them free for everybody**. Then two old ones a month, before any new one. For half a year no hero is released already ascended.

**What has to stay free today:** a place for a fourth button in the fight and a fourth line on the page of a hero; the tier, its saved value and its step, closed; room in the state of the fight for one charge of a team and one rule that holds; new stats and actions are added at the end of their lists, so old replays stay valid. Two of the eight need more than words: "nobody can fall" and "bonuses end". The others are made of effects that exist after T-133.

## 9. Raising the old ones

- **For each new hero one old hero is raised**, from month 4 on. A hero at most once in 12 months. By month 16 every one of the ten has been raised or can ascend.
- A raise goes **up to the line of the year, never over it**. A hero who is there already gets ease instead: less waiting, a clearer text, a second kind of fight at 100%.
- Who: half by use (least used, among those who own them), half by the story (the hero of the next chapter).
- The calendar shows 60 days, in the game and on the web page. Free for all who own the hero, at the same hour everywhere.
- In the game we learn from 40 of 45 launch heroes had to be saved years later, in a hurry. Here it is a part of the rhythm.

## 10. When something is much too strong

| What the page shows | What is done | Who |
|---|---|---|
| yellow | nothing but look again next month | whoever keeps the page |
| red once | raise the others of the role, or a new fight that asks for something else | balance decides, a second reader signs |
| red two months in a row, or a bug | lower it, at most by 10% a time, with 14 days of notice | the person decides |
| a bug that breaks fights or the arena | switch the one ability off the same day (switches exist), say so openly | whoever is on duty, the person is told |

**Lowered means paid back:** every material spent on the hero comes back, and one token to exchange the hero for another. Never different strength for different groups of players as a test.

## 11. The first 24 months

Month 0 is the worldwide launch with chapters 1 to 5; before it the test market with 1 to 3, in which the budget, the pace table and the dashboard are proven. "New" is a hero of a limited banner, "free" one of an event. Names after the campaign; empty places are free for whoever is drawn by then.

| Month | Chapter, cap | Banners and heroes | Strength |
|---|---|---|---|
| 0 | 1 to 5, 75 | Kaeda, then Veska | page of strength live from the first day; nothing changes for 60 days but bugs |
| 1 | | Maren; first free hero | |
| 2 | 6, 77 | new: the woman with the burning disc; rerun | first monthly look |
| 3 | | free hero | calendar of raises opens |
| 4 | 7, 78 | new; Garrick in the story | **raise 1:** the least used of the ten |
| 5 | | free hero; rerun Kaeda | raise 2 |
| 6 | 8, 79 | new; Kaeda in the story | Kaeda joins the standard banner, then Veska and Maren |
| 7 | 9, 80 | new; free hero | raise 3. First half-year look at the 3% |
| 9 | 10, 81 | new: the dark sword saint | raise 4, 5. **Gate of Ascended is read each month** |
| 10 | | free hero | Ascended is announced: 60 days, four names, the vote |
| 11 | 11, 82 | Halden and Kaeda in the story | raise 6; awakening gets cheaper by half |
| **12** | between 11 and 12 | **Ascended opens with four launch heroes, one free** | the one big step |
| 13 | 12, 84 | new; Veska in the story | two more old heroes ascend |
| 14 | | free hero | two more; first look at the step: is it 25 to 35%? |
| 15 | 13, 84 | new | all ten can ascend by month 16 |
| 17 | 14, 86 | new: the twins | raise; new fights for ascended teams, not needed for the story |
| 18 | | free hero | first new hero released already ascended |
| 19 | 15, 86 | Pell in the story | raise; heroes of year 1 follow, two a month |
| 20, 22 | 16, 17, 88 | Oriel and Halden in the story; new | own weapons begin, one a month |
| 24 | 18, 90 | new | two-year look: middle at most +6% without the step, 12-month-old teams win everything |

From here on the rhythm of eight weeks goes on: week 1 to 2 world and banner, 3 to 4 raid boss and second banner, 5 to 6 free hero, 7 to 8 rerun and a raise.

## 12. What this rests on

Study of the game we learn from and of nine others, 27 December, outside the repo. The firm facts: its launch heroes fell behind at each of three steps; the loudest anger came when the old ones could not take the step; the first hero of the second era is still among the best, because of gauge, not damage; measured growth inside eras elsewhere is 2 to 6% a year. Weak facts: how much creep costs in money (nobody publishes it), and every number marked [G].
**The trial:** reference team of the ten at 90 with full items, 96 fights for each line, one test player that presses well. The effects of T-129 to T-133 were stood in for by the test program. Trust the order and rough size, not single points.
