# Feature: Overworld exploration, roaming enemies, sleepiness & beds

<!-- run: active -->
<!-- Change the line above to `<!-- run: paused -->` to let a run stop early (the Stop hook respects it). -->

The human trainer walks around the base and a set of connected world maps. Maps hold random
treasure chests, roaming enemies that charge on sight, and beds. Touching an enemy starts a
battle; winning returns you to the same spot, losing sends you home poorer and hurt. The creature
no longer passes out by itself: a separate Sleepiness meter makes it Sleepy, and the player puts
it to bed.

Work through the steps top to bottom with `/next-step`. Legend: `- [ ]` todo, `- [x]` done,
`- [!]` blocked (reason on the line; the run skips it and continues).

## Decisions (defaults picked to keep momentum; revisit in playtest)

- **Injured** = −30% on every combat stat (MaxHP, Stamina, Attack, Defense, Speed) in battle. It is
  a modifier like a buff, not a permanent loss. It heals on waking from a completed *sleep until morning* or *sleep until refreshed* (not a nap).
- **Sleepy** = −25% Attack, Defense and Stamina in battle. Sleepy starts at Sleepiness ≥ 70 and
  ends when Sleepiness drops below 70.
- **Losing** a world battle: coins → 0, Loyalty −50, Injured, HP left at the knockout fraction,
  back to the Base scene.
- **Winning** a world battle: normal battle XP plus the enemy's `WildSpawn` loot/food, the enemy is
  marked defeated for the day, back to the same map at the position the fight started.
- **Catching** the enemy in a world fight ends the fight like a win (the enemy is off the map for the
  day, battle XP only), with no loot, since the creature itself is the prize.
- Winning also gives `LifecycleRules.xpPerWorldWin` (15) on top of the usual `xpPerBattle` (10).
  Every world fight, won or lost, still counts toward battles fought and the usual battle XP, as before.
- The creature **follows the trainer** in the world. An egg stays home, and while the creature is an
  egg (or asleep) enemies won't chase: there's nothing to fight with.
- **Esc out of a world battle** = flee: back to the map at the same spot, the enemy stays, and the
  player gets 2s of grace before it can touch them again.
- **Bed menu** (base and world beds): interacting with a bed always opens a menu, showing only
  the options available right now:
  - **Sleep until morning**: only when Sleepy and it's night before 02:00 (from `bedtimeHour` 19:00
    to 02:00). Sleeps until **05:00** (`CareRules.wakeHour` = 5).
  - **Sleep until refreshed**: only when Sleepiness ≥ 50. Sleeps until Sleepiness hits 0, whatever
    the time. The length is worked out up front (`Sleepiness / sleepinessRecoveryPerHourAsleep`)
    and stored in `SleepUntilHour`, so it survives a reload.
  - **Nap (2h)**: always available. Takes off `napHours × sleepinessRecoveryPerHourAsleep` Sleepiness.
  - **Cancel**: always available.
  - Consequence: a Sleepy creature after 02:00 (or in the daytime) gets Refreshed/Nap/Cancel only.
    A non-sleepy creature under 50 Sleepiness gets Nap/Cancel only.
- **Wake-up buffs** are named, timed *wellness effects* (4 game hours, saved on the creature). A new
  one of the same kind replaces the old; different kinds stack multiplicatively.
  - **Refreshed** (on waking from *sleep until refreshed*): +5% max Stamina, Stamina regen, HP
    regen and training effectiveness.
  - **Early Riser** (on waking from *sleep until morning*, only if Sleepiness is 0 at wake-up):
    +10% training effectiveness, +20% Stamina regen, HP regen and Fatigue regen, +10% max HP and
    max Stamina.
  - "Stamina regen" = `Combatant.staminaRegenPerSecond` in battle. "HP regen" = out-of-battle HP
    recovery (`hpRecoveryPerHourAsleep`; there is no in-battle HP regen). "Fatigue regen" = both
    Fatigue recovery rates (asleep and awake at base). "Training effectiveness" multiplies drill gains
    in `CareSystem.Train`.
