# The first ten units

Our kits for launch (rulings R69 to R73). Each does what a proven kit of its archetype does; names, wording, look and story are ours. Numbers are **start values**: `tools/balance` has the last word. **[ok]** works in the config today, **[T-1xx]** needs that ticket. This file wins over the lines of these ten in section 21 of the spec.

| Unit | Archetype | Element, type, tier | Figure |
|---|---|---|---|
| u01 Kaeda Voss, woman | Fighter who ignites | Fire, physical, Ascended | picked (2b): red curls, great sword breaking out of a clay shell |
| u02 Maren Sol, woman | Arts generator | Water, magic, Ascended | liked candidate: purple hooded cape, lantern staff |
| u03 Veska Morrow, woman | Health spender | **Dark**, physical, Ascended | A: black hair, black and crimson coat, great sword |
| u04 Bram Aldergrave, man | Breaker | Earth, physical, Ascended | new |
| u05 Oriel Dawnmere, woman | Healer who cleanses | Light, magic, Ascended | C: gentle blonde, staff with a winged crystal of light |
| u07 Dorrin Ashe, man | Tank | **Earth**, physical, 5★ | B: giant northern warrior in green armour, one massive shield, bare fist, no weapon |
| u08 Pell Quickwick, man | Debuffer (resistance down) | Fire, magic, 5★ | new |
| u10 Garrick Tolm, man | Wound stacker, critical | Water, physical, 5★ | new |
| u14 Halden Rook, man | Cooldown supporter | Light, magic, 5★ | new |
| u15 Sable Wick, woman | Witch, wide area | Dark, magic, 5★ | D: hat, scythe and lantern |

Starters: u07, u08, u10. The burning disc woman becomes u06, number eleven.

## u01 Kaeda Voss: fighter who ignites

| | Ours, start values |
|---|---|
| Skill | 2,700%, break 700, 12 s, box. `resistance_down` fire 20%, 8 s [ok] |
| Arts | 25,000%, break 1,200. 10 gauge to fire allies, `atk_up` and `def_up` 10%, 25 s [ok]. Second stage [T-131] |
| True Arts | First use lights her for 180 s and does no damage. While lit: 70,000%, break 2,000, `physical_damage_up` 35% for the team, 30 s [T-131] |
| Super Arts | 180,000% (our ceiling), break 2,200, `ignore_def` 100%, `damage_up` 30%, 45 s [ok] |
| Passive 1 | `element_damage_up` fire 10% [ok] (a killer against an element is not allowed here) |
| Passive 2 | Ignited: `atk_up` 25%, 1 gauge a second for herself [T-131] |
| Passive 3 | Second stage: `arts_damage_up` 50% [T-131] |
| Slots | Physical 5, physical 3 to 5, **support** 2 to 5 (she has no magic damage) |

**Plays like:** first True Arts breaks the clay shell, then Arts makes the blade burn white, then everything goes into the Broken boss.

**Config today:** all skills change; `u01_ember`, `u01_crack`, `u01_split`, `u01_blaze`, `u01_edge`, `u01_focus`, `u01_finale` go. Stats and basic attack stay.

**Artist line:** Fast, proud attacker. Lean athletic woman, forward lunge, red curls, white coat with gold and red, a great sword as long as she is, caked in cracking clay with fire in the cracks.

## u02 Maren Sol: Arts generator

| | Ours, start values |
|---|---|
| Skill | 2,300% water magic, break 600, 12 s. 25 gauge for herself [ok] |
| Arts | 20,000%, break 1,300. Items 20% faster, 20 s [T-132] |
| True Arts | 45,000%, break 2,600. 3 a second (A), `critical_up` 50%, 20 s [ok] |
| Super Arts | 130,000%, break 1,800. `atk_up` 25% for 40 s [ok]; surely critical inside this action [T-133] |
| Passive 1 | 25 gauge for the whole team at the start [ok]: a passive `gauge_gift` pays once at the start |
| Passive 2 | Team takes 15% less for the first 45 s [ok]: a passive with `durationMs` |
| Passive 3 | Team does 10% more damage to enemies at half health or less [T-129] |
| Ours | Constant 1 a second (A) [ok] |
| Slots | As today: magic, support, defense |

