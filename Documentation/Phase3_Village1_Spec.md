# Phase 3 — Village 1 Live Sync, Defeat Adaptation, Investigator Board & Async Save Spec (v1, frozen)

Source: `code_artifact.md` (Docs 1–4), `Documentation/Phase2_Greybox_Spec.md`, `SimBridge.cs`.
**Isolation:** Zero edits to legacy `Assets/_Project/Foundation/`. All Phase 3 code lives in `Assets/_Project/Core/{Simulation,Data,Presentation,Editor}/`.

## 0. Hard Invariants
- **C# 9 max**, block-scoped namespaces (`Core.Simulation`, `Core.Data`, `Core.Presentation`, `Core.Editor`), `autoReferenced: false`, `allowUnsafeCode: false`.
- **Pure-C# Kernel:** `Core.Simulation` keeps zero `UnityEngine` references; any additive helper must pass `RunCoreSimTests.ps1`.
- **One-Way Boundary:** Presentation never writes `SimWorld`, `CharacterRecord`, `SimClock`, or `Time.timeScale` directly; all mutations go via `SimBridge` commands, all UI/sync reads use `ref readonly` / struct snapshots.
- **Zero-GC Hot Paths:** No `Instantiate`/`Destroy`, `new Material`, `MaterialPropertyBlock`, `FindAnyObjectByType`, `RaycastAll`, LINQ, closures, or per-frame string concat in `Update`/`LateUpdate`. Preallocate all sync arrays, UI node/edge pools, and `SnapshotBuffer`.
- **SRP Batcher ON / Static Batching OFF:** Keep `m_UseSRPBatcher: 1`, `m_SupportsDynamicBatching: 0` on `PC_RPAsset` & `Mobile_RPAsset`; keep **Static Batching OFF** (`StaticEditorFlags.BatchingStatic` cleared on pooled rigs, cutout walls, and security slots; PlayerSettings `Static Batching` verified OFF or zero-batched on dynamic/cutout scene objects).

## 1. Full Village 1 Live Sync (40–65 Active Chars)
- **`VillageLiveSyncController`** (`Core.Presentation/Pooling/`): syncs `40–65` active Village 1 characters (default `48` from `VillageWhiteboxAsset`, clamped `[40..65]`) one-way from `SimBridge` into `CharacterViewPool` (`Capacity = 96`).
- **Slot Mapping:** Fixed `int[96] _charToPoolSlot` and `int[96] _poolSlotToChar` tables (zero alloc). Syncs position, facing, `LifeState` (Alive/Unconscious/Dying/Captured/Dead), role/faction shared material from `GreyboxMaterialPalette`, and `GuardAlertState`.
- **Zero-Spike AI LOD & NavMesh:** On-screen rigs refresh every `0.15s`; same-village off-screen rigs slice at `1.5s` (≤30 chars/frame); all `NavMeshAgent` repaths route through `NavPathBudget` (`MaxPerFrame = 3`).
- **Scene Anchors (`RecoveryAnchor`):** placed in `Whitebox_Village01.unity` by `WhiteboxVillageBuilder`:
  - `SafeHaven` (default player safehouse), `Hospital` (village clinic), `FriendHouse` (requires living, non-`Compromised` resident with `S_friend >= 60`), and `GangDetention` (capture holding room).

