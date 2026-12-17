---
name: world-foundation-kernel-ops
description: >-
  Project-specific engineering runbook for WorldFoundation.Kernel, Runtime, and Editor
  in the big plan Unity 6 URP project. Covers the Pure-Kernel/Runtime boundary,
  RunKernelTests.ps1 verification, link.xml + SurvivalSnapshot serialization,
  homogeneousCohort and NavigationGrid.Copy() invariants, LOD parity, and dual-pipeline
  cautions. Use before editing any Kernel, Runtime, Persistence, or Scene Builder code.
---

# WorldFoundation Kernel & Runtime Ops

Reference ground truth before modifying any simulation or scene code: [13_Architecture_Summary.md](../../../Documentation/Architecture/13_Architecture_Summary.md) and [10_Technical_Debt.md](../../../Documentation/Architecture/10_Technical_Debt.md).

---

## 1. Pure-Kernel / Runtime Boundary

- **`WorldFoundation.Kernel` (`Assets/_Project/Foundation/Kernel/WorldFoundation.Kernel.asmdef`):**
  - `noEngineReferences: true` — **zero** `UnityEngine` / `UnityEditor` references allowed in any of the 9 `.cs` files (`WorldClockClimate.cs`, `WorldFoundationSystems.cs`, `SurvivalModels.cs`, `SocialModels.cs`, `CharacterDNA.cs`, `CrowdNavigation.cs`, `SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SurvivalSocialDecisions.cs`).
- **Presentation Read-Only Rule (`WorldFoundation.Runtime`):**
  - `SurvivalSimulation.states[v].Residents[p]` and `social[v]` are the Kernel SSoT; Presentation (`SurvivorView`, HUDs, `VillageEnvironment`) must **never** mutate `Stamina`, `Posture`, `IsPossessed`, `X`, or `Z` directly or force `SurvivalSimulation.Update(...)` on the main thread (save/test boundaries only).
  - Keep `SocialAgentState` (`IsPossessed`, `Posture`, `IsUnconscious`) synchronized with `SurvivorState` through Kernel commands (`SetPossessed`, etc.), never half-updated in Runtime.
- **Anti-God-Class Rule:** `SurvivalSimulation` is already ~6,956 lines across 3 `partial` files and `SocialJournalHud` is ~1,216 lines. Extract new cohesive subsystems/helpers rather than expanding those classes.

---

## 2. Mandatory Kernel Verification Gate (`RunKernelTests.ps1`)

After **any** edit to `WorldFoundation.Kernel` (runs outside Unity via Roslyn `csc.dll` into `Temp/FoundationKernelTests` in seconds):

```powershell
powershell -ExecutionPolicy Bypass -File "Tests\Foundation\RunKernelTests.ps1"
```

- Runs all 7 suites: `FoundationTests`, `VillageTests`, `SurvivalTests`, `NavigationTests`, `SocialTests`, `SocialLivenessTests`, `SchedulingTests`.
- Selective run during iteration:
  ```powershell
  powershell -ExecutionPolicy Bypass -File "Tests\Foundation\RunKernelTests.ps1" -Suites SurvivalTests,SocialTests
  ```
- **Caveat on Live Unity Tests:** `Tests/Foundation/*LiveChecks.cs` and `*SceneAudit.cs` assume populated villages (`SurvivorView`, `ResourceSiteAuthoring`) and do not reflect the current `Proto_01..10` / empty `Omar` setup (`11_System_Status.md`).

---

## 3. `link.xml` + `SurvivalSnapshot` Serialization Checklist

Whenever adding or changing any type serialized in `FoundationSave`, `SurvivalSnapshot`, or `PopulationWorldSave` (`Newtonsoft.Json` via `FoundationPersistence.cs`):

