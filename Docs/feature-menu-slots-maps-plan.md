<!-- run: active -->
<!-- Change the line above to `<!-- run: paused -->` to let a run stop early (the Stop hook respects it). -->

# Feature: Main menu, save slots, and maps north and south

The game opens on a main menu. There are 3 save slots: start a new game in an empty slot (or over
an old one), or continue a game saved in any slot. In play, a pause menu saves and returns to the
main menu. The overworld grows to the north and south, so it's a small grid with loops rather than
a line running east.

Work through the steps top to bottom with `/next-step`. Legend: `- [ ]` todo, `- [x]` done,
`- [!]` blocked (reason on the line; the run skips it and continues).

## Decisions (defaults picked to keep momentum; revisit in playtest)

- **3 slots**, saved as `save-slot1.json` … `save-slot3.json` in `Application.persistentDataPath`.
  The existing `save-slot1.json` simply becomes slot 1, so nothing is lost.
- Each save records when it was written (`savedAtUtc`, a v6 addition; older saves show no time). The
  menu shows each slot's creature name and form, generation, day, trainer level and last saved time.
- **Main menu** (IMGUI, like the rest of the UI for now) is a new `MainMenu` scene and the first scene in
  the build. Each slot card shows:
  - an empty slot: *New game*;
  - a used slot: *Continue*, *New game* (asks to confirm overwriting) and *Delete* (asks to confirm);
  - plus *Continue latest* at the top (the most recently saved slot) and *Quit*.
- **New game** starts a fresh session in that slot and saves at once, so the slot shows as used. The
  game then begins in the Base scene.
- The menu passes its choice to the next session through a static `SessionStart` request (slot +
  new-or-continue). Playing a scene straight from the editor, with no request, keeps today's
  behaviour: slot 1, loaded if it exists.
- **Pause menu** in the Base and World scenes: Esc (when no other menu is open) opens *Resume /
  Save / Save and return to main menu*. The game clock stops while it's open. The base panel's Day
  tab also gets a *Main menu* button. Returning to the menu saves, ends the session and loads
  `MainMenu`. Esc still means "flee" in battle, and there's no pause menu there.
- Tests move from `SaveService.PathOverride` (one file) to `SaveService.DirectoryOverride` (a temp
  folder holding all slots).
- **New maps** make a 2-row loop above and below the current line:

  ```
        Windy Hills ── Highland Ridge
             │               │
  Base ── Meadow ────── Thicket ────── Hollow
                             │            │
                        Murky Marsh ── Sunken Grotto
  ```

  - Windy Hills (N of Meadow): easy, open.
  - Highland Ridge (N of Thicket, E of Hills): medium.
  - Murky Marsh (S of Thicket): medium, night creatures.
  - Sunken Grotto (S of Hollow, E of Marsh): hardest, best loot.
  - They reuse the existing species and items with different mixes, strengths and colours. North/south
    maps are taller than they are wide, so the camera scrolls vertically too.

## Steps

### A. Save slots
- [x] 1. Slot storage: `SaveService.SlotCount` (3), `SlotPath(n)`, `DirectoryOverride` (replaces `PathOverride`; update WorldSceneTests), `SaveData.savedAtUtc` (set on save). `SaveSlots` (pure-ish): `Summary Describe(SaveData)`, `List()` (per slot: empty or summary), `Delete(n)`, `MostRecent()`.
      Done when: EditMode tests: paths per slot under the override, save → List shows it with summary fields, Delete empties it, MostRecent picks the newest savedAtUtc, a save without a timestamp still lists.
- [x] 2. Session per slot: static `SessionStart` request {slot, newGame}; `GameSession.Slot`; Awake honours the request (new game → fresh, saved at once; continue → load that slot; none → slot 1, load if it exists); Save/Load/autosave use the slot's path; `GameSession.ReturnToMainMenu()` saves, destroys the session and loads MainMenu (add `SceneNames.MainMenu`).
      Done when: PlayMode tests: new game in slot 2 → Base loads fresh and slot 2's file exists; continue slot 2 after changing and saving the day → the loaded session has that day; no request → slot 1.

### B. Menus
- [x] 3. `MainMenu` scene (camera + `MainMenu` component, no GameSession), build index 0. `MainMenu` draws the title, *Continue latest*, 3 slot cards (per the Decisions), confirm prompts for overwrite/delete, and *Quit*. Public `StartNew(slot)`, `Continue(slot)` and `Delete(slot)` do the work (tests call them).
      Done when: PlayMode tests: menu lists slots correctly; StartNew(3) → Base with Slot 3; Continue(1) loads slot 1's saved day; Delete(2) empties it. Screenshot checked.
