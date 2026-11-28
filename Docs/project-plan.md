# Project Plan — [Working Title]

Companion to [game-design-document.md](game-design-document.md). This plan sequences implementation into agent-sized tasks, grouped into phases that each produce a testable build. Written for handoff to a coding agent (e.g., Claude Code) working inside Unity.

## Status (2026-09-27)

- **Phase 0:** done, except git (deferred until there's something worth saving).
- **§1 Architecture decisions:** done. See [architecture-decisions.md](architecture-decisions.md).
- **Phase 1:** parts A and B are built and playable in `Assets/Scenes/BattleArena.unity`. The go/no-go playtest was passed provisionally on 2026-09-22: the feel is close to the target, and tuning is deferred (see the combat tuning backlog at the end of Phase 1).
- **Phase 2:** epics 1–9 are built; its playtest checkpoint is still open.
- **Phase 3:** epics 1–6 are built (lifecycle, evolution, chart, death → egg → hatch, inheritance, save/load); its 2-generation playtest is still open.
- **Phase 4:** epics 1–5 are built (farm, building, capture, work suitability, upkeep); its playtest is open.
- **Phase 5:** epics 1–5 are built (zones, travel time, encounters, loot, day/night). Its playtest is next.
- Phases 1–5 are now all in place; every playtest checkpoint from Phase 2 on is still open.
- Six rounds of play-driven fixes have landed since (crew visibility, the tray and capture balls, generational gain, watering as a time cost, skill mastery, capture depth and obedience). Each is recorded under the phase it belongs to.
- **Overworld (2026-09-27):** a walking trainer, the yard gate, three connected world maps with daily-random chests, beds and roaming enemies that charge, world fights with win/lose/flee outcomes, a Sleepiness meter with a bed menu, the Sleepy/Injured conditions and the Refreshed/Early Riser wake-up buffs. The World tab's zone buttons are gone; the Expedition scene is unused but kept. Built step by step from [feature-overworld-plan.md](feature-overworld-plan.md), which also records the design decisions. Its playtest is open.
- **Main menu, save slots, more maps (2026-09-27):** the game opens on a main menu with 3 save slots (new / continue / start over / delete, and continue latest), there's an Escape pause menu at the base and in the world, and 4 new maps north and south of the old line make a looping grid of 7. See [feature-menu-slots-maps-plan.md](feature-menu-slots-maps-plan.md). Its playtest is open.
- **Care conditions and gathering (2026-09-27):** buffs and debuffs for Fullness / Energy / Rest / Calm (all bars now read full = good), 25% faster sleep recovery, green fully fuelled drills, and skill-based foraging and hauling from any food or item. See [feature-care-gathering-plan.md](feature-care-gathering-plan.md). Its playtest is open.
- Play from `Assets/Scenes/MainMenu.unity` (or `Base.unity` directly, which uses slot 1).
- Tests: 240 edit-mode and 59 play-mode, all green as of 2026-09-27. Run them from the menu **Creature Game → Tests** (it writes `TestSummary-<mode>.txt` in the project root).

---

## 0. Tooling & Environment Setup (do this before any gameplay work)

**Goal:** give the coding agent direct, low-friction control over the Unity Editor so it can iterate (create scenes/prefabs, read compiler/console errors, run Play Mode) without a human relaying every step.

1. **Install Unity 6 LTS** (2D URP template) as the project base.
2. **Install the official Unity MCP plugin for Claude Code** (Unity-maintained, shipped Sept 2026) — bundles ~29 native skills: Editor control, GameObject/component manipulation, console log reads, triggering compilation, executing menu items. This should be the primary bridge between the coding agent and the Editor.
   - Reference: [Unity AI MCP getting started](https://unity.com/blog/unity-ai-mcp-how-to-get-started), [Unity plugin for Claude Code](https://unity.com/blog/unity-plugin-for-claude-code)
3. **Fallback/supplement:** if the official plugin is missing a needed capability, evaluate `CoderGamester/mcp-unity` (community, most mature, actively maintained) before writing custom Editor tooling. Check its recent commit activity first — this space moves fast.
4. **Install `com.unity.behavior` (Unity Behavior package)** now — it will be the backbone of creature AI (§ combat epics below). Confirm version compatible with the Unity 6 LTS in use.
5. **Do NOT install ML-Agents or Sentis/Inference Engine** at this stage — the design calls for authored, tunable rules/behavior-tree logic, not trained neural policies. Revisit only if a later playtest shows the rules-based approach can't produce interesting-enough autonomous behavior.
6. Set up version control (git) with Unity's recommended `.gitignore`, and Git LFS if binary art assets are added early.
7. Establish project folder conventions (`Assets/Scripts/{Creature,Battle,Care,Evolution,Base,World,Core}`, `Assets/ScriptableObjects/...`, `Assets/Prefabs/...`) before the first script lands, since most systems below are data-driven.

---

## 1. Architecture Decisions to Lock First

These affect nearly every later epic — resolve them as short technical-design spikes (a few hours to a day each, producing a short written decision + example code, not full implementation) before Phase 1 begins.

- **Data-driven content via ScriptableObjects:** define `CreatureSpeciesDefinition`, `CommandDefinition`, `SkillDefinition`, `ElementDefinition` (plus an element effectiveness chart), `FoodItemDefinition`, `EvolutionBranchDefinition`, `JobDefinition` as ScriptableObjects so new content is added by data, not code. `CommandDefinition` carries its kind (attack vs. tactical), its skill-selection criterion (GDD §6.4), and its learning requirements (Intelligence threshold, prerequisite command; GDD §6.5).
- **Save/load architecture:** decide the serialization approach (JSON via `System.Text.Json`/Newtonsoft, or Unity's `ISerializationCallbackReceiver`) up front — this game's generational persistence (surviving egg → new creature, base state, player level, Evolution Chart knowledge) makes save data a first-class system, not an afterthought.
- **Time/day system:** a central `GameClock` with two coupled layers — a whole-day counter (drives Lifecycle/aging) and an intra-day time-of-day clock (drives Fatigue, sleep, and world day/night effects) — with pause/resume, that Lifecycle, Fullness, Fatigue, Cooldowns, Expeditions, and world spawn tables all subscribe to.
- **Stat/formula sandbox:** a single `CreatureStats` component/class holding all combat + behavioral stats with clear public APIs, since Compliance Roll, Nutrition, Evolution thresholds, and Work Suitability all read from it — avoid scattering stat math across systems.

---

## 2. Phase 1 — Vertical Slice: "Coach, Not Controller" Prototype

**Goal:** validate the core mechanic in isolation before building anything else. No farm, no base, no evolution, no world. Just one creature, one arena, hotkeys, cooldowns, compliance rolls, and the creature turning commands into skills.

### Part A: basic commands ✅ done

1. ✅ Basic creature entity with the behavioral stats (Obedience, Intelligence, Loyalty, Stress) as raw editable fields, with debug sliders.
2. ✅ Autonomous creature combat AI with fallback priorities (attack nearest enemy → flee if low HP → idle) that runs regardless of player input. Built as a C# priority brain rather than a Unity Behavior graph, because graphs can't be authored from code (see architecture-decisions.md §4).
3. ✅ Hotkey command input (Attack, Guard, Retreat) with per-command cooldowns plus a short shared lockout.
4. ✅ Compliance roll per GDD §6.7, with a debug overlay showing the computed probability and roll result.
5. ✅ Command Meter: fills per command issued, spendable for one guaranteed-success command.
6. ✅ One enemy archetype in a top-down 2D arena, with respawn and reset.

### Part B: skills, Stamina & command interpretation (GDD §6.1–6.6, 6.8) ✅ epics 7–14 done

Epics 7–14 are built as described below, with these prototype choices:
- The noise in skill choice follows a weighted-random model: a temperature, set by Intelligence and Mastery, controls how often a worse-fitting skill gets picked.
- Hotkeys: 1–6 for commands; Shift + 1–4 spends the meter on that skill slot.
- Starter content: Water creature vs. Plant enemy, so "strongest" isn't always "best".

7. **`SkillDefinition` + skill execution:** power, element, stamina cost, cast time, recovery, range, cooldown. The creature commits during the cast and can't act during recovery. The current generic attack becomes the zero-cost *basic attack*. Equipped skill slots on the creature (4).
8. **Stamina:** new combat stat plus an in-battle meter. Skills spend it; it regenerates over time. A hook for Fatigue to cap starting Stamina (Fatigue itself arrives in Phase 2).
9. **Elements:** `ElementDefinition` plus an effectiveness chart asset, creature affinity, same-element bonus. MVP set of 2–3 elements plus Neutral.
10. **Attack command family + interpretation:** refactor `CommandDefinition` from a fixed action enum into *attack* commands (with a selection criterion) and *tactical* commands (Guard, Retreat). Add Attack Quick / Strong / Light. Interpretation: build the usable candidate list → score by the command's criterion → choose with noise that shrinks as Intelligence and Mastery rise → basic attack if there are no candidates. Move Intelligence out of the compliance formula and into interpretation (GDD §6.4).
11. **Autonomous skill use:** when acting on its own, the creature also chooses skills (simple preference, e.g. strongest affordable), so obeyed and ignored commands look different.
12. **Guaranteed Move names a skill:** spending a full meter lets the player pick a specific equipped skill (e.g. hold the meter key + skill slot key), bypassing both the roll and interpretation.
13. **Starter content:** ~6 skills across 2–3 elements with clear power / speed / cost trade-offs (no skill strong, fast *and* cheap). Give the enemy a small skill kit and an element too.
14. **Debug overlay update:** for each command show which skill was picked, which skill was the best match, and whether it matched. Also show Stamina, equipped skills with cooldowns, and a live slider for the command's noise so tuning is fast.
15. **Playtest checkpoint:** confirm that:
    - varying Obedience, Intelligence and Stress visibly changes how controllable the creature feels
    - Attack Quick / Strong / Light produce noticeably different, useful behavior
    - a low-Intelligence creature's loose interpretations feel like personality rather than bugs
    - Stamina forces real choices over a longer fight.

    This is the go/no-go gate for the rest of the design. Do not proceed to Phase 2 until this feels right.

**Non-goals for Phase 1:** learning new commands or skills (Phase 2 and 3), status effects, multiple enemies at once, real UI (debug quality only).

### Combat tuning backlog (deferred; revisit after Phase 2 or when combat is next touched)

Known issues and loose ends from the Phase 1 playtest:
- **Enemy burst damage:** Thorn Crush hits for ~56 (×2 element × 1.25 same-element bonus) against 100 HP. Consider damping stacked multipliers or lowering skill power.
- **Own-choice skill picks ignore elements:** on its own, the creature favours high power even when that skill is resisted (e.g. Tidal Slam vs. Plant). Decide whether that stays as "personality" or whether smarter creatures should weigh effectiveness.
- **Fight length and pacing** against command cooldowns; re-check once HP and Stamina come from real care and training.
- **Weights** for the compliance formula and interpretation noise are first drafts.
- **No interrupt mechanic:** being hit mid-cast does nothing yet. GDD §6.1 says a casting creature is "exposed", which may deserve a mechanic.
- **Area range** from GDD §6.1 isn't implemented (single enemy only).
- **Unity Behavior migration** of the C# brain (architecture-decisions.md §4).
- **Still-open GDD §13 questions** on commands: hotkey layout for a growing command list, per-command vs. shared cooldowns, meter size.

---

## 3. Phase 2 — Care, Nutrition & the Daily Loop

**Goal:** replace Phase 1's debug sliders with the real systems that drive those stats, plus the day/base rhythm.

**Status: epics 1–9 built.** How it's put together:
- A persistent `GameSession` (clock + `CreatureState`) carries the creature between the Base and BattleArena scenes. Each scene has a copy, so either can be played directly.
- All rules live in `CareSystem`, with every tunable number in one `CareRules` asset.
- Content is data: 5 foods, 6 drills, 5 care actions, and a starter species that knows Attack / Guard / Retreat.
- The UI is a debug-quality IMGUI care panel.

**Prototype choices to revisit:**
- Macro nutrients map Attack → Protein, MaxHP/Stamina → Carbs, Defense → Fat, Speed → Fiber.
- Put to Bed sleeps until morning from 19:00; before that it's a 2h nap.
- An exhausted creature falls asleep wherever it is, at the base. In battle, Fatigue only caps Stamina.
- Being knocked out sends the creature home at 10% HP.
- Battles cost 1 game hour, and the clock pauses inside the arena.
- There's no save/load yet, so a run lasts only one Play session (planned for Phase 3, epic 6).

**Care tuning backlog:**
- Sleep now sheds 5 Stress an hour (a full night undoes about 45), raised from 1.5 after playtesting.
- Time fast-forwards 30x while the creature sleeps or an egg is waiting, so empty hours don't need clicking through.
- The overtraining penalty escalates fast: 4 back-to-back drills after a battle took Stress from 34 to 100. Battles also count as exertion.
- Nothing yet makes Discipline matter mechanically.
- Food buffs don't stack; the newest buff on a stat replaces the old one.

**Epics:**
1. `GameClock` day cycle integrated with a home-base scene (2D top-down), including the visible day/night time-of-day layer (lighting/ambient shift at minimum for MVP).
2. Care activities: Feed, Bathe, Play, Train, Put to Bed, Nurse, Discipline/Praise — each as a discrete action with stat effects and time cost.
3. Nutrition system (§5.5): Fullness meter, per-food temporary buff + fullness + micronutrient contributions, macro-to-training-stat linkage (consuming banked macros for boosted training gains).
4. Fatigue/sleep system (§5.6): Fatigue accumulation over the day (rate scaled by activity), sleepiness effects on training/battle performance, Put to Bed clearing Fatigue, and fallback-to-AI-sleep-seeking behavior if Fatigue is left unaddressed (reusing the same "creature acts on its own priorities" pattern as a failed battle command).
5. Overtraining/neglect feedback loop (Stress accumulation, Discipline/Loyalty penalties).
6. Post-battle Praise/Correct feedback loop wired back into Obedience.
7. Minimal food item set (3-5 foods) and training drill set (one drill per core combat stat, including Stamina) as ScriptableObject content, enough to prove the loop.
8. **Command learning (GDD §6.5):** each command gets an Intelligence requirement and optional prerequisite. Commands that meet it become teachable through a command drill in the Train activity, and are learned at 0 Mastery. The creature starts with only Attack / Guard / Retreat, and the battle hotkeys only offer commands it knows.
9. **Fatigue → Stamina:** high Fatigue lowers maximum Stamina at battle start (hooks into Phase 1 epic 8).
8. **Playtest checkpoint:** confirm a full day-cycle (feed → train → fight → praise/correct → sleep) is legible and that outcomes trace back to player choices, even without on-screen stat explanations; confirm skipping sleep produces a felt next-day cost rather than a hard block.

---

## 4. Phase 3 — Lifecycle, Evolution & Generational Loop

**Goal:** implement aging, death, egg-laying, and the evolution branching system (§5.1, 5.2, 5.6).

**Status: epics 1–6 built.** How it's put together:
- `LifecycleSystem` ages the creature on each new day and runs the transitions. `LifecycleRules` holds the lifespans (egg 1 day, juvenile 3, adult 5, elder 3) and inheritance numbers.
- Forms are species assets: Pipling → Riptide (Attack ≥ 25) or Bastion (fallback) → an elder each. Branches are `EvolutionBranchDefinition` assets, checked in order, first match wins.
- Evolving applies the new form's stat bonus, teaches its skill pool and sets its element.
- Death computes talent from the end-of-life bond and the player's level, then resets the creature in place as its own egg (name, generation and talent carry over; everything else resets).
- Talent multiplies training gains, which is how a later generation is felt.
- `PlayerProgress` (level, XP, discovered branches) drives the Evolution Chart's detail: level 2 reveals that a branch exists, 4 gives a hint, 6 shows requirements. Living an evolution reveals it permanently.
- Saving is Newtonsoft JSON at `save-slot1.json` in the persistent data path, written through a temp file, referencing content by id via a `ContentRegistry`, with a version field and a migration hook. It autosaves each new day, and the Day tab has Save/Load.

**Prototype choices to revisit:**
- Branches read stats only. "Training history" is whatever the stats reflect, not a record of sessions.
- Eggs can't be cared for; they only need time.
- Each adult has exactly one elder form, so the only real junction is juvenile → adult.
- The chart lists every form in the registry, including lines the player has never met.
- One save slot, and no lifetime achievements beyond battles fought.
- Skills are only learned by evolving.

**Epics:**
1. Lifecycle state machine: Egg → Hatch → Juvenile → Adult → Elder → Death, driven by `GameClock` day counts with per-stage duration ranges.
2. Evolution branch evaluation at each stage transition: read accumulated stats/training history against `EvolutionBranchDefinition` thresholds, select outcome.
3. Evolution Chart UI: initially blank/silhouetted entries; reveal logic gated by player level and by "discovered via lived experience."
4. Death → egg handoff: capture end-of-life bond stats/achievements into an inheritance payload.
5. Egg hatch flow: apply inherited growth-rate/talent modifier (from parent's payload + player level) to the new creature's baseline stats. Learned skills and commands reset with the new generation (GDD §6.5).
5a. **Skill pools & skill learning (GDD §6.5):** each species/evolution form has a learnable skill pool. Skills unlock through combat stats, battle experience or training, and evolving swaps the pool. Add a between-battles skill equip screen (debug quality) for choosing the 4 equipped skills.
6. Save/load coverage for all of the above (this phase is where save-data correctness becomes critical — test explicitly around a full generation cycle: raise → die → hatch → reload).
7. **Playtest checkpoint:** play through at least 2 full generations back-to-back; confirm the "obscure at first, legible later" feel of evolution actually lands, and that generational persistence (talent carryover, Evolution Chart knowledge) is visible in the second generation.

---

## 5. Phase 4 — Base, Farm & Creature Labor

**Goal:** build the resource/base loop that expeditions (Phase 5) will feed into.

**Status: epics 1–5 built.** How it's put together:
- `HomeBase` owns the stockpile, plots, crew and buildings, and does the crew's work on the daily tick, so a day spent elsewhere is still a day of work at home.
- Farming: 3 crops, each growing a step per day watered, harvesting into food. Watering is the job creature labour takes over.
- Feeding the raised creature now draws on the stockpile, so the farm and the care loop are connected.
- Capture (GDD §7): weaken a wild creature below 35% HP in the arena and press C. Chance rises steeply as it nears collapse. A caught creature joins the crew wary (taming 20) and works at half strength until it settles.
- Work: 3 jobs (Watering, Hauling, Foraging) with per-species suitability 0–3. Daily output = rank × effort, where effort runs 0.5 to 1.0 with taming.
- Upkeep: every crew member eats one food a day. Unfed creatures lose taming and don't work.
- Buildings: Creature Hut (+2 workers), Well (waters a plot daily), Extra Plots (+2 plots).
- Saves gained a base section, so the save format is now version 2. Version 1 saves load fine and keep the new base untouched.

**Crew work made visible (2026-09-24):** work used to resolve as one invisible lump at midnight, so a worker was just a label. Now each crew member fills a **shift** through the day and hands over its output when the shift completes.
- Shift pace = aptitude (0–3) x effort (0.5–1 with taming), against the job's `hoursPerShift` (24h by default). Daily totals are unchanged: an aptitude-3 waterer still finishes 3 shifts a day.
- The crew appear in the base scene at the station for their job (farm, woodpile, forage patch, or the rest area when off duty), each with a shift bar above them and a green "+ 2 x Wood" flash when they deliver.
- The Crew tab shows each worker's shift bar, what one shift hands over, roughly how many hours it takes them, their last delivery, and their lifetime contribution.
- Idle workers (a waterer with nothing planted) say so and stop accruing, rather than silently doing nothing.

**Generational gain and crew condition (2026-09-24):**
- **Inheritance is felt now.** Talent from bond went 0.5 → 0.8, per trainer level 0.05 → 0.15, and a share of the talent (60%) now also lands as a **head start in the body the creature hatches with**, not just its growth rate. Measured: a generation-1 hatchling has Attack 10 / HP 100; after a well-raised life at trainer level 4, generation 2 hatches with Attack 16.8 / HP 168 and trains at +8.5 a drill instead of +4.0.
- **Crew work twice as fast** (`workSpeedMultiplier` on `BaseRules`).
- **Crew have Stamina and Stress.** Working spends stamina and builds stress; at either limit the creature stops for a breather, and it goes back to work once it's recovered enough. A night's sleep puts both right. Both show as bars in the Crew tab and above each creature in the yard.
- **Meals do different things for workers.** Meat Chunk restores stamina, Leafy Greens and Sweet Berry take stress off, Rice Ball gives a temporary work-speed boost. They eat at dawn, and **also snack from the tray when they stop for a breather**, which is where a stamina meal earns its keep.
- **A capture now lands with a flourish:** a ring snaps shut around the creature with its name.

**Crew and capturing reworked (2026-09-24):**
- **The crew keep daylight hours**, 07:00–19:00 by default (`BaseRules`). At night they walk to the rest area and stop accruing. A span of hours is clipped to the working window, so sleeping through a night never banks work.
- **A feeding tray.** The crew eat from the tray on the Crew tab and from nowhere else, so they can never touch the raised creature's food. Fill it from the stores a meal at a time, or tip it back. An empty tray means a hungry crew, not a starved creature.
- **Capturing spends a Capture Ball**, caught or not, so a throw is a real decision. The overlay shows how many are left.
- **Capture Crystals** drop from beaten wild creatures (35% in the Thicket, 50% and double in the Deep Hollow) and craft into balls at the **workbench** on the Items tab: 2 crystals + 1 wood, 1 hour. You start with 2 balls.

**Fixed after the first playtest (2026-09-24):**
- **The economy could dead-end.** Harvesting returned no seed, so the farm couldn't sustain itself, and the only seed sources were out in the world. Crops now save seed (berries 2, others 1), and the trainer can **forage around the base** (2h) for a meal and often a seed.
- **The crew ate the creature's food.** They now leave a reserve of meals (2 by default) untouched.
- **Crew work looked broken.** It happens overnight, an unfed crew used to refuse outright, and watering does nothing with nothing planted — all silently. Now: hungry crew work at half rate instead of stopping, the Crew tab says what each worker will do tonight, and the morning report says what they did and why nothing happened if it didn't.
- **No way to see your things.** Added an **Items** tab listing food, seeds and materials, with the forage button.

**Watering became a real cost (2026-09-25):**
- **Plots hold water now.** A plot has a 0-100 water gauge that drains 4 an hour. Crops grow at **full pace above 30%**, **half pace above 10%**, **a fifth above 1%**, and **not at all** on dry ground, so a neglected plot stalls instead of quietly waiting. Growth is measured in hours of well-watered growth (`hoursToGrow`: grain 36, berries 30, greens 24) rather than watered days, and it accrues continuously, day and night.
- **Hauling the can yourself costs 20 minutes** a plot, which is the point: **an assigned waterer does it for free**, topping up the driest plots first as its shifts complete. That is the first job whose value the player can feel in the clock rather than in a number.
- The Farm tab shows each plot's water gauge (colour-coded) and the pace it's growing at, so a stalled plot is obvious at a glance.
- Verified live: hand-watering four times over a day got a plot to 73% while its neglected neighbour sat at 0%; handing the job to a rank-2 waterer finished that crop and carried the second plot to 58% without costing the player a minute.

**Training the creature's discipline and skills (2026-09-25):**
- **Drills now raise Discipline** slightly (+1.5), so a creature that trains becomes steadier as well as stronger.
- **Skills can be practised.** The Skills tab has a Practise button per skill: 1.5 hours for +8 **Mastery** of that skill and +1 Obedience. Mastery makes the creature both more likely to reach for that skill when a command fits it (`masteryPull`) and harder-hitting with it (up to +50% damage at 100).
- Together these give a second axis to training: what the creature *can* do (stats) and what it's *good at* (mastery), both bought with the same scarce hours.

**Capturing given some depth (2026-09-25):**
- **Every species has its own catch rate** (`CreatureSpeciesDefinition.captureRate`), multiplying the odds: Bramblet 1.4, Thornling 1.0, Nightthorn 0.7, Bastion/Riptide 0.55, the Elder forms 0.3.
- **Exhaustion is a second way in.** A target under 35% Stamina is catchable at full HP, at 0.7 the weight of an equivalent beating (`captureStaminaThreshold`, `captureTiredWeight`). Outlasting a creature is now a real alternative to flattening it.
- **Three grades of ball.** Plain (x1, 2 crystals + 1 wood, 1h), **Plus** (x1.6, 3 crystals + 2 wood + 1 stone, 2h) and **Ultra** (x2.5, 6 crystals + 3 wood + 3 stone, 4h). `BaseRules.captureBalls` lists them plainest-first; `CaptureBallDefinition` is an `ItemDefinition` carrying the multiplier, so they stack, craft and save like any other item.
- **The battle overlay has a ball dropdown**: current ball and count, expanding to every kind with its stock and its odds against *this* target, greyed out when you have none. It defaults to the plainest ball in stock, so the good ones are spent deliberately.
- **The base curve was retuned** (`captureBaseChance` 0.15 → 0.10, `captureWeakenedBonus` 0.75 → 0.45). At the old numbers everything pinned at 100% once the multipliers stacked and the better balls bought nothing. Now, against a creature worn to 10% HP: Thornling 42/67/100%, Nightthorn 30/47/74%, Elder Bastion 13/20/32%.

**Obedience made winnable (2026-09-25):**
- It drained faster than it built: +1 from praise or +3 from correcting against -2 per stressed drill and -3 per stressed morning. Now **praise +2, correct +5, practice +2.5**, against **-1** on each side of the ledger.
- The point is that the post-battle feedback window and skill practice should visibly move the needle, while stress remains a nag rather than something that undoes a week of work.

**Prototype choices to revisit:**
- Buildings are a list, not placed on the map; the base scene doesn't show plots, crew or buildings yet.
- Any food feeds any crew member; there's no preference or nutrition for them.
- Crew creatures don't age, fight or need housing beyond the worker-slot count.
- Capture is only possible against the single arena enemy.
- Only the Well waters on its own besides an assigned waterer; there's no irrigation to build toward.

**Epics:**
1. Farm plot system: plant/grow/harvest 2-3 crop types tied to the Nutrition system's macro/micro categories.
2. Base construction: a minimal build system for 1-2 crafting stations and creature housing, using a simple material-cost/placement flow.
3. Capture system (§7): battle-weaken step (HP/status threshold) + post-capture taming-over-time state reusing the Care/Bond stat systems.
4. Work Suitability system: per-creature suitability ratings for 2-3 job types (e.g., Watering, Kindling, Hauling), job assignment UI, and a work-tick system that produces output scaled by suitability + creature level.
5. Base upkeep pressure: minimal resource consumption/decay to justify continued expeditions.
6. **Playtest checkpoint:** confirm captured creatures feel meaningfully different from the raised "hero" creature, and that assigning jobs based on suitability is legible and worth optimizing.

---

## 6. Phase 5 — World & Expeditions

**Goal:** connect the base/farm loop to the battle/lifecycle loop via exploration.

**Status: epics 1–5 built.** How it's put together:
- The expedition zone *is* a live arena, so combat and capture work in place with no scene switch. The same commander, brain, overlay and capture controller are reused.
- **The clock keeps running out there** (it only pauses for arena sparring), so exploring spends the creature's lifespan. That's the tension GDD §7 asks for.
- Travel costs hours: arriving, each step deeper (`G`), and the walk home, which gets longer the deeper you went.
- Wild creatures come from weighted spawn tables, configured onto a generic prefab from their species: stats scaled by strength × depth × night, plus that form's look, element and skills.
- Loot drops into the base stores on a kill, and scales with depth. Resource nodes are scattered per step and gathered with `H`.
- Day and night swap the spawn table and which nodes appear, and night raises every creature's strength.
- Zones are gated by trainer level, chosen from the base's new World tab.

**Prototype choices to revisit:**
- One wild creature at a time, respawning after a few seconds.
- Depth is a counter, not a place: the zone doesn't visibly change as you push in.
- Zones aren't laid out on a map, and there are no points of interest or hazards yet.
- Being knocked out costs the trip but keeps the loot already gathered.

**World tuning backlog:**
- Thorn Crush was cut from 70 to 45 power, and the Nearby Thicket's day table softened (mostly Bramblets, a weakened Thornling), because a fresh juvenile was being knocked out in about 20 seconds.
- Night in the starter zone is still lethal for a juvenile: a Thornling at depth 2 after dark hits for ~17 Attack. That may be the right kind of danger, but it needs playtesting.
- Wild creature stats come from the species' base stats, so the Thornling fights harder in the world (Attack 10) than the arena's tuned sparring partner (Attack 7).

**Epics:**
1. Single expedition zone (top-down 2D) with a basic difficulty gate.
2. Expedition time-cost tied to `GameClock`, creating the lifespan-vs-exploration tension called out in the GDD.
3. Wild creature encounters feeding into both the Phase 1 combat system and the Phase 4 capture system.
4. Material/loot drops feeding into Phase 4's farm/base resource economy.
5. Day/night world variation (§5.6/§7): separate day and night spawn tables/behavior for wild creatures (night generally harder/more numerous) and day-vs-night resource node availability, both driven by the same intra-day clock as base Fatigue.
6. **Playtest checkpoint:** confirm the "push one more zone vs. preserve remaining lifespan" tension is felt, not just theoretical; confirm day/night creates a real in-the-moment decision during expeditions (stay for night-only loot vs. head back before Fatigue/danger compounds).

---

## 7. Phase 6 — Content, Polish & Balance Pass

Only after Phases 1-5 are each independently working:
1. Expand species/evolution branch count beyond the MVP minimum.
2. Expand food/job/command rosters: more attack commands (Attack Far, Attack Effective, Attack Area), more tactical commands (Switch Target, Close In, Keep Distance), more skills, the full element chart, and skill status effects.
3. Full UI/UX pass (currently debug-quality screens get replaced with real ones) — including making sure the "opacity by design" pieces (compliance roll, evolution reasoning) show *nothing* extra now that the mechanic is proven.
4. Numeric balance pass across compliance formulas, nutrition decay rates, evolution thresholds, work suitability output.
5. Full playtest of a 3+ generation session for pacing.

---

## 8. Leveraging AI Tooling Throughout Development

Findings from tooling research (Unity AI/MCP landscape, as of Sept 2026):

- **Primary dev bridge:** the **official Unity MCP plugin for Claude Code** (first-party, Sept 2026) should be installed from Phase 0 onward — it gives the coding agent direct Editor control (scene/GameObject/component manipulation, console log reads, compile triggers, menu execution), which turns most of the epics above into agent-drivable tasks with tight iterate/verify loops instead of manual Editor babysitting.
- **Fallback tool:** `CoderGamester/mcp-unity` (community, mature, actively maintained) as a supplement if the official plugin lacks a specific capability needed for a given epic — verify its current activity before depending on it for anything load-bearing.
- **Core creature AI package:** **Unity Behavior** (visual behavior-tree package, `com.unity.behavior`) is the right-sized tool for the autonomous combat AI in Phase 1 — hierarchical, debuggable in Play Mode, and integrates cleanly with the custom `CreatureStats`/compliance-roll layer without requiring machine learning.
- **Explicitly not needed for this design:** Unity ML-Agents (full RL toolkit — overkill for authored, tunable rules-based behavior) and Sentis/Inference Engine (on-device trained-model inference — only relevant if a future feature wants a learned model, e.g., a trained "mood predictor," which is out of scope for the current design). Revisit only if a playtest reveals the rules-based creature AI can't produce compelling emergent behavior.
- **Unity AI (in-editor assistant, successor to the now-deprecated Unity Muse)** is a general coding-assistance tool separate from the MCP path — likely redundant once Claude Code + Unity MCP is the primary workflow, but worth a quick trial if the human developer wants in-Editor AI help outside of agent sessions.

---

## 9. Suggested Task-Handoff Format for the Coding Agent

For each epic above, before implementation the agent should be given (or should itself produce and confirm):
1. The relevant GDD section reference(s).
2. Any ScriptableObject/data schema it needs to define or extend.
3. A concrete "done" test: a Play Mode scenario the agent can run and verify via the Unity MCP console/log tools (e.g., "issue Attack command 20 times at Obedience=30 and confirm compliance rate lands roughly in the expected band").
4. Explicit non-goals for that epic (e.g., Phase 1's combat epic explicitly excludes farm/base/evolution) to prevent scope bleed into later phases.
