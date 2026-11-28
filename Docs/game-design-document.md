# [Working Title] — Game Design Document

## 1. High-Concept

A creature-raising life sim where you never directly control your creature in combat. You are its coach, parent, and trainer — you decide its diet, training regimen, and living conditions, and during fights you call out commands from the sidelines. Whether the creature actually listens depends entirely on how well you've raised it. Creatures age, grow old, and eventually die, leaving behind an egg that inherits some of their strength — so the long-term game is generational: raise, bond, fight, lose, and try to do a little better with the next one. Between expeditions, you build and grow a base using materials and captured creatures gathered from the field, Palworld-style, with creatures assigned to labor based on their own stats and aptitudes.

**Genre:** Monster-raising sim / indirect-control action RPG / base-building & farming hybrid
**Platform/Engine:** Unity (PC-first; controller support desirable given real-time battle camera)
**Perspective:** 2D, top-down (both base/farm and battle arenas) — combat is watched/directed in real time, not piloted

## 2. Reference Games & What We're Borrowing

| Reference | What we take from it | What we explicitly do NOT copy |
|---|---|---|
| **Digimon World 1** | The core combat philosophy: you shout commands (attack, guard, use move X, retreat) but the creature's own AI decides whether/how to obey, based on trained stats (discipline, closeness/loyalty, intelligence). You are a coach, not a puppeteer. | Its punishing/opaque hidden stats and lack of feedback — we want the obedience system to be legible to the player, not a black box. |
| **Stardew Valley** | The farming loop: plant/grow/harvest crops, use them to feed and buff creatures, cozy day-to-day rhythm, tool/building upgrades over time. | Marriage/townsfolk social sim, dedicated farming minigame depth — farming here is a support system for the creature loop, not the main pillar. |
| **Palworld** | Base-building using captured creatures as labor: each creature has *work suitability* (e.g., Watering, Kindling, Handiwork, Mining) and a level/skill rating that determines how well and how fast it performs a job. Creatures are assigned to base stations matching their suitability. | Full survival-crafting complexity, weapons/gunplay, multiplayer base raiding — out of scope for v1. |
| **RimWorld** | Base management framing: base defense/upkeep needs, resource stockpiles, prioritizing what gets built next, colonists (here: creatures) having moods/needs that affect productivity. | Full colony-sim depth (individual creature "mental breaks," complex trade/diplomacy systems) — we take the *shape* of the systems, not their full simulation depth. |
| **Pokémon** | Skills modelled on Pokémon moves (attack power, elemental type, a limited set of known skills, learning new ones over a creature's life), elemental type effectiveness, catching wild creatures in the field, exploring progressively harder zones. | Player-controlled turn-based battles where the player picks the move directly — the opposite of our combat pillar. Here the player issues a *command* and the creature picks the skill (§6). |

## 3. Core Pillars

1. **Coach, not controller.** In battle, the player's agency is expressed through preparation (training, diet, care) and in-the-moment commands — never direct control of the creature's body.
2. **Mortality creates meaning.** Creatures are not permanent assets. Their eventual death (of old age) is expected and designed-for, turning each creature's life into a bounded story arc with stakes.
3. **Legible generational progress.** Each new creature starts from zero stats but carries forward an inherited edge from the previous generation and the player's own growth — progress is real but never trivializes the raising process.
4. **The base is downstream of the field.** Everything you build and grow at home is fueled by what you and your creatures bring back from expeditions — the farm/base loop and the exploration/battle loop constantly feed each other.

## 4. Core Game Loop

**Macro loop (one "generation"):**
1. An egg hatches (session start, or after a previous creature's death).
2. Player raises the baby creature at the base: feeding, training, bathing, playing, resting, medical care. Stats (physical + behavioral) rise or fall based on choices and consistency.
3. Once minimally viable, player takes the creature out into the world to fight wild creatures / hazards, pushing incrementally further into new zones.
4. During fights, player issues commands; obedience is probabilistic, driven by the creature's trained stats.
5. Loot (materials, capturable creatures, recipes) is brought back to expand/upgrade the base and farm.
6. Base creatures (captured or off-duty) perform labor (farming, crafting support, resource processing) based on their own work suitability.
7. Time passes in in-game days; the active creature ages. Eventually it dies of old age and leaves an egg.
8. Egg's starting potential is influenced by: how well the parent was raised (bond/care history), the parent's achieved strength, and the player character's own level. Return to step 1.

**Micro loop (daily, at base):** wake creature → feed/groom/train (limited action points or time-of-day slots) → optionally head out for an expedition → return → assign base creatures to jobs → tend farm → sleep → advance day.

## 5. The Creature System

### 5.1 Lifecycle
- **Egg → Hatch → Juvenile → Adult → Elder → Death → Egg (next generation).**
- Lifespan is measured in in-game days and is a soft-known, visible countdown (or at least a fuzzy indicator like "getting gray around the muzzle") so death is anticipated, not a jump-scare.
- Death is not a fail state — it's the intended climax of a generation's arc. On death, the creature leaves an egg at the base.
- Each life-stage transition (Juvenile → Adult → Elder) is also an **Evolution** — see §5.2.

### 5.2 Evolution (Digimon World 1 reference)

At each life-stage transition, the creature doesn't just level up — it **evolves into a different creature form**, and which form it becomes is determined by its accumulated stats and training history at that transition point (e.g., a creature trained heavily on Attack drills with high Discipline might evolve down a different branch than one raised on Defense drills with high Loyalty).

- **Deliberately obscure at first:** a new player should have no visible indication of which form their creature is heading toward, or why a given evolution happened after the fact. There is no "you needed 30 more Attack" message — the branching logic is real and consistent, but not explained.
- **Evolution Chart menu:** the player has access to a menu showing known evolution branches for the species they've encountered. Early on, this chart is mostly blank/silhouetted — showing that branches exist without revealing their requirements or outcomes.
- **Fills in with player level, not creature level:** as the *player character's* own level rises (representing growing expertise/knowledge as a trainer, not any single creature's stats), previously-unlocked entries in the Evolution Chart become more informative — first revealing that a given form exists, later hinting at the general stat profile that leads to it, eventually showing full requirements once mastered. This gives long-term players a genuine information advantage across generations even though each creature's own stats reset (ties into §5.6/Generational Inheritance and §9 Player Progression).
- Discovering an evolution the hard way (living it, not reading about it) should also mark that entry as "known" in the chart, rewarding experimentation independent of player level.
- Net feel: the *first* generation or two should feel like the player is genuinely guessing and surprised by what they get; by mid-late game, a veteran player should be able to intentionally aim for a specific evolution by reading their own partially-filled chart and choosing training/diet accordingly.

### 5.3 Stat Categories
- **Physical/Combat stats:** HP, Stamina, Attack, Defense, Speed, elemental affinity. Raised through training and battle experience.
- **Known skills and commands:** each creature has a set of learned skills (specific attacks, §6.1) and a set of learned commands it understands (§6.3). Both grow over its life (§6.5) and reset with each new generation.
- **Behavioral/Bond stats** (the "coach" layer): Obedience, Discipline, Intelligence, Loyalty/Closeness, Stress/Contentment. Raised through non-combat care: feeding correctly, praise/correction after commands, play, grooming, sufficient rest.
- Behavioral stats are the direct multiplier on **command compliance chance** in battle (see §6.7).
- **Intelligence** has two extra jobs beyond compliance: it gates which commands the creature can learn (§6.5), and it decides how well the creature turns a command into the right skill (§6.4).

### 5.4 Care Activities (outside battle)
Feed, bathe, play, train (drills that raise specific combat stats and, through the habit of being drilled, a little Discipline — though they cost Stress if overdone; also command drills that teach a new command once the creature's Intelligence allows it, §6.5, and skill practice that raises Mastery of one skill and a little Obedience, §6.5), put to bed (recovery + prevents burnout), nurse (heals injury/illness, restores Loyalty if creature was hurt in battle), discipline/praise (post-battle feedback loop that shapes Obedience for next time).

Overtraining or neglect has consequences: pushing Training too hard without rest/play raises Stress and can tank Obedience/Loyalty even as physical stats rise — the game should force real tradeoffs, not let players max everything by grinding one activity.

### 5.5 Nutrition System (Food = 3 effects, not just a buff)

Unlike most creature-raisers where food is a disposable temporary buff, every food item here does **three things at once**:

1. **Temporary buff** — a short-duration effect as in most games (e.g., +Attack for the next fight, +Discipline gain for the next training session).
2. **Fullness** — every food fills up a Fullness meter. A creature **cannot eat** once full; overfeeding is not possible, which forces the player to plan meals around what they actually need rather than force-feeding buffs back-to-back. Fullness depletes over the day/with activity, gating how many feedings (and therefore buffs/micronutrients) a creature can receive per day.
3. **Micronutrients** — each food also contributes specific micronutrients (protein, fiber, iron, etc.), which accumulate in the creature's body as a slower-moving secondary resource, separate from and longer-lasting than Fullness or the temporary buff.

**Training ↔ Macronutrient link (Digimon World gym reference):** each trainable stat (Attack, Defense, Speed, etc.) is tied to a specific macronutrient (e.g., Attack training keys off Protein, Stamina/HP off Carbs, Defense off Fat). When a creature trains a given stat, the session **consumes stored micronutrient reserves of the matching macro** — the more of that macro currently banked, the greater the stat gain from that training session. Training with an empty or low reserve of the relevant macro still works, but yields a much weaker stat increase.

This creates a planning loop layered on top of care: the player must feed specific foods *ahead of* a training session to bank the right macro, rather than feeding reactively — turning meal planning into part of the training regimen itself, and giving the farm's crop variety (§8) a direct mechanical reason to matter (different crops/foods supply different macros and micros).

### 5.6 Day/Night Cycle & Fatigue

Time of day is a visible, ambient system layered on top of the in-game day counter (§5.1's aging clock runs in whole days; day/night is the intra-day rhythm):

- **Fatigue meter:** creatures accumulate Fatigue from exertion (training, battling, being out in the world) and shed it at rest and in sleep. High Fatigue slows training gains and lowers the creature's maximum Stamina in battle (§6.2). It no longer makes the creature collapse asleep on its own.
- **Sleepiness meter (separate from Fatigue):** every waking hour adds Sleepiness, whatever the creature is doing; only sleep takes it away. From 70 the creature is **Sleepy**: −25% Attack, Defense and Stamina in battle, until it gets some sleep. It never drops off by itself — the player has to put it to bed.
- **Beds:** there's one in the yard, and the odd one turns up out in the world. Using a bed opens a menu that shows only what makes sense right now:
  - *Sleep until morning* (a Sleepy creature, from bedtime at 19:00 until 02:00): sleeps until 05:00.
  - *Sleep until refreshed* (Sleepiness 50+): sleeps until Sleepiness is gone, whatever the hour.
  - *Nap* (always): two hours, taking off two hours' worth of Sleepiness.
  - *Cancel* (always).
- **Waking well:** sleeping it all off leaves the creature **Refreshed** for 4 hours (+5% max Stamina, Stamina regen, HP regen and training). A night's sleep that clears every bit of Sleepiness by dawn makes it an **Early Riser** for 4 hours (+10% training; +20% Stamina, HP and Fatigue regen; +10% max HP and Stamina). A proper sleep (not a nap) also mends an injury (§7).
- Skipping sleep (e.g., pushing on through the night) is a valid but costly choice: a Sleepy creature fights well below its best, rather than being blocked.
- Sleep takes off 12.5 Sleepiness an hour (a full night clears a hard day with room to spare).
- **Care conditions.** All four care meters are shown full = good: **Fullness**, **Energy** (Fatigue turned round), **Rest** (Sleepiness turned round) and **Calm** (Stress turned round). Each one gives a debuff below 20%, a tier 1 buff from 70% and a tier 2 buff from 90%. Each tier is worth 5 points on two stats in battle (the debuff is −5, tier 2 is +10):

  | Meter | Debuff | Tier 1 | Tier 2 | Stats |
  |---|---|---|---|---|
  | Fullness | Hungry | Well-fed | Hearty | Attack, MaxHP |
  | Energy | Worn Out | Energetic | Tireless | Stamina, Speed |
  | Rest | Drowsy | Rested | Fully Rested | Defense, Stamina |
  | Calm | Stressed | Calm | Serene | Obedience, Discipline |

  Keeping a creature fed, rested and calm is a steady edge; neglect shows up as a steady handicap. These come on top of the Sleepy status above.
- **Fuelled training:** a drill whose nutrient is banked in full shows green, since it will give its full gain.
- **World is affected by day/night, not just the creature:** wild creature spawns/behavior and resource node availability in expedition zones (§7) shift between day and night — some enemies or materials are day-only or night-only, and night encounters should generally be more dangerous, adding a real cost to expeditions that run into the night on top of the Fatigue cost.

### 5.7 Generational Inheritance
- Each new creature's stats reset to a baseline plus only a partial share of what its parent built (see below) — never a full carryover, which avoids infinite power creep and keeps raising meaningful every generation.
- What *does* carry forward, scaled by how well the previous creature was raised (its end-of-life bond stats + achievements) and the player character's own level:
  - A modifier to the new creature's stat *growth rate* or starting potential ("talent" band).
  - A body that takes after the parent's: each combat stat starts at the hatchling base plus a share of what the parent built above that base (25% at talent 1, scaled by talent). A parent that trained Attack hard hatches a harder-hitting child, rather than a uniformly stronger one. Bond stats and mastery are not inherited.
  - Inheritance is strictly **one-parent/one-line** — no breeding or lineage-mixing between two creatures. Each generation is the direct successor of the single previous creature, keeping the "raise this one life, then the next" throughline clean rather than branching into a breeding meta-game.
  - Unlocked knowledge/recipes/training techniques at the base persist regardless (this is where "permanent" progress mostly lives).
- Net effect: the player *feels* stronger each generation via better tools, base infrastructure, and slightly better starting talent — not via a snowballing stat pile.

## 6. Battle System — "Coach, Not Controller"

- Real-time action battles in an arena; the creature moves and acts autonomously via its own behavior AI.
- **Skills vs. commands, the core split:** *skills* are what the creature can do (specific attacks with authored stats, §6.1). *Commands* are what the player can say (instructions expressing intent, §6.3). The player normally never picks a skill directly: they issue a command, and the creature interprets it into an action, usually a skill (§6.4). A command may or may not end in a skill being used. The only exception is the Guaranteed Move (§6.8).
- **Input scheme:** commands are issued via **hotkeys**, not a radial menu, to keep the player reacting quickly in real time. Hotkeys map to commands, not skills.
- **Command cooldown:** after issuing a command, that command goes on a cooldown before it can be issued again, with a short shared lockout after any command (prototype default, still open for tuning). Cooldown length scales with the command's complexity. This prevents command-spamming as a way to brute-force past low stats.

### 6.1 Skills

Skills are modelled on Pokémon moves: specific, named attacks with fixed, authored properties. Every skill is a data asset.

| Property | Meaning |
|---|---|
| **Power** | Base damage before Attack/Defense and elemental modifiers. 0 for non-damaging skills. |
| **Element** | The skill's elemental type. Sets effectiveness against the target's affinity, plus a same-element bonus when it matches the user's affinity (§6.6). |
| **Stamina cost** | Stamina spent on use (§6.2). This takes the role of Pokémon's PP, but refills during battle. |
| **Cast time** | Wind-up before the skill lands. The creature is committed and exposed while casting. |
| **Recovery** | Time after the skill before the creature can act again. |
| **Range** | Melee, ranged or area. |
| **Cooldown** | Per-skill delay before the same skill can be used again. |
| **Effects** *(post-MVP)* | Status effects, buffs/debuffs, knockback and similar. |

- **Limited skill slots:** a creature carries a limited number of equipped skills (proposed: 4, as in Pokémon) chosen from everything it has learned. Choosing which to equip is a between-battles decision at the base, not an in-battle one.
- **Basic attack:** every creature always has a zero-cost, low-power basic attack outside its skill slots. It is never left with nothing to do at 0 Stamina, and a failed interpretation has something to fall back to.
- The trade-offs between Power, Cast time and Stamina cost are what make attack commands meaningful. A skill that is strong, fast *and* cheap should not exist.

### 6.2 Stamina

- An in-battle resource. Maximum Stamina comes from the Stamina stat (trained, fed by Carbs, §5.5) and is reduced at battle start by high Fatigue (§5.6).
- Skills spend Stamina. Stamina regenerates slowly over time (proposed: faster while idle or guarding).
- A creature low on Stamina favors cheap skills and the basic attack on its own. Commands that ask for expensive skills simply have fewer valid options.
- Stamina (in-battle, seconds to minutes) is separate from Fatigue (across the day, §5.6). Fatigue only caps how much Stamina a creature starts a battle with.

### 6.3 Commands

Commands are instructions, not actions. Each has a complexity and cooldown, and is either an *attack command* (resolved into a skill) or a *tactical command* (no skill).

**Attack commands** each express a different intent, which the creature resolves into its best-fitting skill:

| Command | Intent: pick the usable skill with... |
|---|---|
| **Attack** | ...whatever the creature itself prefers (its own autonomous choice, but now actively fighting). |
| **Attack Quick** | ...the shortest cast time. For interrupting, or landing a hit before the enemy's attack does. |
| **Attack Strong** | ...the highest power. For punishing an opening, accepting a long cast and high cost. |
| **Attack Light** | ...the lowest stamina cost. For conserving stamina over a long fight. |
| *Future examples* | *Attack Far* (ranged skills), *Attack Effective* (best elemental matchup against the current target; needs high Intelligence), *Attack Area*. |

**Tactical commands** use no skill: Guard, Retreat, Switch Target, Close In, Keep Distance, and others added over time.

- The command roster grows over the creature's life (§6.5), so a young creature may know only Attack, Guard and Retreat, while a clever adult has a full set of attack variants.
- Complexity rises with how specific the intent is. Attack < Attack Quick/Strong/Light < Attack Effective.

### 6.4 Command interpretation (command → skill)

When the creature obeys an attack command (§6.7):

1. **Candidates:** its equipped skills (plus the basic attack) that it can use right now: enough Stamina, off cooldown, target in range or reachable.
2. **Scoring:** each candidate is scored by the command's criterion (Quick: lower cast time is better; Strong: higher power; Light: lower stamina cost). The criterion is data on the command, so new attack commands are added as data.
3. **Choice quality depends on Intelligence** (and the command's Mastery): a sharp creature reliably picks the best-scoring skill. A dim one picks noisily among candidates and sometimes uses a poor fit, e.g. a slow heavy skill on "Attack Quick".
4. **No valid candidate:** the creature uses the basic attack (the natural answer to "Attack Light" at 0 Stamina anyway).

This gives every command three outcomes the player can observe:
- **ignored:** failed compliance; the creature follows its own priorities
- **rebelled:** failed compliance, and the creature does a *different* command it knows instead. Given a failed roll, the chance to rebel falls with both Obedience and Loyalty (a devoted creature just ignores you; a wild one talks back)
- **obeyed loosely:** a skill that doesn't quite match
- **obeyed well**

As with compliance, the game never says which of these happened or why.

**Split of stat roles (proposed):** the compliance roll measures *willingness* (Obedience, Loyalty, Stress, Mastery, complexity). Interpretation measures *competence* (Intelligence, Mastery). In the Phase 1 prototype Intelligence sits inside the compliance roll; it moves to interpretation once skills exist.

### 6.5 Learning commands & skills

- **Commands are learned through Intelligence:** each command has an Intelligence requirement and optionally a prerequisite command (e.g. Attack → Attack Quick / Strong / Light → Attack Effective). Once the requirement is met the command becomes *teachable*. The player teaches it through a command drill in the Train care activity (§5.4), after which the creature knows it at 0 Mastery. Raising Intelligence therefore directly expands the player's in-battle vocabulary.
- **Skills come from the species' skill pool:** each species/evolution form has a pool of learnable skills, unlocked by combat stats, battle experience or training. Evolving (§5.2) changes the pool, so the evolution path shapes the skill kit. Learned skills go into the equip slots at base (§6.1).
- **Mastery is trained, not only earned in battle:** a skill can be **practised** as a care activity (§5.4). Each session costs hours and fatigue for a step of Mastery in that one skill, and a little Obedience besides — drilling a move is also drilling obedience. Mastery does two things in battle: the creature reaches for a well-practised skill more readily when a command fits several (§6.4), and it hits harder with it (up to +50% damage at full Mastery). Practice is therefore the player's lever for shaping *what kind of fighter* the creature is, separate from stat drills, which raise what it is capable of — and both are bought with the same scarce hours of a short life.
- **Generational reset:** learned skills and commands are per creature and reset with each generation, like stats. Player-level knowledge (§9) may make reteaching faster (open question, §13).

### 6.6 Elemental affinity

- Each creature has an elemental affinity (from species/evolution form); each skill has an element.
- **Type effectiveness** follows the Pokémon model: a data-driven element chart gives each attacking element a multiplier against each defending affinity (e.g. 2× strong, 1× neutral, 0.5× resisted).
- **Same-element bonus:** a skill matching the user's own affinity deals bonus damage (proposed ~1.25×, like Pokémon's STAB).
- MVP uses a small element set (proposed: a three-element triangle plus Neutral), expanded post-MVP.

### 6.7 Compliance roll

Each issued command runs through a check weighted by:
- Obedience (base willingness to follow any command)
- Intelligence (ability to correctly execute complex/situational commands; moving to interpretation per §6.4)
- Loyalty (bonus compliance under duress/low HP)
- Current Stress level (penalty)
- Command difficulty/complexity (a simple "Attack" is easier to get obeyed than a precise "Attack Effective")
- Mastery of that specific command (a stat per learned command, rising with repeated successful use)

**Outcome opacity (by design):** the underlying stats (Obedience, Intelligence, Loyalty, per-command Mastery) are always visible to the player on the creature's status screen. *Why a given command succeeded, failed or was loosely interpreted in the moment* is never explained by the game. The player must infer the cause from patterns over time (e.g., noticing complex commands fail more when Stress is high) rather than getting a combat-log line like "failed: Intelligence too low." This is a deliberate friendlier evolution of Digimon World's opacity: stats aren't hidden, but causality is something the player has to learn to read.

### 6.8 Command Meter ("Guaranteed Move")

A meter fills incrementally each time the player issues a command (success or failure both contribute; it rewards active coaching, not passive waiting). When full, the player may spend it to name **one specific equipped skill**, which the creature uses with **guaranteed 100% compliance and no interpretation step**, bypassing the roll entirely. This is the only time the player picks a skill directly. It gives the player a reliable "clutch" tool independent of how well-trained the creature currently is, and a moment-to-moment resource to manage alongside command cooldowns.

### 6.8b (Base) Gardening

A crew job alongside Watering, Hauling and Foraging, but not paced by shifts: while a gardener is assigned, every crop is brought in the moment it's ready and every empty plot is sown with the seed chosen for it (a dropdown on each plot; "none" leaves it for the player) as long as that seed is in stock. Night, breaks and hunger don't hold it up. Its level is its species' Gardening suitability (1-3): harvests are a fixed x1 / x1.5 / x2 the crop's usual yield, and the only chance involved is whether it saves the crop's seeds: 40% / 65% / 90% (tunable in BaseRules). With several gardeners, the best one's level applies. Sproutle is the first gardener (level 2), found by day in the Nearby Thicket.

### 6.8a Battle items

The player opens an item list mid-battle (button or [I]) and clicks an item to use it, drawing on the base's stores. It holds the capture balls (when there's a wild creature to catch) and battle items: **Potion** heals the player's creature by 50% of its max HP; **Rock** knocks 15% of the enemy's max HP off it. An item that would do nothing (a Potion at full HP, or on a fallen creature) isn't spent.

**Guard holds:** an obeyed Guard lasts until the player issues another command, rather than timing out. Any new command releases it, even one the creature ignores.

### 6.9 Failure, feedback & the mastery curve

- On failure, the creature acts on its own built-in AI priorities (attack nearest threat, flee if low HP, etc.) rather than doing nothing. Failure should look like personality, not a null action. Its autonomous behavior uses skills too, chosen by its own simple preferences, so commanding is about steering it toward the right skill at the right moment.
- Player feedback loop: post-battle, praising/correcting the creature nudges next-battle Obedience, closing the loop back into the care system.
- **In-battle praise & scold** (the only way a fight changes Obedience; obeying on its own earns nothing):
  - Praise within 1 s of the creature obeying: +1 Obedience.
  - Scold within 1 s of the creature rebelling: +2 Obedience.
  - Getting it backwards (praising a rebellion, scolding obedience): -1 Obedience.
  - Anything else (after an ignored command, outside the window, or a second time for the same act) has no effect.
  - The net change is carried home with the creature after the fight.
- Long-term mastery curve: a well-raised, elder creature should feel like a genuine partner that mostly does what you ask, knows many commands and interprets them sharply. A neglected or very young one should feel chaotic and half-feral, with a tiny vocabulary. This contrast is a core emotional beat of the game.

## 7. World & Exploration

- **The trainer walks the world.** The player controls a human trainer who walks around the yard and, through the gate, out into a small grid of connected maps. Walking into a gap at a map's edge shows a short "Travelling to…" screen and arrives at the matching edge of the next map. The raised creature trots along behind. The maps form loops, so there's more than one way back:

  ```
        Windy Hills ── Highland Ridge
             │               │
  Base ── Meadow ────── Thicket ────── Hollow
                             │            │
                        Murky Marsh ── Sunken Grotto
  ```

  Danger and rewards rise the further from the base you go, with the Sunken Grotto the toughest.
- **Every map changes daily.** Treasure chests (random place, random loot), roaming wild creatures (random place and species from the map's table) and sometimes a bed are scattered afresh each day — but never under the trainer's feet: a map the trainer is standing on keeps today's layout until they leave. Opened chests and beaten enemies stay that way for the rest of the day.
- **Roaming enemies charge.** Wild creatures amble near where they were found; get close and they charge (a little faster than the trainer walks), and if one touches the trainer the fight begins in the arena against that exact creature, with the clock still running.
  - **Win:** trainer XP and the creature's loot, and back to the very spot the fight began, with that enemy gone for the day. Catching it counts the same way, minus the loot.
  - **Run (Esc):** back to the same spot, the enemy still there, with a couple of seconds' head start.
  - **Lose:** the trainer limps home to the base, loses all their coins, the creature loses 50 Loyalty and comes home **Injured** (−30% to every combat stat in battle until a proper night's or refreshing sleep).
- An egg stays home, and wild creatures don't bother a trainer with nothing to fight with.
- The world is structured as progressively harder zones/regions extending outward from the base, gated by creature strength and player level.
- Zones contain: wild creatures (fight or capture), harvestable materials, environmental hazards, and points of interest (dungeons, ruins, rare resource nodes).
- Expeditions are time-boxed by in-game days, tying exploration pacing directly to the creature's aging clock — pushing "just one more zone" is in tension with a creature's remaining lifespan, which is an intentional core tension of the design.
- **Capture mechanics (both models, combined):** capturing a wild creature is a two-step process — first weaken it in battle (Pokémon-style: lower its HP/inflict status to raise capture odds), then throw a **Capture Ball**, which is consumed whether or not it holds. Balls are crafted from **Capture Crystals** dropped by beaten wild creatures, so capturing is paid for out in the world.
- **Two ways to open a creature up.** Hurting it is the obvious one. The other is exhausting it: a creature that has spent its Stamina swinging at you is catchable without a scratch on it, which makes a patient, defensive fight a real alternative to a violent one — and is the kinder route to a creature you'd rather not maul before adopting. Exhaustion is worth a little less than injury, so it is the slower road, not a free one.
- **Species differ in how readily they're caught,** on top of how hard they are to beat. Common creatures come quietly; the rarer and later forms are stubborn, so the interesting ones cost either a much longer fight or a much better ball.
- **Balls come in grades** — plain, Plus, Ultra — each multiplying the odds rather than replacing them, so wearing the target down always matters and a better ball only shortens the fight it takes. The recipes climb steeply in crystals and materials, which keeps the good ones for the creatures that deserve them, and the player picks which to throw before each attempt. A caught creature joins the base roster through a taming-over-time process (Palworld-style: it arrives wary/low-loyalty and needs ongoing care before it reliably performs labor or can be trusted off-leash). This means a freshly caught creature is immediately usable for base jobs at reduced efficiency, and improves the more it's cared for — reusing the same Care/Bond systems from §5 rather than a separate taming stat.
- **Day/night affects the world, not just the creature (see §5.6):** wild creature spawn tables/behavior shift between day and night in every zone — some species only appear at night (and should generally hit harder or show up in greater numbers, raising the risk of overstaying), others are day-only. Resource nodes similarly can be day-only, night-only, or yield different/bonus materials depending on time of day. This makes "what time is it, and can I get back before Fatigue/danger catches up" a running tactical question during expeditions, on top of the day-count aging tension already described above.

### 7.1 Main menu & save slots
- The game opens on a **main menu** with three **save slots**. An empty slot starts a new game; a used one shows its creature, form, generation, day, trainer level and when it was last saved, and can be continued, started over (after a confirmation) or deleted. *Continue latest* picks up whichever game was saved most recently.
- In play, **Escape** (at the base or in the world) opens a pause menu (*Resume*, *Save*, *Save and return to main menu*), and the game clock stops while it's open. In battle, Escape still means running away.
- The game also autosaves at the start of every in-game day, into its own slot.

## 8. Base & Farm Management

- **Farm (Stardew-inspired):** plant/grow/harvest crops using seeds found or bought; crops feed creatures (with different foods affecting different stats/moods) and are inputs to crafting.
- **Water is the farm's clock:** each plot holds water that drains steadily. A crop grows at full pace on damp ground, at a crawl as the plot dries, and stops entirely once it's parched — so a farm left alone stalls rather than quietly finishing. Watering by hand costs the player real minutes off the day; a creature assigned to Watering does it for nothing but its own upkeep, which is how the labour system first pays for itself in the currency the game is actually about: the trainer's time.
- **Base building (Palworld/RimWorld-inspired):** construct and upgrade structures (crafting stations, storage, creature housing, defenses) using materials gathered from expeditions.
- **Creature labor:** captured/spare creatures are assigned to base jobs matching their **Work Suitability** (e.g., Watering, Kindling/Smelting, Hauling, Handiwork/Crafting, Farming, Guarding). Suitability rank + creature level determines work speed/quality, directly mirroring Palworld's system. The crew work daylight hours and rest at night, filling a shift at a pace set by suitability and taming, and handing over their output as each shift completes, so their work is visible as it happens. They eat from a dedicated feeding tray the player stocks, never from the household stores.
- **Gatherers scale with skill.** A forager can bring back any food, and a hauler any other item (materials, seeds, potions, capture balls, crystals). Each shift, a gatherer makes as many finds as its skill at the job (1–3), can only reach things up to its skill (common → good → fine), leans towards the finest it can reach, and brings more of each (1–2, 2–3 or 3–4). A master gatherer is worth several novices.
- Base upkeep needs (feeding the workforce, maintaining structures, defense against raids/wildlife) create ongoing resource pressure that ties back into why the player needs to keep exploring.
- The active "hero" creature (the one being raised/fighting) is generally not part of the labor pool — it's busy training/adventuring — creating a clear distinction between your one raised partner and your broader creature workforce.

## 9. Player Character Progression

- The player character levels up independently of any single creature generation (via exploration milestones, base achievements, defeating strong enemies, etc.).
- Player level feeds into: egg starting-potential bonus (§5.7), Evolution Chart detail (§5.2), unlocked training techniques/recipes, expedition gear, and possibly a personal skill tree affecting *how* care activities work (e.g., better feeding efficiency, more training slots per day).
- This is the throughline of permanent progression across the otherwise-resetting creature generations.

## 10. Systems Interdependency (Summary)

```
Farm → feeds → Creature care (stats) → affects → Battle compliance
Farm/Diet (macros) → affects → Training effectiveness → affects → Evolution outcome
Creature stats/training → determines → Evolution at each life stage
Expeditions → yield → Materials/Captures → build → Base
Base creatures → perform → Labor → sustains → Farm & Base & Gear
Battle outcomes → yield → XP/Loot/Player level → boosts → Next egg's potential + Evolution Chart detail
Creature death → produces → New egg (seeded by care history + player level)
```

## 11. Suggested MVP Scope (for initial project planning)

To keep a first playable slice achievable, recommend the coding agent's project plan initially target:
1. One creature species/skeleton with the full lifecycle (hatch → age → death → egg) and 4-6 core stats.
2. 3-5 core care activities (feed, train, play, rest, nurse).
3. One real-time battle arena against 1-2 enemy archetypes, with the full command + compliance-roll system, including skills and command interpretation: a starter pool of ~6 skills across 2-3 elements (4 equipped), Stamina, the four attack commands (Attack, Quick, Strong, Light) plus Guard and Retreat, and Intelligence-gated command learning.
4. A minimal Evolution branch — one junction point (e.g., Juvenile → 2 possible Adult forms) driven by a simple stat threshold, plus a bare-bones Evolution Chart menu (even if it only supports the "unknown → discovered" states for MVP, without the full player-level-gated detail tiers).
5. A minimal base: 2-3 crop types, 1-2 crafting stations, 2-3 work-suitability job types, 1-2 capturable creature types to staff them.
6. A single expedition zone with a difficulty gate, to prove out the "push further before the clock runs out" tension.
7. Egg inheritance limited to a single stat-growth modifier, to validate the generational loop before adding breeding/traits complexity.

Everything beyond this (multiple species, breeding/trait inheritance, deep base defense, multiple zones/biomes, cosmetic/social features) should be treated as post-MVP phases.

## 12. Resolved Design Decisions

- **Stat visibility:** Obedience, Intelligence, Loyalty, and per-command Mastery are always visible to the player on the creature's status screen. What is *not* shown is why any single command succeeded or failed in the moment — the player must learn to read cause and effect over time rather than being told (see §6).
- **Capture mechanics:** two-step, combining both reference models — weaken in battle (Pokémon-style), then tame over time via ongoing care (Palworld-style). See §7.
- **Inheritance:** strictly one-parent/one-line. No breeding or lineage-mixing between two creatures (see §5.7).
- **Multiplayer/co-op:** out of scope for v1 and for the foreseeable roadmap. Design single-player-only; do not reserve architecture for it.
- **Combat input:** hotkeys, not a radial menu. Commands have a cooldown scaled to complexity, plus a Command Meter that fills with use and can be spent for one guaranteed-success command (see §6).
- **Skills vs. commands:** skills are specific attacks with power, element, stamina cost and cast time (Pokémon-move style). Commands are instructions expressing intent (e.g. Attack Quick / Strong / Light) that the creature interprets into the best-matching skill, with Intelligence deciding how well. Creatures learn new commands as Intelligence grows and new skills over their life (see §6.1–6.5).
- **Perspective:** 2D, top-down view (not 3D/2.5D). This applies to both the base/farm view and real-time battle arenas.
- **Day/night cycle:** an intra-day time-of-day system runs on top of the whole-day aging clock. Creatures accumulate Fatigue over the day and need sleep (see §5.6); wild creature spawns/behavior and resource node availability in the world also shift with time of day (see §7).

## 13. Remaining Open Questions (to resolve before/during project planning)

- Exact list and complexity tiers of commands/hotkeys, and their specific cooldown values.
- Whether cooldowns are per-command or shared across all commands (a global cooldown vs. independent per-command cooldowns).
- Visual/UI language for a 2D top-down battle arena that still reads clearly with autonomous creature movement (camera framing, arena size, how multiple enemies are shown).
- Sprite/animation scope implications of the top-down 2D perspective (creature facing directions, attack animations, tile art style).
- Number of equipped skill slots (proposed 4), and whether slots grow with life stage.
- Hotkey layout for a command list that grows over the creature's life (fixed slots the player assigns? contextual?), and how much of the equipped skill kit is visible during battle.
- Exact Intelligence thresholds and prerequisite tree for learning commands; whether player level speeds up reteaching commands to a new generation.
- Stamina regeneration rules (flat rate vs. faster while idle/guarding) and how strongly Fatigue caps starting Stamina.
- MVP element set and chart values.
- How much randomness low Intelligence adds to skill selection, and whether per-command Mastery also sharpens it.
- Whether tactical commands can also resolve into skills later (e.g. Guard selecting a defensive skill if one is equipped).