- [x] 4. Pause menu: `PauseMenu` component in Base and World (Esc when no ChoicePrompt is open and none closed this frame; it uses ChoicePrompt). Resume / Save / Save and return to main menu. Clock paused while open. Base panel Day tab: *Main menu* button.
      Done when: PlayMode tests: Esc-equivalent opens it and pauses the clock; Resume unpauses; "return to main menu" writes the slot, destroys the session and lands on MainMenu.

### C. More maps
- [x] 5. Four new `WorldMapDefinition` assets (Hills, Ridge, Marsh, Grotto) wired per the Decisions diagram. Add N/S exits to Meadow, Thicket and Hollow. Register them in ContentRegistry.
      Done when: WorldMapTests pass (every exit has its way back) and a new assertion checks there are north and south exits somewhere; 7 maps registered.
- [x] 6. Walking the grid: PlayMode test Meadow →N→ Hills →E→ Ridge →S→ Thicket →S→ Marsh →E→ Grotto →N→ Hollow, checking the map and arrival edge each hop. Screenshot of a north/south map (camera scrolls vertically).
      Done when: test green, screenshot OK.

### D. Wrap-up
- [x] 7. Update the GDD, architecture-decisions.md, project-plan.md and project memory. Run the full suites.
      Done when: docs updated and everything green.

## Log
- 2026-09-27 step 1: SaveService.SlotCount 3, SlotFileName/SlotPath, and DirectoryOverride (replaces PathOverride; WorldSceneTests now use a temp folder). SaveToFile stamps SaveData.savedAtUtc ("o", UTC). Core/SaveSlots: SlotSummary, Describe (form name via an optional registry, "Egg" for eggs), List (empty / used / unreadable), Delete, MostRecent (untimed saves count as oldest; unreadable skipped). EditMode SaveSlotsTests (8). 205 EditMode / 47 PlayMode green.
- 2026-09-27 step 2: Core/SessionStart (NewGame / Continue / Take / HasRequest). GameSession.Slot; Awake takes the request (a duplicate session copy returns early, so it never consumes it): new game → fresh + Save at once; continue → load that slot; none → slot 1, loaded if it exists (loadOnStart). Save/Load use SlotPath(Slot). ReturnToMainMenu() saves, clears PendingEncounter, destroys the session and loads MainMenu async. Removed the unused GameSession.NewGame(). SceneNames.MainMenu. The base panel shows the slot. PlayMode SessionSlotTests (4; helpers LoadWithNewSession/EndSession are public static). 205 EditMode / 51 PlayMode green.
- 2026-09-27 step 3: Menus/MainMenu (namespace CreatureGame.Menus; IMGUI: title, "Continue latest", 3 slot cards, Quit; overwrite and delete confirmed through ChoicePrompt; Start destroys any leftover session; public StartNew/Continue/Delete/Refresh/Slots; static Describe). Scenes/MainMenu.unity (camera + MainMenu with the ContentRegistry) is build index 0. PlayMode MainMenuTests (4). Screenshot checked (it listed the real slot 1, read-only). 205 EditMode / 55 PlayMode green.
- 2026-09-27 step 4: Menus/PauseMenu (Esc; skipped while a ChoicePrompt is open or one closed this frame; pauses the clock only if it was running, and resumes it on close or OnDisable; Resume / Save (toast "Saved to slot N.") / Save and return to main menu). ChoicePrompt gained LastClosedFrame and ignores keys in the frame it opened (so one Esc can't open and close it). A PauseMenu object is in both Base and World. The base panel's Day tab has a "Main menu" button. 3 PlayMode pause tests. 205 EditMode / 58 PlayMode green.
- 2026-09-27 step 5: Maps/Hills (10×12 half-extents: tall; Sproutle and Bramblet ×0.9), Ridge (12×12; Thornling, Mossback, Bramblet ×1.1), Marsh (12×12; Nightthorn, Mossback, Thornling ×1.15), Grotto (12×12; all DeepHollow species ×1.25, 2–3 chests with 2–3 things each). Enemy strength is baked into each spawn entry (map enemyStrength 1). North/south exits were added to Meadow, Thicket and Hollow. All 7 maps are in the registry; FindProblems clean. WorldMapTests now require 7+ maps and some N and S exits. RunCommand quirk: a `///` doc comment inside the script made compilation fail with an empty log. 205 EditMode / 58 PlayMode green.
- 2026-09-27 step 6: PlayMode WalkingTheGrid test Meadow →N Hills →E Ridge →S Thicket →S Marsh →E Grotto →N Hollow, checking the arrival edge and the drawn state on each map. Screenshot of Windy Hills with the trainer at y=3: the camera follows vertically. 205 EditMode / 59 PlayMode green.
- 2026-09-27 step 7: GDD §7 (map grid diagram) and new §7.1 (main menu, slots, pause), architecture-decisions §5 (slots, DirectoryOverride), project-plan status (play from MainMenu.unity), and project memory updated. The real save-slot1.json was untouched (last written 07:30). Final: 205 EditMode / 59 PlayMode green. Feature complete; its playtest is open.