## 2. Defeat-Without-Checkpoint & Enemy Adaptation
- **`PlayerDefeatController`** (`Core.Presentation/Gameplay/`): replaces checkpoint reload on player defeat (Lockdown capture, lethal takedown, or test trigger).
  1. **Evacuation vs. Capture:** Selects nearest unlocked `SafeHaven`, `Hospital`, or `FriendHouse`; if surrounded/gang-captured or no safe anchor is available, routes to `GangDetention`.
  2. **Companion Escape/Capture & 45s Revive:** During active gameplay, downed companions enter a **45s** bleedout window (`PartyController` + `FirstAidBandage` prevents permadeath). On player defeat, living field companions (≤2) never die off-screen: `SimBridge.CommandDefeat` runs a deterministic escape-vs-capture roll (alert pressure + distance to exit + injury) setting each companion to `Escaped` (rejoins at anchor) or `Captured` (placed at `GangDetention` for live rescue).
  3. **12–24h Budgeted `CatchUp` Jump:** `SimBridge.CommandDefeat(BreachKind kind, short zone, RecoveryKind dest)` advances world time by `12h` (SafeHaven/FriendHouse), `18h` (Hospital), or `24h` (GangDetention) via `SimClock.InJump` + `SimScheduler.CatchUp(cfg.CatchUpStepsPerFrame)` across frames (zero frame-freeze; shows non-blocking recovery banner until `!Clock.InJump`, then relocates player rig and triggers autosave).
- **`SecuritySlotMarker` & `SecurityAdaptationController`** (`Core.Presentation/Stealth/`):
  - Pre-authored markers (`6–8` in `Whitebox_Village01.unity`) tagged with `BreachKind`, `short ZoneId`, `SecuritySlotKind { Barricade, ExtraLantern, PatrolShift, ArmoredReinforcement }`.
  - After `CatchUp` finishes (and on save load), reads `SimBridge.GetActiveNode().BreachReports[0..2]` and enables matching slots.
  - **NavMesh Safety:** Barricades toggle pre-placed `NavMeshObstacle` (`carving = true`, `carveOnlyStationary = true`) — **zero runtime NavMesh rebakes** and guaranteed alternate walkable path (Rule of Three intact). Extra lanterns enforce `LightShadows.None`.

## 3. Investigator Board (`Social Web UI`)
- Replaces `InvestigationOverlayStub` inside `UI_Investigation` Action Map (`J` toggles open/close; `Esc` closes; exclusively controlled by `InputRouter`). Strictly read-only against `SimBridge`.
- **Zero-GC Pooled uGUI (`SocialWebPools`):** Prewarms fixed pools at `Awake()` (`65` node cards, `128` edge lines, `16` clue rows, `16` rumor rows, `16` blocked-goal rows); zero `Instantiate`/`Destroy` on open/select; text rebuilt only on open, selection change, or dirty bus event.
- **4 Integrated Views (`SocialWebController`, `SocialWebGraphView`, `SocialWebInspectorPanel`):**
  1. **Nodes & Edges Graph:** Renders Village 1 residents grouped by faction/role + color-coded `RelationshipEdge` lines (Ally/Rival/Family/Faction weight). Clicking a node highlights incident edges.
  2. **`Compromised` Clues Tab:** Lists discovered `PlayerRelationRecord.ClueIDs` (spawned every `+25` `PlotProgress` on `Compromised` allies) with source clue location & suspicion status without leaking undiscovered plot scores.
  3. **Rumor Provenance Tab:** Shows selected character's `TransientRumors[6]` & `PermanentMemories[4]` (origin actor, hop chain, perceived ethics delta, age).
  4. **Blocked-Goal Tracker & Clickable Inspector:** Lists all residents with `ActiveGoalID != 0 && BlockerType != None` (filterable); clicking any node or tracker entry populates the inspector (Profession, Traits, LifeState, BondState, `I_init`/`T_deep`/`B_faith`/`P_penalty` summary, Perceived Ethics, Active Goal/Blocker, Rumors, Clues).

## 4. Background Async Snapshot Save (`SaveLoadController` + `SimBridge`)
- **Main-Thread Capture (`< 1 ms`, 0 GC):** `SimBridge.CaptureSnapshot(SnapshotBuffer dst)` copies contiguous `SimWorld` arrays (`Characters`, `Relations`, `Edges`, `Nodes`, `Clock`, `Chronicle`, companion/anchor state) into a preallocated `SnapshotBuffer` (`byte[]` + `int Length`).
- **Off-Thread Atomic Write (`Task.Run`):**
  - Binary frame: `uint Magic (0x45524F43 "CORE")` + `uint SchemaVersion (1)` + `uint RawLength` + `ulong Fnv1a64` (checksum of uncompressed payload) + `GZipStream` (`CompressionLevel.Fastest`) body (`< 300 KB` target).
  - Writes to `<path>.tmp`, flushes to disk, then atomically swaps via `File.Replace` (or `File.Move` on first write) with `.bak` fallback. Single-flight `Interlocked` guard blocks overlapping saves.
  - Triggers: post-defeat `CatchUp` completion, manual Save/Load UI button (no ad-hoc key polling).
