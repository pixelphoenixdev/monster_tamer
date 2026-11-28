<!-- run: active -->
<!-- Change the line above to `<!-- run: paused -->` to let a run stop early (the Stop hook respects it). -->

# Feature: Care-stat buffs and debuffs, "good = full" bars, skill-based foraging and hauling, faster sleep, fuelled-drill highlight

Work through the steps top to bottom with `/next-step`. Legend: `- [ ]` todo, `- [x]` done,
`- [!]` blocked (reason on the line; the run skips it and continues).

## Decisions (defaults picked to keep momentum; revisit in playtest)

- **Care stats** are the raised creature's four meters. Each is shown as a **"good" value, where full is
  good**:
  | Stored meter | Shown as | Good value |
  |---|---|---|
  | Fullness | **Fullness** | fullness |
  | Fatigue | **Energy** | 100 − fatigue |
  | Sleepiness | **Rest** | 100 − sleepiness |
  | Stress | **Calm** | 100 − stress |
  HP stays as it is (it already reads full = good). The stored numbers and all existing rules are unchanged;
  only the display and the new conditions use the good values.
- **Condition tiers** from each good value: below 20% → **debuff**; 70% and up → **tier 1 buff**; 90% and
  up → **tier 2 buff** (tiers are cumulative: tier 2 = +10 total). Between 20% and 70% there's no
  condition. Each tier is worth **5 stat points** (`CareRules.careTierPoints`), flat, added to or taken
  from two stats each, in battle only (like the other conditions, never changing the creature's own stats):
  | Meter | Debuff (<20%) | Tier 1 (≥70%) | Tier 2 (≥90%) | Stats |
  |---|---|---|---|---|
  | Fullness | Hungry | Well-fed | Hearty | Attack, MaxHP |
  | Energy | Worn Out | Energetic | Tireless | Stamina, Speed |
  | Rest | Drowsy | Rested | Fully Rested | Defense, Stamina |
  | Calm | Stressed | Calm | Serene | Obedience, Discipline |
  The existing **Sleepy** status (Sleepiness ≥ 70, −25% Atk/Def/Stamina, which drives the bed menu) stays as it
  was; **Drowsy** is the new, separate, deeper debuff at Rest < 20% (Sleepiness > 80).
- Conditions show as badges in the base panel and the world HUD (debuffs in red, buffs in green).
- **All bars read full = good**: the creature's Energy/Rest/Calm meters in the base panel, the HUD, and the
  crew's stress bars (shown as "calm") in the panel and over the crew in the yard.
- **Sleep recovery +25%**: `sleepinessRecoveryPerHourAsleep` 10 → 12.5 (class default and .asset).
- **Fuelled drills**: a training button gets a green highlight when the creature has banked enough of the
  drill's nutrient for its full gain (`GetNutrient ≥ NutrientUse`). A drill that burns no nutrient always
  gets its full gain, so it's always green.
- **Gathering skill** = the crew member's work-suitability rank for the job (1–3).
  - **Foraging** can bring back **any food** in the game; **Hauling** brings **any other item** (materials,
    seeds, potions, rocks, capture balls, crystals).
  - Each food/item gets a **gather tier** (0–3; 0 = never gathered): common (1), good (2), fine (3).
  - Per shift, a gatherer makes `skill` picks. It can only pick things of tier ≤ skill, and a higher skill
    weights the better tiers more heavily: weight = tier^(skill−1). Each pick brings 1–2 at skill 1, 2–3 at
    skill 2, and 3–4 at skill 3. So a higher skill brings more, and better.
  - Starting tiers — foods: Leafy Greens 1, Sweet Berry 1, Rice Ball 2, Meat Chunk 2, Nut Butter 3; items:
    Wood 1, Stone 1, Rock 1, the three seeds 1, Potion 2, Capture Ball 2, Capture Crystal 2, Capture Ball
    Plus 3; Capture Ball Ultra 0 (never gathered).
  - The jobs' old fixed `dailyMaterials`/`dailyFood` are no longer used by Foraging/Hauling and are left in
    place (marked obsolete in their tooltips).

## Steps

- [x] 1. Sleep +25%: `sleepinessRecoveryPerHourAsleep` 12.5 (class and .asset). Fix the tests whose setups assumed 10/h (e.g. the "night that leaves some Sleepiness" case).
      Done when: all suites green; a test asserts a night's recovery uses the new rate.
- [x] 2. Care condition model: `CareMeter` enum, `CareConditions.GoodValue(creature, meter)`, `Tier(value)` (−1/0/1/2), `Name(meter, tier)`, `Stats(meter)`, and `Apply(stats, creature, rules)` wired into `CareSystem.BuildBattleStats`. `CareRules.careTierPoints` 5 plus thresholds 0.2/0.7/0.9 (class and .asset).
      Done when: EditMode tests: tier boundaries (19.9/20/69.9/70/89.9/90), each meter's good-value direction, names, battle stat changes (debuff −5, tier 1 +5, tier 2 +10 on both mapped stats), stacking with Sleepy/Injured, own stats untouched.
- [x] 3. Full = good bars and badges: the base panel meters become Fullness / Energy / Rest / Calm / HP (good values); the crew stress meter becomes calm in the panel and CrewYard; condition badges in the panel and in `WorldHud.Badges` (extend its tests); HUD text uses the good values.
      Done when: EditMode HUD badge tests updated and green; screenshots of the panel and HUD.
- [x] 4. Fuelled-drill highlight: `CareSystem.HasFullFuel(drill)`; green background on the Train tab buttons when true.
      Done when: EditMode tests (enough / not enough / no-nutrient drill); screenshot.
- [x] 5. Gather tiers and the pure gathering roll: `gatherTier` on `FoodItemDefinition` and `ItemDefinition` (set on the assets per Decisions); `Gathering.Roll(pool, skill, rng)` returning (definition, amount) picks per the Decisions.
      Done when: EditMode tests with a seeded rng: pick count = skill, only tiers ≤ skill, amounts in range per skill, higher skill has a higher average tier and total over many rolls, tier-0 never picked, empty pool gives nothing.
- [x] 6. Foraging and Hauling use it: `HomeBase.FinishShift` builds the pool from `ContentRegistry.Foods` (foraging) or `ContentRegistry.Items` (hauling) and rolls with the worker's suitability rank; delivery report and contributions as before.
      Done when: EditMode HomeBase tests: a rank-1 forager brings only tier-1 foods, a rank-3 forager can bring tier-3 food and more of it on average; a hauler brings items (never food); all existing HomeBase tests green (update any that relied on fixed daily output).
- [x] 7. Update the GDD, architecture notes if needed, project-plan and memory; run the full suites.
      Done when: docs updated, everything green.

- [x] 8. Test save isolation (found in step 7): the real save folder was written during PlayMode runs (slot 1 autosaved at 13:38 day 61 00:01; a stray fresh-game slot 2 at 14:05). Add a `[SetUpFixture]` for the PlayMode tests' namespace that points `SaveService.DirectoryOverride` at a temp folder for the **whole run** (and destroys any leftover session at the end); per-test teardowns restore that folder instead of null.
      Done when: a full PlayMode run leaves the real save folder's files and timestamps unchanged.

## Log
- 2026-09-27 step 1: sleepinessRecoveryPerHourAsleep 12.5 (class and .asset). Two night tests now start at 23:00 with 95 Sleepiness so 6h leaves some. New test checks the rate in the class and the asset. 206 EditMode / 59 PlayMode green.
- 2026-09-27 step 2: Care/CareConditions (CareMeter Fullness/Energy/Rest/Calm, GoodValue, Tier, Name, Stats, Active → CareCondition, Apply). CareRules careDebuffBelow 0.2 / careTier1At 0.7 / careTier2At 0.9 / careTierPoints 5 (class and .asset). BuildBattleStats applies them last, as flat points after the Sleepy/Injured/wellness multipliers. Note: a fresh creature (0 fatigue, 0 sleepiness, 0 stress) now starts Tireless, Fully Rested and Serene. The CareSystemTests helper sets middling meters. EditMode CareConditionsTests (16). 222 EditMode / 59 PlayMode green.
- 2026-09-27 step 3: base panel meters are Fullness / Energy / Rest / Calm / HP (good values), with a line of care conditions under them (red debuffs, green buffs, showing affected stats and points). Crew "stress" bars became "calm" (1 − stress) in the panel and in CrewYard. WorldHud: good values in text, WorldHud.BadgeEntries (text, bad) with care conditions appended after Sleepy/Injured/wellness, coloured red or green. HUD tests now use middling meters, plus a new care-badge test. The asleep-at-90 test now expects "Drowsy" too. Base panel screenshot checked. 223 EditMode green (PlayMode unaffected; re-run in step 4).
- 2026-09-27 step 4: CareSystem.HasFullFuel(drill). Train tab buttons get a green background when it's true, the fuel text shows "burns N X (have M)", and a key line explains the green. No screenshot: the panel's tab is private and RunCommand can't use reflection to switch it. 3 EditMode tests. 226 EditMode / 59 PlayMode green.
- 2026-09-27 step 5: gatherTier (0–3, default 0 = never, so new content is opt-in) on ItemDefinition and FoodItemDefinition, with an internal setter for tests. Tiers set on all 16 food/item assets per Decisions. Base/Gathering.Roll(pool, skill, rng): skill picks (merged by kind), reach tier ≤ skill, weight tier^(skill−1), amount skill..skill+1 each. EditMode GatheringTests (10). 236 EditMode green.
- 2026-09-27 step 6: HomeBase.FinishShift uses Gathering.Roll for Hauling and Foraging with the worker's SuitabilityFor(job), from HomeBase.GatherPool(kind) (registry Foods for foraging, Items for hauling). An empty find returns false like idle work. HomeBase.GatherRandom (internal) is seeded by tests. The job's dailyMaterials/dailyFood are marked "no longer used". The Crew tab describes gathering by skill and lists what's within reach. HomeBaseTests: the test registry now has items; two shift tests count Delivered events instead of exact wood; 4 new gathering tests. 240 EditMode / 59 PlayMode green.
- 2026-09-27 step 7: GDD §5.6 (sleep rate, care-condition table, fuelled training) and §8 (skill-based gatherers), project-plan status, and memory updated. The final check found the real save folder had been written by test runs (see step 8). Stray slot 2 moved to the scratchpad (stray-test-save-slot2.json); slot 1 backed up there before any fix.
- 2026-09-27 step 8: Tests/PlayMode/SaveIsolation ([SetUpFixture] in CreatureGame.Tests) sets DirectoryOverride to a temp folder for the whole run and destroys any leftover session at the end. The three scene-test classes restore SaveIsolation.Directory, never null. Three full PlayMode runs left save-slot1.json untouched (still 1:38:13 PM). Also found: back-to-back PlayMode runs without a domain reload run 0 tests, so TestRunHelper now reports EMPTY and the skill says to reload and rerun. Final: 240 EditMode / 59 PlayMode green.
