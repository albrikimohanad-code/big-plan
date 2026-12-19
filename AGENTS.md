# Workspace Engineering Rules (`big plan`)

**Stack:** Unity `6000.7.0f1`, URP `17.7.0` (`PC_RPAsset`), Input System `6.7.0` (`activeInputHandler: 1`), uGUI `2.7.0`, `com.unity.pipeline` `1.0.1`, `big plan.slnx` (`WorldFoundation.Kernel`, `WorldFoundation.Runtime`, `WorldFoundation.Editor`). **Git repo (`main`):** create a clean checkpoint commit before risky refactors or deletions, and verify zero references first.

## 1. Mandatory Orientation & Token-Frugality
1. **Orient before editing:** Read `Documentation/Architecture/13_Architecture_Summary.md` and the relevant entries in `07_Script_Reference.md` (plus `10_Technical_Debt.md` / `11_System_Status.md` for known hazards) before touching code, scenes, or assets.
2. **Never read giant files raw:** NEVER call `read_file` on `.unity` / `.prefab` / `.asset` YAML >200 lines (e.g., `Sandyan.unity` 49.7 MB, `Greybox_Playground.unity`, `WorldFoundation.unity`) or multi-thousand-line Kernel files (`SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SurvivalSocialDecisions.cs`) end-to-end.
3. **Query first, read <=150 lines:** Locate exact lines via `Select-String`, `unity.exe` CLI, or `.agents/skills/token-frugal-unity-inspector/scripts/*.ps1`, then call `read_file` with `StartLine`/`EndLine` <=150 lines. Never re-read unchanged line ranges.
4. **Evaluate before implementing (No Blind Execution):** For any new feature, gameplay redesign, or multi-part change request, evaluate and report briefly **before editing files**:
   - **Scope & phase fit:** Classify as **Active Bug** (fix now), **Small Safe Improvement** (safe now), or **Later-Phase Feature** (defer when dependent systems—e.g., Phase 4 multi-village/alarm nodes or Phase 5 specialist skills/enemy archetypes—do not exist yet).
   - **Conflict & invariant check:** Verify zero conflicts with `Core.Simulation` purity, `InputSystem_Actions`, `Phase2/3SmokeChecks` constants, performance budgets, and manual scene edits (`Whitebox_Village01.unity`).
   - **Push back honestly:** When a request is premature, overly complex, or conflicts with the architecture, recommend deferring or proposing a leaner alternative and wait for confirmation before editing.

## 2. Zero-Tolerance Anti-Bloat & Verified Deletion
When modifying or refactoring any subsystem, purge dead weight in the same pass—do NOT leave legacy fallbacks, unused wrappers, or "kept for later" clutter:
1. **Zero dead code:** Delete unreachable methods/types, unused fields/duplications (e.g., dead `SocialHabitatState` resource/ownership arrays, `HabitatState.Quests`), and commented-out code blocks. Keep comments accurate to code (no false "zero GC" / size claims).
2. **Zero unverified deletions:** Before deleting any file, asset, or symbol, verify zero active callers/references across ALL of:
   - C# callers in `Assets/` and `Tests/` (`Audit-CSharpZeroCallers.ps1` / `Select-String`),
   - `.meta` GUIDs in `.unity`, `.prefab`, `.asset`, `.mat`, `.controller`, `.asmdef` (`Find-UnityOrphanAssets.ps1`),
   - `ProjectSettings/EditorBuildSettings.asset`, `Assets/_Project/Foundation/Runtime/link.xml`, `Assets/Resources/`, and `Tests/Foundation/`.
3. **Clutter cleanup:** During subsystem cleanups, remove confirmed stale `.bak` (e.g., `SurvivalExperiment.asset.bak`), `.tmp` / `.tmp.prefab`, obsolete temp dirs (`SchedulingTests/`), and orphaned root `*.csproj` files absent from `big plan.slnx` (`Find-WorkspaceClutter.ps1`).

