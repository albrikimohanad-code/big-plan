# Phase 2 — Greybox Stealth, Controls & Tactical Planning Spec (v1, frozen contract)

Source: GDD `code_artifact.md` (Docs 3 & 4) + `Documentation/Phase1_CoreSim_Spec.md`.
**Isolation:** Legacy `Assets/_Project/Foundation/` and Phase 1 `Assets/_Project/Core/Simulation/` remain **untouched**. All Phase 2 code lives in `Assets/_Project/Core/{Data,Presentation,Editor,Scenes}/`.

## 0. Hard Invariants & Architecture Decisions
- **C# 9 max**, block-scoped namespaces (`Core.Data`, `Core.Presentation`, `Core.Editor`), `autoReferenced: false`, `allowUnsafeCode: false`.
- **One-way Simulation Boundary:** Presentation NEVER mutates `SimWorld`, `CharacterRecord`, `SimClock`, or `Time.timeScale` directly. All mutations flow through `SimBridge` → `SimCommands`; presentation reads `ref readonly` records. Presentation motion uses `dt = Time.unscaledDeltaTime * bridge.TimeScale` (`0` in 0% freeze, `0.05` in slow-mo, `1` normal), keeping UI/camera/picking 60 FPS during freeze.
- **Zero-GC Hot Paths:** No `Instantiate`/`Destroy`, `new Material`, `FindAnyObjectByType`, `Physics.RaycastAll`, `OverlapSphere`, LINQ, closures, or per-frame string concat in `Update`/`LateUpdate`. Use `RaycastNonAlloc` / `OverlapSphereNonAlloc` with preallocated buffers and `NavPathBudget` (≤3 NavMesh path requests/frame).
- **SRP Batcher vs. Static Batching (`PC_RPAsset` / `Mobile_RPAsset`):** Both RP assets already enforce `m_UseSRPBatcher: 1`, `m_SupportsDynamicBatching: 0`, `m_AdditionalLightsRenderingMode: 1`.
  - Keep **SRP Batcher ON** and **Static Batching OFF** on all pooled rigs, dynamic props, and cutout walls (Static Batching duplicates vertex buffers and breaks per-object SRP fast paths on custom shaders).
  - **No `MaterialPropertyBlock`** on URP meshes (it disables SRP Batcher). Use a fixed `GreyboxMaterialPalette` (shared materials swapped via `sharedMaterial`) and **`Shader.SetGlobalVector`** for wall cutout (global shader uniforms preserve SRP Batcher + zero GC + zero material leaks + zero `m_InvalidKeywords`).
- **`com.unity.addressables` Call:** Absent from `Packages/manifest.json`. **Defer install to Phase 3** (multi-village streaming & Storylet packs). Phase 2 abstracts data loading behind `IConfigProvider` backed by direct `ScriptableObject` + `TextAsset` JSON (`JsonUtility`), giving zero Addressables group/build friction now and a 1-class swap in Phase 3.

### Assembly Definitions
- `Assets/_Project/Core/Data/Core.Data.asmdef`: `references: ["Core.Simulation"]`, `autoReferenced: false`.
- `Assets/_Project/Core/Presentation/Core.Presentation.asmdef`: `references: ["Core.Simulation", "Core.Data", "Unity.InputSystem", "Unity.AI.Navigation", "UnityEngine.UI"]`, `autoReferenced: false`.
- `Assets/_Project/Core/Editor/Core.Editor.asmdef`: `includePlatforms: ["Editor"]`, `references: ["Core.Simulation", "Core.Data", "Core.Presentation", "Unity.AI.Navigation", "Unity.InputSystem", "UnityEngine.UI"]`, `autoReferenced: false`.