1. Add `<type fullname="WorldFoundation.<TypeName>" preserve="all" />` in [link.xml](../../../Assets/_Project/Foundation/Runtime/link.xml) under the matching assembly (`WorldFoundation.Kernel` or `WorldFoundation.Runtime`) to prevent IL2CPP Managed Stripping.
2. Note existing tech debt (`10_Technical_Debt.md`): `link.xml` currently preserves 17 Kernel types + `PopulationWorldSave` and is missing 17+ nested Kernel structs/classes (`FactionState`, `TerritoryNodeRecord`, `WaterSourceSiteRecord`, `AgriculturalPlotRecord`, `FaunaStateRecord`, `BuildingOwnershipState`, `CoOwnerRecord`, `NoiseEvent`, `CausalQuestNode`, `PlayerSquadState`, `PlayerSquadInventory`, `SquadMember`, `ShadowActionRecord`, `WorldTransitState`, `TravelerRecord`, `TradeCargo`, `TacticalSkillRecord`).
3. Check `RestoreSave` / `ValidateSave` when resident counts differ (`ExpandVillageSlot` / `Placements[]`) and verify `ConfigurationHash` compatibility.

---

## 4. State Isolation & LOD Parity Invariants

- **`NavigationGrid.Copy()` & ScriptableObject Isolation:**
  - Never pass `VillageNavigationData.Grid` by reference without `.Copy()` (currently leaked in `SurvivalExperiment.Create()`).
  - Never mutate `WorldDefinition.asset` or `SurvivalExperiment.asset` in runtime/benchmark/test paths (e.g., `Apply500BenchmarkConfiguration()`).
- **`homogeneousCohort` & Index Discipline (`ResidentIndex` vs `ProfileIndex`):**
  - When `homogeneousCohort == true`, every `villageProfiles[i]` references `this.profiles`. **Never** mutate `villageProfiles[v][p]` (known corruption in `CompleteTransitArrival`).
  - Never index global `Profiles[]` by `ResidentIndex` (or vice versa) across village expansion or migration.
- **LOD & Clock Parity (`CatchUp` / `UpdateRealtime`):**
  - World-global systems (`TickCausalQuests`, `WorldTransit`) must tick once per world step — never `V` times inside per-village `CatchUp`.
  - Any transit/migration arrival (`CompleteTransitArrival`) must reset `Buried`, reset `SocialAgentState`, and align with the target village clock so distant LOD villages stay in parity.

---

## 5. Dual-Pipeline, Build & Scene Hazards

- **Disconnected Pipelines:** Currently `SurvivalSimulation <-> SurvivorView` and `Proto_01..10.unity / Sandyan.unity <-> ModularCharacterView + PlayerCharacterController + VillageNPCController` are **completely separate**. `WorldFoundation.unity` points to `WorldDefinition.asset` (`V_Proto_01..10`) and `SurvivalExperiment.asset` (`VillageId: Omar`, empty `Profiles: []`, `Resources: []`, `Placements: []`). Do not assume `ModularCharacterView` reads `SurvivalSimulation` without explicitly bridging them.
- **Standalone Build Bootstrap:** `VillageSceneRouter.cs` injects scenes via `#if UNITY_EDITOR`, while `VillageEnvironment` falls back to `Resources.Load` against an empty `Assets/Resources/` folder; `ProjectSettings/EditorBuildSettings.asset` has 12 enabled scenes including orphan `Sandyan.unity`.
- **`SandyanLevelBuilder` Hazard:** `BuildMasterLevel()` calls `CharacterSetupBuilder.SetupPlayerAndNPC()` (which opens `Sandyan.unity` with `OpenSceneMode.Single`) *before* `SaveScene`, wiping in-memory terrain/buildings and duplicating character instances; also triggers via `[InitializeOnLoad]` (`EditorPrefs` `"Sandyan_Scale_Fix_Done_v2"`).
- **Input & URP Contracts:** 6 scripts read raw keys without using `InputSystem_Actions.inputactions` (Single Input Action Map cleanup needed); character shaders (`CharacterBodyMaskURP.shader`, `CharacterWardrobeMaskURP.shader`) lack `DepthOnly`/`DepthNormals` passes needed for URP SSAO (`CharacterSkinEyeURP.shader` is currently unreferenced).