- **Verified Load Path (`Task.Run` → Main-Thread Apply):** Decompresses off-thread, validates `Magic`, **`SchemaVersion` guard** (clean rejection + error bus event on mismatch), and **`Fnv1a64` checksum** before calling `SimBridge.ApplySnapshot(SnapshotBuffer src)` on main thread and refreshing `VillageLiveSyncController` + `SecurityAdaptationController`.

## 5. `com.unity.addressables` Adapter Plan & Static Batching Verification
- **Addressables Decision:** **Do NOT install `com.unity.addressables` in Phase 3.** Village 1 is a single lightweight scene; installing Addressables + SBP now adds heavy package/group build latency without Phase 3 gameplay benefit.
- **Adapter Contract:** Extend `IConfigProvider` in `Core.Data` with `bool IsReady` and `Task WarmupAsync()` (no-op completed task in `DirectConfigProvider`). Add `AddressablesConfigProvider.cs` guarded by `#if CORE_ADDRESSABLES` (zero compile dependency today; 1-switch enable in Phase 4 when installing `com.unity.addressables` for Villages 2–6 & Storylet packs).
- **Static Batching Audit:** `Phase3SmokeChecks` verifies `PC_RPAsset` & `Mobile_RPAsset` (`m_UseSRPBatcher == 1`, `m_SupportsDynamicBatching == 0`), `PlayerSettings` Static Batching OFF, and `0` pooled/cutout/security objects carrying `StaticEditorFlags.BatchingStatic`.

## 6. Three-Worker Disjoint File Split (Gemini Helium)
**Order:** `p3-sim-save` lands first (freezes `SimBridge` queries, `SnapshotBuffer`, `SaveLoadController`, `Core.Data` extensions). Then `p3-village-defeat` and `p3-investigator-ui` run in parallel on disjoint files.