## 1. Input System — 3 Isolated Action Maps (`Assets/InputSystem_Actions.inputactions`)
Preserve existing legacy `Player` and `UI` maps intact (`generateWrapperCode: 0` stays `0`; lookup by map/action name). Append 3 mutually-exclusive maps enforced by `InputRouter.SetMode(InputMode)` (enables **exactly one** map, disables the other two):
1. **`Gameplay_Direct`**: `Move` (Value/Vector2: WASD, LeftStick), `CameraRotate` (Value/Axis: `Q`=-1, `E`=+1, RightStick X), `Crouch` (Button: `C`, `LeftCtrl`, Gamepad East), `CoverSnap` (Button: `LeftShift`, Gamepad South), `Interact` (Button: `F`, Gamepad West), `Skill1`/`Skill2`/`Skill3` (`1`/`2`/`3`), `CycleAction` (`R`), `SwitchCharacter` (`Tab`, Gamepad LB/RB), `ToggleTactical` (`Space`, Gamepad Start), `ToggleInvestigation` (`J`, Gamepad Select). *(Note: `Q/E` reserved for camera per Doc 3 §3; `Interact` bound to `F` to avoid collision.)*
2. **`Tactical_Planning`**: `ExitTactical` (`Space`, `Esc`), `ToggleSlowMo` (`T` toggles 0% freeze ↔ 5% slow-mo), `PointerPosition` (Vector2: Mouse), `SelectAndOrder` (Mouse Left — tap-to-click), `CancelOrder` (Mouse Right), `SelectSlot1`/`2`/`3` (`1`/`2`/`3`, `Tab`), `CycleOrderAction` (`Q`/`E`, Mouse Scroll), `ExecuteSync` (`Enter`, `X`), `CameraPan` (`WASD`).
3. **`UI_Investigation`**: `CloseUI` (`J`, `Esc`), `Point` (Vector2), `Click` (Mouse Left), `Cancel` (Mouse Right), `Navigate` (WASD/Arrows).

## 2. One-Way `SimBridge` & `CharacterViewPool`
- **`SimBridge`** (scene singleton under `Core.Presentation`): owns `SimWorld`, `SimScheduler`, `PresentationEventBus` (fixed 128-slot ring buffer, struct `PresentationEvent`, zero alloc). Initializes 1 Playable node (48 residents, 80 slots) from `IConfigProvider` (`SimConfigAsset` + `VillageWhiteboxAsset`).
  - `Update()`: if `Clock.InJump` calls `Scheduler.CatchUp(cfg.CatchUpStepsPerFrame)`, else `Scheduler.Frame(Time.unscaledDeltaTime)`.
  - **Commands (only mutation path):** `SetPlanningMode(bool active, bool slowMo5Pct)` → `SimCommands.SetTimeMode(s, active ? (slowMo5Pct ? cfg.PlanningSlowFactor : 0f) : 1f)`; `CommandInteract(int c, float delta)` → `SimCommands.PlayerInteract`; `CommandReportWitness(int guardIdx, in Vec4f ethics, float alpha, float severity, bool actorKnown)` → `SimCommands.ReportPlayerAction`; `CommandDefeat(BreachKind kind, short zone)` → `SimCommands.PlayerDefeated`.
  - **Queries (read-only):** `ref readonly CharacterRecord GetCharacter(int c)`, `ref readonly WorldNodeRecord GetActiveNode()`, `SimClock Clock`, `float TimeScale`, `float EffectiveDt(float unscaledDt)`, `float CooldownMul(int c)`, `float NoiseMul(int c)`, `bool IsKillLocked(int actor, int target)` (delegates directly to `TacticalModifiers`).
- **`CharacterViewPool`:** prewarms **96** (`Capacity = 96`, Phase 1 ✱(e)) primitive greybox rigs (`CharacterViewRig`: root + Capsule body + Cube visor + overhead state quad) at `Awake()` into a fixed `int[96]` free stack. Zero runtime `Instantiate`/`Destroy`; visuals switch via `GreyboxMaterialPalette` shared materials.
- **`NavPathBudget`:** fixed ring queue of 64 `NavMeshAgent` destination requests; drains **at most 3** per frame (`MaxPerFrame = 3`).

## 3. Stealth, Sound Masking, Guard Awareness, Lanterns & URP Wall Cutout
- **Dual-Depth Vision Cones (`VisionConeSensor`):** rendered with 1 reusable `Mesh` per guard (preallocated vertex/index arrays, 0 GC):
  - **Near Cone (solid, `ConeNear` mat):** `range = 6.0m`, `halfAngle = 42°`, unobstructed LOS (`RaycastNonAlloc` vs `ObstacleMask`) ⇒ **instant detection** even if crouched/shadowed.
  - **Far Cone (dashed, `ConeFar` mat):** `range = 14.0m`, `halfAngle = 35°`. Safe when target is crouched (outside Near). Shrinks **−40%** (`* 0.6f`) when target is inside any active `ShadowVolume` or extinguished `LanternNode` radius.