## 3. Pure-Kernel & SSoT Architecture Invariants
1. **Pure C# Kernel:** `Assets/_Project/Foundation/Kernel/` (`noEngineReferences: true`) MUST contain zero `UnityEngine` references and zero per-tick GC allocations in hot paths (`Step`, `CatchUp`, `Move`, `SocialTick`).
2. **Anti-God-Class rule:** Do NOT add new responsibilities to `SurvivalSimulation` (`partial` across 3 files, ~6,956 lines) or `SocialJournalHud` (~1,216 lines). Extract cohesive, single-responsibility modules with explicit boundaries.
3. **Presentation never mutates simulation state:** `WorldFoundation.Runtime` views/HUDs MUST NOT write `SurvivorState` (`Stamina`, `Posture`, `IsPossessed`, `X/Z`), `SocialAgentState`, `Time.timeScale`, or `runner.Paused` in `Update()`, and MUST NOT force-call `SurvivalSimulation.Update()` from HUDs or persistence.
4. **Canonical state sync:** Keep mirrored fields (`IsPossessed`, `Posture`, `AlertState`, `IsUnconscious`) synchronized between `SurvivorState` and `SocialAgentState` through one Kernel transition method (e.g., `SetPossessed`).
5. **Zero SO/Asset pollution:** Never mutate `ScriptableObject` assets (`SurvivalExperiment`, `WorldDefinition`, `VillageNavigationData`) in runtime or test paths (e.g., `Apply500BenchmarkConfiguration`). Always `.Copy()` `NavigationGrid` and `Habitats` at initialization.
6. **Cohort & index safety:** Under `homogeneousCohort == true`, `villageProfiles[i]` aliases `this.profiles`—NEVER write to `villageProfiles[v][p]`. NEVER index `Profiles[]` with `ResidentIndex` (or vice versa); preserve LOD parity and reset `Buried` / `SocialAgentState` on transit arrival.
7. **`link.xml` synchronization:** Every serializable or nested type serialized by `Newtonsoft.Json` in `SurvivalSnapshot`, `FoundationSave`, or `PopulationWorldSave` MUST be listed in `Assets/_Project/Foundation/Runtime/link.xml` for IL2CPP stripping safety.
8. **Single Input Action Map:** Route new/refactored controls through `Assets/InputSystem_Actions.inputactions` (Input System `6.7.0`); do NOT add ad-hoc key polling across HUDs/controllers.
9. **URP & Scene Performance Contract:** Keep custom URP shaders/materials (`CharacterBodyMaskURP`, `CharacterWardrobeMaskURP`, `CharacterSkinEyeURP`) and dynamic `URP/Unlit` visuals free of `m_InvalidKeywords` and `Material` leaks (destroy instances or use `MaterialPropertyBlock`). NEVER call `Physics.RaycastAll` or `FindAnyObjectByType` every frame in `Update()` when `Terrain.activeTerrain == null`.
10. **Scene/Build integrity:** Keep `WorldDefinition.asset`, `VillageSceneRouter`, `ProjectSettings/EditorBuildSettings.asset`, and `Assets/Resources/` consistent without relying on `#if UNITY_EDITOR`-only runtime hacks for builds. Never run `SandyanLevelBuilder.BuildMasterLevel()` / `CharacterSetupBuilder.PlaceCharactersInScene()` until the pre-`SaveScene` `OpenSceneMode.Single` wipe bug is fixed.

## 4. Mandatory Verification Gates
- **After any `Kernel/` edit:** Run `powershell -ExecutionPolicy Bypass -File "Tests\Foundation\RunKernelTests.ps1"` and confirm all 7 suites compile and pass.
- **After any `Runtime/`, `Editor/`, shader, prefab, or scene edit:** Verify compilation, console errors, and diagnostics via `unity.exe` (`console`, `diagnostics run_audit`, `test`). Do NOT treat `Tests/Foundation/*LiveChecks.cs` or `*SceneAudit.cs` as valid until reconciled with active `WorldDefinition` / `Proto_01..10` scenes.