**Plays like:** the team starts with a quarter of its gauge; from then on everybody's Arts come round faster.

**Config today:** 2.1 a second for ever becomes 1.0 for ever and 3.0 in True Arts. Damage lower than the reference game on purpose: a generator that also hits hardest leaves no reason for u01.

**Artist line:** Calm guide. Slender hooded woman, purple cape floating as if under water, tall staff whose lantern holds a **cold blue-white** water light, open hand feeding streams of light to the others.

**Watch:** u15 also has a lantern. Hers hangs large at the top of the staff, u15's small from the scythe. If a judge confuses the two at figure size, u02's becomes a glass sphere of water.

## u03 Veska Morrow: health spender

| | Ours, start values |
|---|---|
| Skill | 3,500% (our ceiling) dark **physical**, break 700, 13 s. Physical resistance -10%, 10 s [T-128] |
| Arts | 22,000%, break 1,300. Costs 25% [T-128]. Dark -20%, 20 s [ok] |
| True Arts | 50,000%, break 2,000. 2 a second (`independent`), `atk_up` 30%, 100 s [ok] |
| Super Arts | 180,000%, break 2,500. Team 25 [ok]; own up to 75 by missing health, drain 2% a second for 25 s [T-133] |
| Passive 1 | `status_resistance_up` blind 100% [ok] |
| Passive 2 | Ignores 50% without ailment [T-129]. Up to +60% by missing health [T-133] |
| Passive 3 | Once: fallen allies stand up with 30%, team gets 50 [T-130] |
| Slots | Support 5, physical 3 to 5, physical 2 to 5 |

**Plays like:** the player keeps her low on purpose, holds the healer back and wins big or loses her.

**Rule for safety:** paying never takes the last point of health (the sim does that already). Healing her must not feel like a mistake: the strongest bonus stops at 30% health.

**Artist line:** Dangerous duelist. Tall woman, black hair, black and crimson coat, low stance, great sword wider than her chest, **no flame**: dark steel whose edge drinks thin red light from her own arm.

## u04 Bram Aldergrave: breaker

| | Ours, start values |
|---|---|
| Skill | 2,500% earth, break 1,800, 12 s. 20 gauge for himself [ok]; 100 when the boss is Broken [T-129] |
| Arts | 21,000%, break 3,000. `atk_up` 25% [ok], items 15% faster [T-132], 20 s |
| True Arts | 50,000%, break 4,000. Break taken +20%, physical resistance -15%, 30 s [T-128], stacks twice [T-133] |
| Super Arts | 130,000%, break 6,000 (a span for this is missing, T-128). `critical_up` 50% [ok], +40% against Broken [T-129], 20 s |
| Passive 1 | Above 80% health: immune to Freeze and Paralysis [T-129] |
| Passive 2 | Giant Boss arrives with 30% less Break bar, once; raid boss 15% [T-128] |
| Passive 3 | `break_damage_up` 30%, fixed [T-128] |
| Slots | As today: physical, defense, support |

**Plays like:** the boss arrives with a shorter bar, he empties it before the big attack, then refills his own gauge from the Broken boss.

**Config today:** all skills change. Paralysis (`u04_stagger`) goes; the break stops the big attack instead. He is in the reference party, so the boss fights must be tuned again.

**Artist line:** Wall-breaker. Broad beast man, lean waist, clean-shaven, wild mane, bronze and rust-red, no shield; swings a two-handed **maul with a head wider than his chest**, high over his shoulder, ground cracking under him. (The colossal mace that the tank gave up can live on here.)