- **Sound Masking (`SoundField`):** fixed registry of `NoiseMaskZone` triggers (Forge, Bell Tower, Storm; `MaskFactor = 0.5f`). `EmitNoise(Vector3 pos, float baseRadius, int sourceCharIdx, NoiseKind kind)` scales radius by `bridge.NoiseMul(sourceCharIdx)` and multiplies by **0.5f** if `pos` lies inside an active `NoiseMaskZone`, then notifies guards within effective radius via fixed array scan.
- **4-State Guard Awareness (`GuardAwarenessController`):** `GuardAlertState : byte { Unaware, Suspicious, ActiveAlert, Lockdown }`.
  - `Unaware → Suspicious`: Far standing sight, audible noise, extinguished lantern, or missing-partner check; queues patrol intercept via `NavPathBudget`.
  - **2-Distract Partner Call:** tracks `int distractCount` (resets after `90s` uninterrupted `Unaware`). On `distractCount >= 2`, calls nearest `Unaware` partner within `18m` to co-investigate (`PartnerCalled` event), preventing infinite single-guard lure exploits.
  - `Suspicious → ActiveAlert`: Near sight, full Far meter, spotted unconscious/bound body, or failed takedown. Calls `bridge.CommandReportWitness(guardCharIdx, ..., actorKnown: true)` to record player identity as witness in `Core.Simulation`.
  - `ActiveAlert → Lockdown`: persists `> 8s` or alerts `≥ 2` guards; switches village guards to sweep mode; catching active player triggers `bridge.CommandDefeat(...)`.
- **Lanterns (`LanternNode`):** `Point Light` with **`shadows = LightShadows.None`** (hard invariant), `range = 7.0m`. Extinguishing toggles light off, enables its `ShadowVolume`, and flags visual anomaly for nearby guards.
- **URP Wall Cutout (`GreyboxWallCutout.shader` + `WallCutoutController`):** URP HLSL (`UniversalPipeline`, `CBUFFER_START(UnityPerMaterial)` SRP-Batcher-compatible, 0 `m_InvalidKeywords`). `WallCutoutController.LateUpdate()` sets globals **`Shader.SetGlobalVector("_CutoutPlayerPos", ...)`** and **`Shader.SetGlobalVector("_CutoutCamPos", ...)`** (0 GC); fragment shader performs camera→player cylinder check + 4×4 Bayer dither `clip()`.

## 4. Layer 1 Universal Actions, Field Party & Tactical Planning
- **Layer 1 Actions (`UniversalActionId : byte`, all 9 from Doc 3 §1):**
  1. `PebbleOrWhistle` — noise at aimed point (`10m` base, halved in mask zones; increments guard `distractCount`).
  2. `ToggleLantern` — extinguish/relight `LanternNode` within `2.2m`.
  3. `DragAndHideBody` — drag unconscious/bound rig at `0.55×` speed; stash inside `HidingSpot` (`2.0m`).
  4. `BindAndGag` — immobilize & silence unconscious rig (`3.0s * CooldownMul`).
  5. `SimpleTakedown` — silent behind-back knockout (`2.0s`); **fails on `IsArmored` guards** (stagger + instant `ActiveAlert`).
  6. `ShadowOrCrowdBlend` — crouch inside `ShadowVolume` (`-40%` Far) or `CrowdZone` (`≥3` civilians within `3.5m` masks Unaware identity).
  7. `Eavesdrop` — stay within `4.0m` of conversing pair for `3.0s` → emits `IntelCaptured` event.
  8. `VerbalDistract` — engage `Unaware` guard for **3.0s** (locks guard facing; increments `distractCount`; calls `bridge.CommandInteract`).
  9. `FirstAidBandage` — stabilize `Dying` companion within **45s bleedout window** (`PartyController`) to prevent permadeath.