### Worker 1 — `p3-sim-save`
- Edit/Create `Core/Simulation/`: `SnapshotBuffer.cs` + `SimWorldSnapshot.cs` (pure-C# deterministic copy/restore, FNV-1a 64, SchemaVersion=1, companion escape/capture helper in `SimCommands` if missing) + `Tests/CoreSim/SnapshotAndDefeatTests.cs` (run `RunCoreSimTests.ps1`).
- Edit/Create `Core/Data/`: `IConfigProvider.cs` (add `IsReady`/`WarmupAsync`), `AddressablesConfigProvider.cs` (`#if CORE_ADDRESSABLES`), `VillageWhiteboxAsset.cs` (add `ResidentCount` 40–65, `RecoveryAnchorSeed[]`, `SecuritySlotSeed[]`).
- Edit/Create `Core/Presentation/`: `Bridge/PresentationEventBus.cs` (add `DefeatJumpCompleted`, `SaveCompleted`, `LoadCompleted`, `SaveLoadFailed`, `BreachAdapted` event kinds), `Bridge/SimBridge.cs` (read-only social/edge/clue/rumor/goal queries, `CaptureSnapshot`/`ApplySnapshot`, `CommandDefeat` returning `DefeatOutcome`), `Persistence/SaveLoadController.cs`.
```csharp
public enum RecoveryKind : byte { SafeHaven, Hospital, FriendHouse, GangDetention }
public struct DefeatOutcome { public RecoveryKind Destination; public int JumpHours; public int EscapedCount; public int CapturedCount; }
public sealed class SaveLoadController : MonoBehaviour {
  public bool IsBusy { get; } public string DefaultSavePath { get; }
  public void RequestSaveAsync(string path = null); public void RequestLoadAsync(string path = null);
}
```

### Worker 2 — `p3-village-defeat`
- Create `Core/Presentation/`: `Pooling/VillageLiveSyncController.cs`, `Gameplay/RecoveryAnchor.cs`, `Gameplay/PlayerDefeatController.cs`, `Stealth/SecuritySlotMarker.cs`, `Stealth/SecurityAdaptationController.cs`.
- Edit `Core/Editor/WhiteboxVillageBuilder.cs`: populate `48` Village 1 residents (`40–65` configurable), `4` `RecoveryAnchor`s (`SafeHaven`, `Hospital`, `FriendHouse`, `GangDetention`), `6` `SecuritySlotMarker`s (`NavMeshObstacle` carving, `LightShadows.None` on extra lanterns), wire Phase 3 components (`VillageLiveSyncController`, `PlayerDefeatController`, `SecurityAdaptationController`, `SaveLoadController`, and `SocialWebController` via `Type.GetType("Core.Presentation.SocialWebController, Core.Presentation")` so W2/W3 compile independently; remove `InvestigationOverlayStub` reference).

### Worker 3 — `p3-investigator-ui`
- Create `Core/Presentation/UI/`: `SocialWebPools.cs`, `SocialWebGraphView.cs`, `SocialWebInspectorPanel.cs`, `SocialWebController.cs`.
- Edit `Core/Presentation/UI/GreyboxHud.cs` (add recovery-jump banner + Save/Load UI triggers + status toast; zero direct sim mutation).
- Create `Core/Editor/Phase3SmokeChecks.cs` (menu `Tools/Core/Run Phase 3 Smoke Checks`, including `Static Batching` OFF & `PC_RPAsset`/`Mobile_RPAsset` check).
- Delete `Core/Presentation/UI/InvestigationOverlayStub.cs` only after confirming zero remaining refs (e.g., `WhiteboxVillageBuilder.cs` / `Phase2SmokeChecks.cs`).

## 7. `gov-verifier` Exit Gate Checklist
1. **Pure-Kernel & Isolation:** `RunCoreSimTests.ps1` 100% PASS (including snapshot FNV/GZip/SchemaVersion & defeat companion escape/capture); `git status` shows 0 edits in `Assets/_Project/Foundation/`; grep `Core/Presentation/` for `Time\.timeScale\s*=|FindAnyObjectByType|RaycastAll|new Material|MaterialPropertyBlock` ⇒ **0 hits**.
2. **Compilation & Audit:** `unity.exe command console` ⇒ 0 errors/warnings on `Core.*`; `diagnostics run_audit` ⇒ 0 critical issues; zero refs to removed `InvestigationOverlayStub`.
3. **Scene & Batching:** Rebuild `Whitebox_Village01.unity`; verify `40 <= activeResidents <= 65`, `CharacterViewPool.Capacity == 96`, `Static Batching` OFF (`PC_RPAsset`/`Mobile_RPAsset` SRP Batcher ON, 0 `BatchingStatic` on dynamic/cutout/security rigs).
4. **Play Mode / `Phase3SmokeChecks`:**
   - **Defeat & Adaptation:** Trigger defeat → player moves to valid `RecoveryAnchor`, `12–24h` `CatchUp` completes without hitch, companions roll Escape/Capture (0 off-screen deaths) + 45s downed revive works, matching `SecuritySlotMarker`s activate with `NavMeshObstacle` carving & intact walkable NavMesh.
   - **Investigator Board:** `J` enters `UI_Investigation` (1 map active); renders pooled nodes/edges, `Compromised` clues, rumor provenance, Blocked-Goal list, and clickable inspector with 0 `Instantiate` after `Awake`.
   - **Async Save/Load:** Save completes off-thread (`<1ms` main-thread capture, `<300KB` `.gz` file, atomic swap), corrupted checksum & bumped `SchemaVersion` are rejected cleanly, valid load restores world + adapted security slots + live rigs identically.