**Tell from u07:** both are big earth men. u04 leans forward, has the maul and no shield, bronze; u07 stands, has the shield and no weapon, green.

## u05 Oriel Dawnmere: healer who cleanses

| | Ours, start values |
|---|---|
| Skill | No damage, 12 s. Heals 5% and cleanses [ok] |
| Arts | Heals 30%, cleanses [ok] |
| True Arts | 30,000%, break 2,500. Heals 45% [ok], then 2% a second for 20 s (the sim can; see T-128) |
| Super Arts | Ours: 100,000%, break 2,000, heals 50%, barrier 25% for 15 s [ok] |
| Passive 1 | Magic resistance up 10% [T-128] |
| Passive 2 | `magic_damage_up` 10% [ok]. The sim has no max health up; not needed |
| Passive 3 | Ours, as today: 1.4 gauge a second for healthy allies (`no_ailment`) [ok] |
| Slots | Heal 5, defense 3 to 5, support 2 to 5 |

**Plays like:** one Arts repairs a bad moment; after it the team is clean and her gauge flow runs again.

**Config today:** smallest change of all. Skill 15% to 5%, Arts 20% to 30% with cleanse, True Arts 35% to 45% plus healing each second. Works without new code except passive 1.

**Artist line:** Gentle protector. Soft upright pose, blonde hair, white and gold robe, staff taller than she is with a **winged crystal of light** as large as her upper body, warm light falling from it.

## u07 Dorrin Ashe: tank

| | Ours, start values |
|---|---|
| Basic | **Fist**: one heavy punch every 3 s at 150%, so equal damage in fewer blows |
| Skill | **Shield charge**: 1,800%, break 1,800, 12 s. Break taken +10%, 7 s, and `taunt` 5 s [T-128]. The taunt is ours |
| Arts | **Plants the shield**: 15,000%, break 3,000. 15 s: `cover` for all [ok], own barrier 60% of his health [ok], team `break_damage_up` 15% [T-128] |
| True Arts | **The great punch**, no state: 40,000%, break 4,000 (top of our span), cleanses himself, 30 s cover, barrier 150% [ok] |
| Passive 1 | Once a fight: an ally who falls stands up with 50% health [T-130] |
| Passive 2 | `critical_resistance_up` 40% [ok] |
| Passive 3 | Always: `mitigation` 15% [ok], 1 gauge a hit, once per action [T-130] |
| Slots | Defense 5, physical 3 to 5, defense 2 to 5 |

**Stats:** health **8,200** (the 8% that section 7.4 allows above 7,600), defense 3,100, attack 2,020. The bar over his head should show the barrier as a thick second bar.

**Artist line:** A living wall. The largest body of all, twice as wide as u01, huge bare arms, green armour with fur, long hair and full braided beard; one shield **taller and wider than he is**, held in one hand; the other hand is a bare fist, drawn back to punch. No weapon.

## u08 Pell Quickwick: debuffer

| | Ours, start values |
|---|---|
| Skill | 1,800% fire magic, break 700, 10 s. Burn, 60% chance [ok] (ours, keeps the old idea of u08) |
| Arts | 15,000%, break 1,700. Paralysis 70% for 3 s [ok] |
| True Arts | **No state**: 45,000%, break 2,800; fire -15% [ok] and magic -15% [T-128], 25 s, stacks twice [T-133]. Fire allies 1.5 a second for 20 s (`fire`) [ok] |
| Passive 1 | `magic_damage_up` 10%, 1 a second for himself (`independent`) [ok] |
| Passive 2 | left out |
| Passive 3 | Seal resistance up 30% [ok] |
| Slots | Support 5, magic 3 to 5, support 2 to 5 |

**Plays like:** first him, then the big hitters, inside his 25 seconds.

**Limit:** stacking without an end breaks the damage bucket. Two layers at most.

