# Architecture Decisions

Decisions from [project-plan.md](project-plan.md) §1. Each entry says what we chose and why, plus where the code lives.

All runtime code is in the `CreatureGame` assembly (`Assets/Scripts/CreatureGame.asmdef`), with namespaces matching folders (`CreatureGame.Core`, `CreatureGame.Creatures`, `CreatureGame.Battle`, ...). Edit-mode tests are in `Assets/Tests/EditMode`.

---

## 1. Stats: one `CreatureStats` class

**Decision:** every numeric stat (combat + behavioral) and per-command Mastery lives in one serializable C# class, `CreatureGame.Creatures.CreatureStats`. Systems read and change stats only through its API: `Get`, `Set`, `Add`, `GetMastery`, `AddMastery`.

- Values are floats. Combat stats range 0–999 (MaxHP starts at 1), behavioral stats 0–100, and Mastery 0–100. `Set` clamps values to these ranges.
- The `StatChanged` and `MasteryChanged` events fire on changes made through the API. Inspector edits skip the events, so systems read stats when they need them rather than caching them.
- It is a plain class, not a component, so it can be unit-tested and copied (`Clone`). It can sit inside a MonoBehaviour, a ScriptableObject (species base stats), or save data.
- Stats are Inspector sliders (`[Range]`), which gives Phase 1 its debug sliders for free.

**Deferred:** temporary buffs from food (Phase 2) will probably add a modifier layer (`GetBase` vs `GetEffective`). Elemental affinity isn't a number, so it will be a separate field when needed.

## 2. Content as ScriptableObjects

**Decision:** all authored content inherits from `CreatureGame.Core.GameDefinition`, which provides a stable `Id` (falls back to the asset name) and a `DisplayName`.

- Now: `CommandDefinition` (complexity 0–1, cooldown, icon) and `CreatureSpeciesDefinition` (sprite, base stats, starting commands).
- Later, when their phase starts: `FoodItemDefinition`, `EvolutionBranchDefinition`, `JobDefinition`.
- Create assets via **Assets → Create → Creature Game → ...**, stored under `Assets/ScriptableObjects/<Type>/`.
- **Don't rename an asset whose id is in use** without setting its explicit `id` field first, or existing saves will lose the reference.

## 3. Time: `GameClock`

**Decision:** one `CreatureGame.Core.GameClock` (plain class) owned by a `GameClockDriver` MonoBehaviour that ticks it with `Time.deltaTime`.

- `Day` (int, starts at 1) drives aging. `Hour` (0–24) drives fatigue and day/night.
- `Tick(realSeconds)` respects `Pause()`. `AdvanceHours(hours)` and `AdvanceTo(hour)` ignore pause, for actions that cost time (care activities, sleeping, travelling).
- Events: `HourChanged(hour)` and `DayStarted(day)` fire in order for **every** boundary crossed, even during a long jump, so sleeping behaves the same as waiting. `Advanced(hours)` fires once per tick/advance, for continuous consumers like Fatigue and Fullness.
- Default speed: 1 in-game day = 20 real minutes (configurable on the driver).

**Deferred:** how systems find the clock. Pass it in via inspector reference for now; revisit if wiring gets painful.

## 4. Creature combat AI: C# brain for now, Unity Behavior later

**Decision:** Phase 1 uses a small C# priority brain (`CreatureGame.Battle.CombatBrain`) instead of a Unity Behavior graph.

- Why: Behavior graphs can only be authored in the package's visual editor. Its authoring and node classes are `internal`, so the coding agent can't create or change graphs from code.
- Priorities: follow an obeyed order while it lasts → flee when HP ≤ threshold → fight nearest enemy → idle. A disobeyed command either leaves the creature on its own priorities (ignored) or, on a second roll that falls with Obedience and Loyalty, is swapped for a different known command handed to `CombatBrain.Obey` (rebelled). `BattleCommander` remembers the last obey/rebel for the praise/scold window; the rules are pure functions in `ComplianceCalculator` (`RebelChance`, `FeedbackChange`).
- Moving to Behavior later: each branch (`Fight`, `Flee`, guard, idle) maps directly to a custom Behavior `Action` node. Do the move together with a human in the editor once the AI needs more branches than a priority list handles well.