- **Field Party (`PartyController`):** Player + ≤2 Companions (`MaxCompanions = 2`); `Tab` swaps active control instantly; downed companion enters `45s` `Dying` countdown.
- **Tactical Planning (`TacticalPlanner` + `TacticalPreviewRenderer`):**
  - `Space` toggles `Tactical_Planning` (`0%` freeze default; `T` toggles `5%` slow-mo via `SimBridge.SetPlanningMode`).
  - Tap-to-click queues deterministic `PlannedOrder` per companion (`ActorCharIdx`, `Action`, `TargetPos`, `TargetEntityId`, `OrderColor`, `ReasonCode`, `CooldownMul`, `NoiseMul`).
  - **Deterministic Colored Preview Lines** (3 prewarmed `LineRenderer`s, 0 alloc):
    - **Green (`Guaranteed`):** valid + `CooldownMul ≤ 1.05` + `NoiseMul ≤ 1.05`.
    - **Yellow (`GuaranteedModified`):** valid + `CooldownMul > 1.05` or `NoiseMul > 1.05` (HUD displays exact `TacticalModifiers` factors).
    - **Red (`Locked`):** blocked with explicit reason (`ArmoredTarget`, `KillLocked` via `TacticalModifiers.IsKillLocked`, `OutOfRange`, `InvalidTarget`, `NoPath`).
  - **Synced Execute (`Enter`/`X`):** restores `TimeScale = 1`, switches to `Gameplay_Direct`, dispatches all Green/Yellow companion orders via `NavPathBudget`, while player immediately moves with `WASD`.

## 5. Three-Worker Disjoint File Split (Frozen Interfaces)
**Integration order:** `p2-data-input` lands first (creates `Core.Data.asmdef`, `Core.Presentation.asmdef`, `SimBridge`, `InputRouter`, `InputSystem_Actions`). Then `p2-world-stealth` and `p2-tactics-ui` execute in parallel on disjoint files; `WhiteboxVillageBuilder` binds frozen component names below via `AddComponent<T>()` + sibling `Awake()` wiring.

### Worker 1 — `p2-data-input`
- Edit: `Assets/InputSystem_Actions.inputactions` (append 3 maps; leave `Player`/`UI` intact).
- Create: `Core/Data/Core.Data.asmdef`, `IConfigProvider.cs`, `SimConfigAsset.cs`, `SkillCatalogAsset.cs`, `VillageWhiteboxAsset.cs`, `GreyboxMaterialPalette.cs`; `Core/Presentation/Core.Presentation.asmdef`, `Bridge/PresentationEventBus.cs`, `Bridge/SimBridge.cs`, `Input/InputRouter.cs`.
```csharp
public enum InputMode : byte { GameplayDirect, TacticalPlanning, UiInvestigation }
public enum UniversalActionId : byte { PebbleOrWhistle, ToggleLantern, DragAndHideBody, BindAndGag, SimpleTakedown, ShadowOrCrowdBlend, Eavesdrop, VerbalDistract, FirstAidBandage }
public enum GuardAlertState : byte { Unaware, Suspicious, ActiveAlert, Lockdown }
public enum OrderStatus : byte { GreenGuaranteed, YellowModified, RedLocked }
public sealed class InputRouter : MonoBehaviour { public InputMode Mode { get; } public void SetMode(InputMode m); public InputActionAsset Asset; /* exposes read-only Vector2 Move, float CamYaw, bool CrouchPressed, etc. */ }
public sealed class SimBridge : MonoBehaviour { public SimClock Clock { get; } public float TimeScale { get; } public float EffectiveDt(float unscaledDt); public PresentationEventBus Bus { get; }
  public void SetPlanningMode(bool active, bool slowMo5Pct); public void CommandInteract(int c, float delta);
  public void CommandReportWitness(int witness, in Vec4f action, float alpha, float sev, bool actorKnown);
  public void CommandDefeat(BreachKind kind, short zone); public ref readonly CharacterRecord GetCharacter(int c);
  public float CooldownMul(int c); public float NoiseMul(int c); public bool IsKillLocked(int actor, int target); }
```