**Artist line:** Cunning hex-master. Lean muscular man, bare chest with glowing ember tattoos, half-open dark red coat, grin; a **chain of burning iron seals** each as big as a plate whirling round him.

## u10 Garrick Tolm: wound stacker

| | Ours, start values |
|---|---|
| Skill | 2,000% water, break 600, 12 s. 15 gauge for himself [ok], another 15 on a critical [T-129] |
| Arts | 20,000%, break 1,200. `bleed` level 1 [ok]: R37 already adds the levels up |
| True Arts | 60,000%, break 2,700. 25 gauge, `critical_up` 50%, 20 s [ok] |
| Passive 1 | `critical_damage_up` 20% [ok] |
| Passive 2 | +30% damage to a target with 2 or more wounds [T-129] |
| Passive 3 | Against 3 wounds: heals 1% of the damage he does, at most 5% of his health per action [T-133] |
| Slots | Physical 5, physical 3 to 5, support 2 to 5 |

**Plays like:** three Arts first (wounds), then only True Arts. Auto needs a rule for that: until T-129 also gives auto the condition, he plays True Arts all the time.

**Artist line:** Predator of the ice sea. Wiry strong man, wild teal hair, scars, torn fur and leather, crouched; a **harpoon-glaive longer than his body** with hooked blades and a chain.

## u14 Halden Rook: cooldown supporter

| | Ours, start values |
|---|---|
| Skill | 1,800%, break 600, 12 s. 15 gauge for himself; team 1.5 a second, `skill`, 8 s [ok] |
| Arts | 20,000%, break 1,000. Magic resistance of the target -15%, 25 s [T-128] |
| True Arts | 45,000%, break 2,000. Items 35% faster [T-132]; `damage_up` 25%, only light [ok], 30 s |
| Super Arts | **Not built**: u14 is 5★. Kept for a later ascension |
| Passive 1 | Once a fight, all three of his items are ready again when he uses True Arts the first time [T-132]. No new gesture |
| Passive 2 | `healing_up` 20% [T-128] |
| Passive 3 | 25 gauge for himself at the start [ok] |
| Slots | Support 5, heal 3 to 5, magic 2 to 5 |

**Plays like:** protection and healing items run nearly without a gap.

**Risk:** faster items multiply with everything. The balance tool must play him with the best items of each kind.

**Artist line:** Commander of the moment. Tall broad-shouldered man, silver-blond long hair, open white and night-blue coat, one arm raised; a **sundial ring wider than his shoulders** turns behind him, a long pointer-spear in his hand.

## u15 Sable Wick: witch

| | Ours, start values |
|---|---|
| Skill | 2,800% **dark**, area `all`, break 600, 13 s. 15 gauge for herself [ok] |
| Arts | 20,000%, `all`, break 1,200. Items 10% faster [T-132]; first use 30 gauge for the team [T-129] |
| True Arts | 50,000%, `all`, break 2,000. Dark -20%, 2.5 a second (`hp50`), 25 s; Freeze 100% for 3 s [ok] |
| Super Arts | **Not built**: 5★. Its freeze moved into True Arts |
| Passive 1 | Humans: Poison, Burn, Seal, Curse, Blind, Disease 50% each [ok] |
| Passive 2 | Magic resistance up 10% [T-128] |
| Passive 3 | +20% damage to enemies under 30% health [T-129] |
| Ours | Constant 0.8 a second (`hp50`) [ok] |
| Slots | Magic 5, defense 3 to 5, magic 2 to 5 |

**Plays like:** clears waves with one gesture and, as long as nobody is hurt, feeds the team.

**Watch:** Freeze stops the big attack. The boss rule R40 limits it to every second or third time. "Area all" is ours, no source gives hers.

**Artist line:** Sweet and sinister. Curvy silhouette, huge crooked hat, black and violet dress fully closed, sitting on or leaning into a **scythe with a blade wider than she is tall**; one small lantern hangs from it, pale green light.
