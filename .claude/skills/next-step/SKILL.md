---
name: next-step
description: Implement, test and check off the next unchecked step of the active feature plan in Docs/feature-*-plan.md, then continue to the following step. Use when the user says "/next-step", "continue the plan", or "work through the plan".
---

# Next step of the feature plan

You are running unattended, possibly for hours. The plan file is your memory: re-read it at the
start of every step, because earlier conversation may have been compacted away.

## 0. Orient
1. Find the active plan: the newest `Docs/feature-*-plan.md`. Read all of it, including Decisions and Log.
2. Pick the **first** `- [ ]` step. If none remain, run the full suites once more, write a final
   Log entry and stop.
3. Read the code the step touches before changing anything. Match the surrounding style: summary
   comments that say *why*, tunables in the rules ScriptableObjects, pure logic in plain C# classes
   so it can be EditMode-tested, and MonoBehaviours kept thin.

## 1. Implement
- **Exit Play Mode before editing scripts.** Recompiling during Play wipes the session.
- Write the code **and** the tests named in the step's "Done when".
- Keep to the step's scope. If something else needs doing, add it as a new `- [ ]` step in the
  right place in the plan rather than doing it now.
- Never ask the user. When something is ambiguous, pick the sensible default, apply it, and add a
  line under **Decisions** in the plan.
- Scene/asset work goes through `Unity_RunCommand` with direct API calls (no `System.Reflection`).
  Set floats with `floatValue`. Wire scene references to scene instances, not prefab assets. Write
  `.asset` files with `[IO.File]::WriteAllText` and `UTF8Encoding($false)`. When a ScriptableObject
  default changes, update the existing `.asset` too.
- Anything that must survive a reload (timers, wake conditions, flags) goes on saved model data,
  never in a private field of a system.

## 2. Compile
1. Trigger `AssetDatabase.Refresh()` + `UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation()`
   (fully qualified) via Unity_RunCommand. (Unity may already be compiling on its own after file
   edits. If RunCommand fails with "Could not find type ...EntryPoint", that's why: just wait.)
2. Run `powershell -File .claude/scripts/wait-compile.ps1`. It waits until the assemblies are newer
   than the newest source file. On TIMEOUT, read `Unity_GetConsoleLogs` (errors) and fix them.
3. If the bridge reports "Unity not detected" for more than 5 minutes, compile offline with Unity's
   bundled Roslyn (see project memory) to keep fixing errors. If you then still can't get test
   results, set the plan's marker to `<!-- run: paused -->`, log that the editor needs focus, and stop.

## 3. Test
1. Make sure `EditorApplication.isPlaying` is false.
2. Run EditMode tests via `TestRunHelper.RunEditMode()` (from step 1 of the plan; before it exists,
   use `TestRunnerApi` directly), wait, then read `TestSummary-EditMode.txt`.
3. Run PlayMode tests the same way (`TestSummary-PlayMode.txt`, or
   `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Creature\TestResults.xml`). Set
   `Application.runInBackground = true` first. Delete `save-slot1.json` beforehand if a test needs
   a fresh run.
   Wait with `powershell -File .claude/scripts/wait-tests.ps1 -Mode EditMode` (or `-Mode PlayMode`).
   A summary starting `EMPTY` means no tests ran (back-to-back PlayMode runs do this): call
   `EditorUtility.RequestScriptReload()`, wait ~30s, and run again. Never count an empty run as green.
4. For visual steps, also check a `Unity_Camera_Capture` / scene capture.
5. **Everything must pass, old and new tests alike.** Fix and re-run. After 3 honest attempts at
   the same failure, mark the step `- [!] ... (BLOCKED: <short reason>)`, note what you tried in
   the Log, revert or neutralise half-done changes so the build stays green, and move on.

## 4. Record
1. Change the step's `- [ ]` to `- [x]`.
2. Add a Log line: `- <date> step N: <what was done>; <E> EditMode / <P> PlayMode green; <notable decisions>`.
3. If you learned a new Unity/MCP quirk, add it to the project memory file.

## 5. Continue
Go straight back to **0. Orient** for the next step. Don't stop to summarise or ask whether to
continue. The Stop hook sends you back if unchecked steps remain.