### Worker 2 — `p2-world-stealth`
- Create: `Core/Presentation/Shaders/GreyboxWallCutout.shader`, `Rendering/WallCutoutController.cs`, `Pooling/CharacterViewRig.cs`, `Pooling/CharacterViewPool.cs`, `Pooling/NavPathBudget.cs`, `Stealth/StealthVolumes.cs` (`ShadowVolume`, `NoiseMaskZone`, `CoverVolume`, `HidingSpot`, `CrowdZone`, `LanternNode`), `Stealth/SoundField.cs`, `Stealth/VisionConeSensor.cs`, `Stealth/GuardAwarenessController.cs`; `Core/Editor/Core.Editor.asmdef`, `WhiteboxVillageBuilder.cs`, `NodeGridBaker.cs`.
- **Whitebox Scene (`Assets/_Project/Core/Scenes/Whitebox_Village01.unity`):** generated via `Tools/Core/Build Whitebox Village 01` (safe `NewScene` + `SaveScene`; never touches legacy scenes). Includes baked `NavMeshSurface`, cutout walls, 6 `LanternNode`s (`Shadows=None`), 4 `ShadowVolume`s, 2 `NoiseMaskZone`s (Forge/Bell), 3 `HidingSpot`s, 2 `CrowdZone`s, 4 `CoverVolume`s, 1 Player + 2 Companions + 6 Guards (4 normal, 2 armored) + 12 Civilians backed by 96-slot `CharacterViewPool`.
- **`NodeGridBaker`:** menu `Tools/Core/Bake & Verify NodeGrid Parity` — bakes NavMesh into `NodeGrid` bytes and asserts ±20% path-length parity across 200 random walkable pairs.

### Worker 3 — `p2-tactics-ui`
- Create: `Core/Presentation/Gameplay/PlayerMotor.cs`, `Gameplay/PartyController.cs`, `Gameplay/UniversalActionExecutor.cs`, `Tactics/TacticalPlanner.cs`, `Tactics/TacticalPreviewRenderer.cs`, `UI/GreyboxHud.cs`, `UI/InvestigationOverlayStub.cs`; `Core/Editor/Phase2SmokeChecks.cs`.
- Frozen MonoBehaviour names (auto-wire siblings in `Awake()`, zero cross-worker field coupling): `PlayerMotor`, `PartyController`, `UniversalActionExecutor`, `TacticalPlanner`, `TacticalPreviewRenderer`, `GreyboxHud`, `InvestigationOverlayStub`.
- `Phase2SmokeChecks.cs` exposes static menu `Tools/Core/Run Phase 2 Smoke Checks` (validates InputAction maps, 96-rig pool, `LanternNode` `Shadows==None`, `GreyboxWallCutout` zero invalid keywords, `TacticalPlanner` Green/Yellow/Red classification, armored takedown rejection, 2-distract partner call, `SimBridge` zero direct `Time.timeScale` writes).

## 6. `gov-verifier` Unity CLI Verification Checklist (Phase 2 Exit Gate)
Run via `C:\Users\mohan\AppData\Local\Unity\bin\unity.exe command ... --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" --format json`:
1. **Static & Isolation Guards:** `RunCoreSimTests.ps1` still 100% PASS (Phase 1 untouched); `git status` confirms zero edits under `Assets/_Project/Foundation/` or `Assets/_Project/Core/Simulation/`; grep `Assets/_Project/Core/Presentation/` for `Time\.timeScale\s*=|FindAnyObjectByType|RaycastAll|new Material|MaterialPropertyBlock` ⇒ **0 hits**.
2. **Compilation & Console:** `unity.exe command console` ⇒ **0 compiler errors**, **0 shader errors / `m_InvalidKeywords`**, **0 runtime exceptions**.
3. **Whitebox Scene Build:** invoke `Tools/Core/Build Whitebox Village 01` + `Tools/Core/Bake & Verify NodeGrid Parity` ⇒ `Whitebox_Village01.unity` saved, NavMesh baked, 200-sample `NodeGrid` parity PASS.
4. **Diagnostics Audit:** `unity.exe command diagnostics run_audit` ⇒ **0 critical issues** on `Core.*` assemblies/assets/scene.
5. **Play Mode Smoke Test:** open `Whitebox_Village01.unity`, enter Play Mode (or run `Tools/Core/Run Phase 2 Smoke Checks`) and verify:
   - `CharacterViewPool.Capacity == 96`, `ActiveCount > 0`, 0 `Instantiate` after `Awake`.
   - `InputRouter` switches `Gameplay_Direct` ↔ `Tactical_Planning` ↔ `UI_Investigation` with exactly 1 map enabled at all times.
   - `Space` sets `SimBridge.TimeScale == 0f` (`T` toggles `0.05f`), `Time.timeScale` remains `1f`; Green/Yellow/Red preview lines evaluate deterministically; synced execute dispatches companions while `WASD` moves player.
   - All `LanternNode`s have `LightShadows.None`; extinguishing toggles shadow `-40%` Far cone; `NoiseMaskZone` halves noise radius; 2nd guard distraction triggers partner call; `ActiveAlert` emits witness report to `SimBridge`; armored takedown fails cleanly.