## 5. Save/load

**Decision (not implemented until Phase 2–3):**

- **Format:** JSON via Newtonsoft (`com.unity.nuget.newtonsoft-json`, already installed). It handles dictionaries, polymorphism and nulls, which Unity's `JsonUtility` doesn't.
- **Separate save data from runtime objects:** one root `SaveData` class made of plain data classes (creature, base, player, evolution chart, clock). Never serialize MonoBehaviours or ScriptableObjects directly.
- **References to content by id:** save data stores `GameDefinition.Id` strings, resolved at load through a content registry that indexes all definitions.
- **Versioning:** `SaveData.version` int from day one. A chain of migration steps upgrades old saves on load.
- **Safe writes:** write to `<slot>.tmp` in `Application.persistentDataPath`, then replace the real file, so a crash mid-save can't corrupt it.
- **When:** autosave on `DayStarted` and on returning to base, plus manual save.
- Phase 3 must test a full generation round-trip explicitly: raise → die → hatch → save → reload.
- **Unity vectors don't go through the serializer.** Newtonsoft loops on `Vector2`'s computed properties, so saved positions are plain `x`/`y` floats with a `[JsonIgnore]` `Vector2` property on top (see `Overworld.WorldState`).
- **Tests never touch the player's saves.** Tests that load real scenes set `SaveService.DirectoryOverride` to a temporary folder first, because a scene's `GameSession` loads (and autosaves) its slot.
- **Save slots:** `save-slot<N>.json` for N = 1–3 (`SaveService.SlotPath`). `Core.SaveSlots` lists and summarises them for the menu. The main menu hands its choice to the next session through `Core.SessionStart` (slot + new/continue), which `GameSession.Awake` takes. With no request (a scene played straight from the editor) it's slot 1, loaded if present. `GameSession.ReturnToMainMenu` saves, destroys the session and loads `MainMenu`, which is build index 0 and holds no session.

## 6. Overworld: one World scene drawn from data

**Decision:** the trainer (`Overworld.PlayerCharacter`) walks the Base scene and a single `World` scene. `WorldMapController` draws whichever `WorldMapDefinition` the session's `TravelPlan` names, so a new map is a data asset, not a new scene.

- **No physics for the overworld.** The trainer moves by transform inside a bounds rect. Exits (`ExitZone`), interactables (`Interactable.NearestTo`) and enemy contact (`EnemyBrain.Touching`) are all plain distance or rect checks. This is simpler to test and avoids gravity and kinematic-trigger quirks.
- **The day's layout is saved data.** `WorldState` holds per-map chests, enemies and beds (`MapState`). `WorldPopulator.Refresh` regenerates a map on a new day, but never while the trainer is on it (a battle return counts as still being on it).
- **Scene hops carry intent on the session:** `GameSession.Travel` (`TravelPlan`: map, arrival edge, return position, arriving home, grace) and `GameSession.PendingEncounter` (the world fight in progress). Both are transient; a restart begins at the base. Loads go through `WorldTravel` using `LoadSceneAsync`.
- **World fights reuse the arena.** `Battle.EncounterBattle` (execution order −50, in `Start`) dresses the arena's opponent as the encountered creature (`WildCreature.Dress`, shared with expeditions), turns off respawn and clock pausing, and routes the result through `BattleSessionLink.LeaveTo`. The outcome rules are pure: `Overworld.EncounterOutcome`.
- **Conditions are battle-time multipliers, never stat changes:** `Care.CreatureConditions` (Sleepy, Injured) and `Care.Wellness` (Refreshed, Early Riser) apply to the copy of the stats built by `CareSystem.BuildBattleStats`.