- Fatigue stays (training penalty, stamina cap) but **no longer makes the creature collapse asleep**.
- Maps are data (`WorldMapDefinition`) rendered by **one `World` scene**. Exits are trigger strips on
  map edges, and crossing one shows a short "Travelling to X" screen. The Base gets one exit to the
  first map.
- A map's chests, enemies and beds regenerate when a new day has started since it was last
  generated **and** the player isn't on that map. Otherwise the old ones stay until the player leaves.
- The World tab's zone buttons are removed from the base panel. "Spar in the arena" moves to the
  Day tab. The old Expedition scene and zone assets stay in the project, unused, for now.
- The trainer moves by **transform, not physics** (no Rigidbody2D). Enemy contact, exits, chests
  and beds all use plain distance or rect checks against `PlayerCharacter.Current`. This is
  simpler, easy to test, and avoids gravity and kinematic-trigger quirks.
- The world clock keeps running (no pause) during world battles, like expeditions.
- Save version goes to **6** in step 2. Later steps only add fields with safe defaults to v6.

## Steps

### Tooling
- [x] 1. Test runner helper: `Assets/Editor/TestRunHelper.cs` (editor-only asmdef referencing the game + TestRunner) with static `RunEditMode()` / `RunPlayMode()` that use `TestRunnerApi` and write `TestSummary-<mode>.txt` (passed/failed/names of failures) to the project root.
      Done when: calling it via Unity_RunCommand writes summaries showing the current 131 EditMode / 21 PlayMode passing.

### A. Sleepiness, beds, conditions (pure logic first)
- [x] 2. `Sleepiness` meter (0–100) on `CreatureState` + `CreatureSave`; `CareRules` gains `sleepinessPerHourAwake`, `sleepinessRecoveryPerHourAsleep`, `sleepyThreshold` (70); `wakeHour` → 5 (update the CareRules .asset too). Save version 6.
      Done when: EditMode save round-trip test covers Sleepiness; a v5 save still loads (Sleepiness 0).
- [x] 3. `CareSystem`: Sleepiness rises while awake and falls while asleep. `IsSleepy` fires one Notice on becoming sleepy. **Remove the fatigue collapse** and adjust tests that expected it. The `SleepUntilHour == 0` path is dropped.
      Done when: new tests: meter rises/falls, sleepy notice once, fatigue 100 no longer sleeps; all EditMode green.
- [x] 4. Bed rules: `enum BedOption { UntilMorning, UntilRefreshed, Nap }`, `CareSystem.BedOptions()` (availability per Decisions), and `CareSystem.Sleep(BedOption)` (fails if the option isn't available). The refreshed sleep's length is computed up front into `SleepUntilHour`, and the saved sleep kind (`CreatureState.SleepKind`) tells what the wake-up should do. The debug panel's "Put to bed" becomes one button per available option.
      Done when: tests: availability at 18:00 / 19:00 / 01:59 / 02:00 / 04:00 with sleepy and not-sleepy creatures, Sleepiness 49 vs 50; morning sleep wakes at 05:00 across midnight; refreshed sleep ends at Sleepiness 0 (incl. across a save/load mid-sleep); nap reduction amount.
- [x] 4b. Wellness effects: `WellnessEffect {kind, expiresAtHour}` list on `CreatureState` (saved), magnitudes in `CareRules` (refreshed 5%, early riser 10/20/10%, 4h). Pure `Wellness.Multiplier(state, now, WellnessStat)` for MaxHP, MaxStamina, StaminaRegen, HpRegen, FatigueRegen, Training. Waking from UntilRefreshed grants Refreshed; waking from UntilMorning grants Early Riser only if Sleepiness is 0. Wired into `CareSystem.Train` (training), `PassTime` (HP and Fatigue recovery), `BattleSessionLink.ApplyCreature` (stamina regen via a new `Combatant.StaminaRegenMultiplier`). The max HP/Stamina boosts are applied in step 5's `CreatureConditions` pass. Expired effects are removed with a Notice, like food buffs. Shown in the base panel's creature readout.
      Done when: tests for each grant rule (incl. no Early Riser when Sleepiness > 0 at 05:00), expiry after 4h, each multiplier applied at its hook point, replace-same-kind, save round-trip.
- [x] 5. Conditions: `CreatureState.IsInjured` (saved) and a pure `CreatureConditions.Apply(stats, state, care)` giving −25% Atk/Def/Stamina when sleepy and −30% all combat stats when injured (they stack multiplicatively), plus the wellness max HP/Stamina boosts from step 4b. Waking from UntilMorning or UntilRefreshed clears Injured (a nap doesn't). `BattleSessionLink.ApplyCreature` uses it.
      Done when: tests for each modifier, stacking, heal-on-sleep, save round-trip.

### B. The human trainer at the base
- [x] 6. `PlayerCharacter`: WASD/arrows movement (Input System), Rigidbody2D, clamped to scene bounds, placeholder sprite, public `Move(Vector2 dir, float dt)` for tests. Camera follows. Added to the Base scene. Creature avatar and everything else unchanged.
      Done when: PlayMode test moves the player via `Move` and checks the bounds clamp; Base scene capture shows the trainer.
- [x] 7. Interaction: `IInteractable` + `PlayerInteractor` (E, nearest in range, on-screen prompt) and a Yes/No `ConfirmPrompt`. A `ChoicePrompt` (list of labelled buttons + Cancel, number-key shortcuts). The `Bed` interactable opens it with `CareSystem.BedOptions()` and calls `Sleep(choice)`. Put a Bed in the Base at the existing creature bed spot.
      Done when: PlayMode tests: the bed menu shows exactly the available options for a sleepy-at-22:00 creature (all four) and a rested-at-noon one (Nap, Cancel); choosing each option sleeps correctly; Cancel changes nothing.
- [x] 8. Base panel: remove the World tab zone buttons, move "Spar in the arena" to the Day tab, and show Sleepiness / Sleepy / Injured in the creature readout.
      Done when: compiles, EditMode + PlayMode green, capture of the panel shows the new readout.

### C. World maps (data + daily population)
- [x] 9. `WorldMapDefinition` (GameDefinition): display name, half extents, ground colour, exits (edge N/E/S/W, target map id or "Base", target entry edge), enemy table (`List<WildSpawn>`), chest loot table (weighted `ItemAmount` entries), chest count range, enemy count range, bed chance. `ContentRegistry.Maps`. Create 3 map assets (Meadow ↔ Thicket ↔ Hollow, Meadow ↔ Base), reusing the existing zones' species and items.
      Done when: EditMode test: every exit has a matching reverse exit and all referenced content resolves.
- [x] 10. `WorldState` (per map: generatedDay, chests {id, pos, loot, opened}, enemies {id, pos, speciesId, strength, defeated}, beds {pos}) + `WorldPopulator.Refresh(map, state, day, rng, playerOnThisMap)`. Saved in `SaveData` (v6 field, empty default).
      Done when: seeded-rng tests: same day doesn't regenerate, a new day regenerates only when the player is off the map, and positions stay in bounds. Save round-trip.

### D. The World scene
- [x] 11. `World` scene + `SceneNames.World` + build settings. `WorldMapController` reads `GameSession.CurrentMapId` / entry edge, refreshes via `WorldPopulator`, builds ground, bounds, exit strips, chests, enemies and beds from `WorldState`, and places the player at the entry. The Base exit strip loads World at Meadow.
      Done when: PlayMode test loads World for a map and finds the expected numbers of chests/enemies/beds; capture looks right.
- [x] 12. Exits: entering an exit strip shows a short "Travelling to X…" screen (fade + label), then loads the target map (or Base) at the matching entry edge. `GameSession` tracks the current map, and Care.AtBase stays correct.
      Done when: PlayMode test walks through Base → Meadow → Thicket → Meadow → Base, checking the map id and player position each time.
- [x] 13. Chests: `Chest` interactable grants its rolled loot to `Base.Stock`, marks it opened in WorldState and shows a notice. Opened chests look open and give nothing again. Beds in the world reuse `Bed`.
      Done when: PlayMode test opens a chest, checks stock and the opened state, and a second open gives nothing.
- [x] 14. Enemies: pure `EnemyBrain` (Roam → Charge when the player is within aggro radius, back to Roam past a leash radius). An `OverworldEnemy` MonoBehaviour moves it and detects touching the player.
      Done when: EditMode tests for the brain's transitions; PlayMode test shows an enemy charging a nearby player.

### E. Battles from the overworld
- [x] 15. Handoff: touching an enemy stores `GameSession.PendingEncounter` {mapId, enemyId, spawn, strength, returnPosition} and loads BattleArena. The arena spawns that enemy (species, strength, loot) instead of its default opponent, and doesn't pause the clock for world fights.
      Done when: PlayMode test: with a PendingEncounter set, the arena's opponent has the encounter's species and scaled stats.
- [x] 16. Outcomes: pure `EncounterOutcome.ApplyWin/ApplyLoss/ApplyFlee`. Win → XP, loot, enemy defeated, return to World at returnPosition. Loss → coins 0, Loyalty −50, Injured, go to Base. Flee → return with grace time. `BattleSessionLink.Leave` routes on the result.
      Done when: EditMode tests for each outcome's effects; PlayMode test forces a win (enemy HP 0) and a loss, checking the destination scene, position and penalties.
- [x] 17. Companion: the raised creature follows the trainer around the World (visual only, sleepy/injured tint and "Zzz" like the base avatar).
      Done when: capture shows it following; PlayMode green.

### F. Wrap-up
- [x] 18. World HUD: map name, clock, Sleepy/Injured badges, notices, interact prompt.
      Done when: capture shows the HUD on a world map; all tests green.
- [x] 19. End-to-end PlayMode test: Base → Meadow → open chest → touch enemy → forced win → back at the same spot with the enemy gone → touch another → forced loss → at Base with the penalties applied. Then update the GDD, project-plan.md, architecture-decisions.md and project memory.
      Done when: the E2E test passes, the full EditMode + PlayMode suites pass, and the docs are updated.

## Log
- 2026-09-27 step 1: Assets/Editor/TestRunHelper.cs + CreatureGame.Editor asmdef (menu "Creature Game/Tests", callbacks re-registered on every domain load, mode kept in SessionState). The summary file reads RUNNING until done. 131 EditMode / 21 PlayMode green. EditMode takes ~10s, PlayMode ~1–2 min.
- 2026-09-27 step 2: CreatureState.Sleepiness (0–100, reset on egg), CreatureSave.sleepiness, save v6. CareRules: sleepinessPerHourAwake 4.5, sleepinessRecoveryPerHourAsleep 10, sleepyThreshold 70, wakeHour 5 (class default and .asset). Nothing drives the meter yet (step 3). 132 EditMode / 21 PlayMode green. Note: editing files can trigger Unity's own recompile, so a RunCommand sent right after may fail with "Could not find type ...RunCommandMacroEvaluatorEntryPoint". Wait ~30s and retry.
- 2026-09-27 step 3: CareSystem.IsSleepy; Sleepiness rises while awake (home or away) and falls asleep; one "getting sleepy" Notice on crossing the threshold. Fatigue collapse removed (collapseStress field dropped; collapseFatigue kept only as the training-penalty ceiling). A sleep with SleepUntilHour 0 (old collapse saves) now ends at once. Replaced the 2 collapse tests with 4 sleepiness tests. 134 EditMode / 21 PlayMode green.
- 2026-09-27 step 4: BedOption enum (Creatures namespace, doubles as the saved CreatureState.SleepKind), CareSystem.BedOptions() / HoursOf() / Sleep(option). PutToBed removed. CareRules.lastMorningSleepHour 2 and refreshedSleepMinimum 50 (class and .asset). WakeUp is idempotent and zeroes Sleepiness after UntilRefreshed. sleepKind saved as a string (null → Nap). The debug panel's Day tab shows one button per available option. 148 EditMode / 21 PlayMode green.
- 2026-09-27 step 4b: WellnessKind / WellnessStat / WellnessEffect (Creatures), CreatureState wellness list (AddWellness replaces the same kind, HasWellness, RemoveExpiredWellness), saved as WellnessSave. Care/Wellness.cs has Boost() and Multiplier(). Tunables are in CareRules (class and .asset). WakeUp() grants Refreshed / Early Riser and returns it: Sleep() appends it to its message, and a sleep resumed after a reload fires a Notice. A transient `sleepingThrough` flag stops PassTime waking the creature inside Sleep()'s own advance. Hooks: Train (Training), PassTime (HpRegen asleep, FatigueRegen asleep and at base), Combatant.StaminaRegenMultiplier set in BattleSessionLink.ApplyCreature. Base panel lists active effects. 163 EditMode / 22 PlayMode green.
- 2026-09-27 step 5: CreatureState.IsInjured (saved). CareRules sleepyPenalty 0.25 / injuredPenalty 0.3. Care/CreatureConditions.Apply (pure). CareSystem.BuildBattleStats() = food buffs + conditions + wellness max HP/Stamina; BattleSessionLink uses it. WakeUp from UntilMorning / UntilRefreshed clears Injured. Added .claude/scripts/wait-compile.ps1 and wait-tests.ps1, and the skill now uses them. 171 EditMode / 22 PlayMode green.
- 2026-09-27 step 6: Scripts/Overworld/ (namespace CreatureGame.Overworld): PlayerCharacter (WASD/arrows, Move/PlaceAt/SetBounds, static Current, InputEnabled, Facing) and CameraFollow (pure Frame(); centres areas smaller than the view). Base scene: "Trainer" (tan square body + head, order 11–12) at (0,−1.5), bounds ±(7.5,4.5); Main Camera has CameraFollow on it. New PlayMode OverworldTests.cs. 171 EditMode / 27 PlayMode green. Note: Unity_SceneView_Capture2DScene worldX/worldY is the bottom-left corner, not the centre.
- 2026-09-27 step 7: Overworld/Interactable (abstract, static All, NearestTo), PlayerInteractor (E, hint over the target, TryInteract), ChoicePrompt (static Show/Choose/Cancel, lazily created, digits pick and Esc cancels, holds trainer input while open), Toast (lazily created, Last kept for tests), Bed (menu from BedOptions, overridable Care for tests, static LabelFor also used by the base panel). Base: Bed component on Yard/Bed, PlayerInteractor on Trainer. 171 EditMode / 34 PlayMode green.
- 2026-09-27 step 8: BaseDebugPanel: Tab.World and DrawWorld removed; "Spar in the arena" is now in the Day tab under the bed shortcuts. Status line tags Sleepy / Injured, and there's a "Sleepy" meter for Sleepiness (a longer label wrapped). Checked with a Play Mode screenshot via ScreenCapture.CaptureScreenshot (IMGUI shows in it). wait-compile.ps1 now compares against the newest CreatureGame*.dll, because Unity skips rebuilding dependent assemblies when the public API doesn't change. 171 EditMode / 34 PlayMode green.
- 2026-09-27 step 9: Overworld/WorldMapDefinition (MapEdge, MapExit where target null = Base, ChestLoot {GameDefinition goods, min, max, weight} so food works as loot, enemy/chest counts as Vector2Int, bedChance) and WorldMapChecks.FindProblems. ContentRegistry.maps/Maps (included in id lookup). Assets in ScriptableObjects/Maps: Meadow (West→Base, East→Thicket; NearbyThicket day spawns ×0.85), Thicket (NearbyThicket day+night, one entry per species), Hollow (DeepHollow day+night; dead end). Enemy entries were copied with SerializedProperty.boxedValue. The Base's exit will go to Meadow's West edge. EditMode WorldMapTests.cs. 175 EditMode / 34 PlayMode green.
- 2026-09-27 step 10: Overworld/WorldState (maps → MapState {generatedDay, chests, enemies, beds}). Positions are stored as x/y floats with [JsonIgnore] Vector2 helpers, because Newtonsoft loops on Vector2. WorldPopulator.Refresh (never generated → always; otherwise only on a new day with the trainer off the map) and Generate (System.Random, 2-unit edge margin, 1.5 spacing, weighted picks, ids "<map>-d<day>-chest<i>"/"-enemy<i>", enemy keeps spawnIndex and strength × map.EnemyStrength). SaveData.world (deep-copied on Capture). Restore takes an optional world. GameSession.World is saved and loaded. EditMode WorldPopulatorTests.cs. 182 EditMode / 34 PlayMode green.
- 2026-09-27 step 11: SceneNames.World. Scenes/World.unity copied from Base, keeping Main Camera (with CameraFollow), Global Light 2D, GameSession and Trainer, plus a new "World" root with WorldMapController and Ground. Added to build settings. WorldMapController (static Current; resolves map from session.Travel.MapId or falls back to Meadow; Refresh with trainerOnThisMap = returning from battle; draws exits, chests, enemies and beds as placeholder sprites; places the trainer at the arrival edge or the return position). Overworld/WorldTravel (TravelPlan on GameSession.Travel; GoTo / ReturnTo / GoHome via LoadSceneAsync; Departing event) and ExitZone (rect check against the trainer; static OnEdge gives the gap rect and arrival spot; homeGate puts arriving trainers at its arrival point). Base: "Gate" ExitZone on the East edge → Meadow West, homeGate. SaveService.PathOverride keeps scene tests off the real save. PlayMode WorldSceneTests.cs. 182 EditMode / 36 PlayMode green.
- 2026-09-27 step 12: Overworld/TravelScreen (lazily created, DontDestroyOnLoad, full-screen "Travelling to X…" that holds 0.35s after the new scene loads, then fades; static Showing for tests). WorldTravel shows it on GoTo/GoHome, but not on a battle return. Walk-through PlayMode test Base → Meadow → Thicket → Meadow → Base checks arrival positions, Care.AtBase and the travel label. The scene-test helpers (WaitForMap, WaitForBase, StepInto) are public static in WorldSceneTests for reuse. 182 EditMode / 37 PlayMode green.
- 2026-09-27 step 13: Overworld/Chest (Interactable; static Open(chest, stock, resolve) empties it once into Base.Stock and skips loot ids that no longer resolve; not interactable once opened; turns dark when open; toast "Found …" / "It's empty."). WorldMapController.SpawnChest sets it up with session.Base.Stock and a ContentRegistry resolver. World beds were already Bed components (step 11). PlayMode chest test. 182 EditMode / 38 PlayMode green.
- 2026-09-27 step 14: Overworld/EnemyBrain (pure; Roam near home within RoamRadius 2.5 at 1.2/s with pauses; Charge at 4.6/s, faster than the trainer's 4, once within AggroRadius 3.5; gives up past LeashRadius 6.5; Touching within 0.6) and OverworldEnemy (drives the brain; writes its position back to EnemyState; Touched fires once; IgnoreTrainerUntil grace; static FreezeAll for tests; "!" over it while charging). WorldMapController adds these to enemies, relays WorldMapController.EnemyTouched, and gives a 1.5s arrival grace. WorldPopulator keeps enemies ≥4.5 from all four entrance arrival spots (24 placement attempts). WorldSceneTests freeze enemies. EditMode EnemyBrainTests plus 2 PlayMode enemy tests. 189 EditMode / 40 PlayMode green.
- 2026-09-27 step 15: Overworld/Encounter (mapId, enemyId, speciesId, spawnIndex, strength, returnPosition) on GameSession.PendingEncounter. WorldMapController starts one on the first enemy touch via WorldTravel.StartBattle (TravelScreen.ShowMessage "A wild X attacks!", LoadSceneAsync BattleArena). Battle/WildCreature.Dress is shared with ExpeditionController. Battle/EncounterBattle in BattleArena's "Battle" object (Start at execution order −50, so after the fighters' Awake and before the link's Start) dresses the director's Enemy and turns off RespawnEnemy, PauseClockWhileHere and ChargeBattleTime. New ArenaDirector.RespawnEnemy/Enemy/EnemySpawnPoint; BattleSessionLink PauseClockWhileHere/ChargeBattleTime properties. PlayMode test drives the real touch path. 189 EditMode / 41 PlayMode green.
- 2026-09-27 step 16: Overworld/EncounterOutcome (BattleOutcome Won/Lost/Fled/Captured; ApplyWin marks defeated, pays spawn loot, rolls food and gives xpPerWorldWin; ApplyCaptured; ApplyLoss sets coins to 0 via the new HomeBase.LoseAllCoins, takes CareRules.worldLossLoyalty 50 and sets Injured). EncounterBattle now decides Won on enemy death and Captured on the new CaptureController.Captured event (ReviveAfterCapture off: the caught creature is deactivated), leaves after 1.5s, and settles through the new BattleSessionLink.LeaveTo hook (knocked out → Lost, else decided ?? Fled). Win/catch/flee → WorldTravel.ReturnTo(map, returnPosition); loss → GoHome. Flee sets TravelPlan.GraceSeconds 2, and WorldMapController uses max(arrival grace, plan grace). Toast now survives scene loads (DontDestroyOnLoad). EditMode EncounterOutcomeTests plus PlayMode forced win, loss and flee. 194 EditMode / 44 PlayMode green.
- 2026-09-27 step 17: Base/CreatureLook.Apply (form sprite/colour/size, dimmed asleep, reddish injured) is shared by BaseCreatureAvatar and the new Overworld/CompanionFollower (keeps within 1.1 of the trainer at 5/s; hidden while an egg; "Zzz" while asleep; SnapTo on arrival). World scene has a "Companion" object wired to WorldMapController.companion. OverworldEnemy.CreatureCanFight: enemies won't chase while the creature is an egg, asleep or dead. 2 PlayMode tests (follows; egg means no fight). 194 EditMode / 46 PlayMode green.
- 2026-09-27 step 18: Overworld/WorldHud on the World scene's "World" object: map name, day and time (night tag), HP / Sleepiness / Fatigue, badges (static Badges(): Asleep or Sleepy, Injured, wellness effects with hours left), coins, the last 3 care Notices (also toasted) and control hints. The box sizes to its lines. Interact prompts come from PlayerInteractor. Screenshot checked. EditMode WorldHudTests. 197 EditMode / 46 PlayMode green.
- 2026-09-27 step 19: end-to-end PlayMode test: Base gate → Meadow → open a chest → caught and win (back at the same spot, enemy gone, chest still open) → caught by another and lose (at Base, coins 0, Loyalty 80→30, Injured) → sleep until refreshed in the yard bed (injury mended). Updated the GDD (§5.6 sleep/beds/wellness, §7 walking the world), architecture-decisions.md (§5 notes, new §6 Overworld), project-plan.md status, and project memory. The real save file wasn't touched during the run (last written 07:30, before it started). Final: 197 EditMode / 47 PlayMode green. Feature complete; its playtest is open.
