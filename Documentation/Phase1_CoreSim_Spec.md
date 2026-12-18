# Phase 1 — `Core.Simulation` Engineering Spec (v1, frozen contract)

Source: GDD `code_artifact.md` (Docs 2 & 4). Legacy `WorldFoundation.Kernel` stays **untouched**; Core.Simulation is a clean, isolated rebuild.

## 0. Hard rules (all workers)
- Path `Assets/_Project/Core/Simulation/`, namespace `Core.Simulation` (block-scoped, **C# 9 max**: no `record struct`, file-scoped namespaces, global usings, `required`).
- Zero `UnityEngine`/`UnityEditor`/`System.Reflection`/`Newtonsoft`/`dynamic`; `allowUnsafeCode:false`. Determinism: same binary + seed ⇒ identical bytes.
- Hot paths (`SimScheduler.Frame/CatchUp/EnsureAt`, `CharacterStepper.StepOne`, barriers) allocate **0 bytes**: no LINQ, closures, boxing, `params`, string ops, `new` of reference types, `foreach` over interfaces. Scratch arrays preallocated in owners. `List<T>` allowed only in `Content/` + `Tools/` + persistence I/O thread.
- No `Math.Pow` in hot paths: `Pow25(x)=x*x*MathF.Sqrt(x)`. All floats clamped at write sites; NaN is an invariant failure.
- Arrays are **flat SoA-with-stride** (no `fixed` buffers): character `c` owns `Rumors[c*6..c*6+5]`, `Memories[c*4..c*4+3]`, `PlayerRelations[c]`, `Goals[c]`.
- Capacity growth (`Array.Resize`) only in `SimWorld.AppendPlayableNode`/`Create`, never per tick. No `link.xml` entry needed (zero reflection serialization).

### `Core.Simulation.asmdef`
```json
{ "name": "Core.Simulation", "rootNamespace": "Core.Simulation", "references": [], "includePlatforms": [],
  "excludePlatforms": [], "allowUnsafeCode": false, "overrideReferences": false, "precompiledReferences": [],
  "autoReferenced": false, "defineConstraints": [], "versionDefines": [], "noEngineReferences": true }
```

## 1. Data schemas (Worker A owns; field order = snapshot order)
Shared: `struct Vec4f { float X,Y,Z,W; float this[int i]; static float Dot(in Vec4f,in Vec4f); float SqrMagnitude(); }` (16 B).
Enums (`byte`): `LifeState{Alive,Dying,Dead,Captured,Missing}` · `AiState{Simulated,ClaimedByStorylet,PlayerControlled,Companion}` · `LodTier{Active,SameVillage,Background}` ·
`NodeType{Playable,AbstractExternal}` · `Pillar{Governance,Security,Supply,Health,Information,Underworld}` · `BlockerType{None,Fear,Funds,Timing,Waiting,Intel}` ·
`BondState{Stranger,Acquainted,Friend,Compromised,Hostile}` · `RelationType{Kin,Friend,Rival,Romance,Employer,Faction}` · `JumpReason{None,Travel,Rest,Defeat}` ·
`BreachKind{Rooftop,Sewer,Disguise,Night,Poison,Crowd,Lockpick,Bribe}` · `SlotState{Dormant,Activating,Active,Destroyed}` · `GoalStatus{Pending,Blocked,Executing,Done,Failed}` ·
`ActionId{Idle,Work,Eat,Drink,Forage,StealFood,Sleep,Socialize,Gossip,Patrol,PursueGoal,Hide,Flee}` (survival set = `Eat..StealFood`).

| Struct | Fields (type) | ≈B |
|---|---|---|
| `CharacterRecord` | `ulong PersistentGuid; int CharacterId; short HomeNode, CurrentNode; byte Life, Ai, Profession, Flags; int AuthoredPackId; Vec4f Ethics /*[-1,1]: mercy,order,honesty,altruism*/; float CBase /*0..100*/; short Trait0, Trait1; uint UniversalProf /*8×4-bit*/; short Skill0, Skill1, Skill2, Passive; short ConsItem0..3; byte ConsCount0..3; float Hunger, Thirst, Fear, Stress, Despair /*0..100*/; short Zone; ushort CellX, CellZ; byte RumorCount, MemoryCount; int DeprivedTicks; long LastSimTick` | 120 |
| `TransientRumor` ×6/char (ring) | `int PacketIndex; int SubjectId; float Confidence; long HeardTick; byte EventType, Hops; short Pad` | 24 |
| `PermanentMemory` ×4/char | `int EventId; int SubjectId; short Kind; short Valence; int Tick` | 16 |
| `PlayerRelationRecord` ×1/char | `float IInit, TDeep, BFaith, PPenalty; Vec4f PerceivedEthics; float LastSFriend, LastKBetray; ushort SpamCounter; byte Bond, PlotProgress /*0..100*/; short Clue0..Clue3 /*-1 none*/; long LastInteractionTick` | 64 |
| `RelationshipEdge` (CSR by Source) | `int SourceId, TargetId; byte Type; sbyte Pad; short Weight /*-100..100*/` | 12 |
| `BlockedGoal` ×1/char | `int GoalDefId; byte Blocker, Status; short TargetId; int FundsNeeded; long DeadlineTick; float Progress` | 28 |
| `BreachReport` | `byte Kind; byte Pad; short Zone; int ByCharacterId; long Tick` | 16 |
| `WorldNodeRecord` | `int PersistentNodeId; byte Type, EraId, Flags /*Revealed,Fogged,Appended*/, PlayableSlot; float Stability; int LeaderId; int VacuumMinutes /*-1 idle*/; float P0..P5 /*Pillars 0..100*/; float RepTrust /*-100..100*/, RepFear /*0..100*/; BreachReport B0,B1,B2; float ExtMilitary, ExtInfluence, ExtEconomy, ExtHostility /*externals only*/; float MapX, MapY; int CharBlockStart /*-1 external*/; short BorderGateNode; short SecuritySlotStart` | 136 |
| `WorldLink` | `short A, B; ushort TravelMinutes; byte Danger, Flags` | 8 |
| `SecuritySlotState` ×16/node | `short Node; byte SlotIndex, Counters /*BreachKind*/, State, Pad; int ReinforcementChar; long ActivatedTick` | 20 |
| `InfoPacket` pool 1024 (ring) | `int ActorId /*-1 unknown*/, AttributedActorId, VictimId; short Node; byte EventType, Hops; float Severity, Alpha, Confidence; Vec4f Action; long OriginTick` | 56 |
| `ChronicleEntry` ×256 + `WorldChronicle{int EraId; int Head; int Count; byte EndingId; ChronicleEntry[] Entries}` | `long Tick; byte Kind; byte Pad; short Node; int SubjectId; int Value` | 20 |
| `RngState` | `ulong WorldSeed; ulong Stream` (XorShift64*, never 0) | 16 |
| `NodeSeed` (append input) | `int PersistentNodeId; byte EraId; float MapX, MapY; int ResidentCount /*40..65*/; float P0..P5` | 44 |

`SimConfig` (struct, `static SimConfig Default()`; Phase 2 loads from `Core.Data` JSON): `GameMinutesPerSecond=0.06f; PlanningSlowFactor=0.05f; DecisionCadenceTicks=5; ActiveIntervalSec=0.15f; SameVillageIntervalSec=1.5f; BackgroundIntervalSec=10f; BackgroundSlicePerFrame=30; CatchUpStepsPerFrame=60000; HungerPerHour=4; ThirstPerHour=6; FearDecayPerHour=15; StressDecayPerHour=2; StarveTicks=1440; SurvivalSoftFloor=70; SurvivalHardFloor=90; CourageFearK=0.6f; CourageStressK=0.25f; AlignSmoothing=0.5f; AlignMinEthicsNorm=0.1f; WInit=.25f; WDeep=.55f; WAlign=20; WRep=.15f; SpamK=.8f; SpamDecayPerDay=1; BondEnterS=70; BondEnterT=45; BondEnterAlign=.15f; BondEnterFaith=60; BondExitS=50; FaithA=1.2f; FaithB=.5f; BetrayThreshold=55; DeceptionJump=.85f; ClueEvery=25; RumorDecay=.85f; BlameMax=.7f; ImpulseDecay=.45f; ImpulseMaxDepth=3; DramaCap=2; VacuumMinutes=4320; GoalTrustMin=20; GoalTrustMax=35; DefeatMinMinutes=720; DefeatMaxMinutes=1440; MaxCompanions=2; CompanionGraceDays=3`.

**Capacity constants** (`SimWorld`): `SlotsPerPlayableNode=80` (65 resident + 15 reserve: migration, heirs, reinforcements, authored-pack injection), `RumorSlots=6, MemorySlots=4, EdgesPerCharacter=8, SecuritySlotsPerNode=16, InfoPacketCapacity=1024, ChronicleCapacity=256, MaxNodes=16` (6 Playable + ≤4 AbstractExternal at start, rest = Dynamic Graph Append headroom). Character index `c = node.CharBlockStart + local`; travelers keep `c`, only `CurrentNode` changes. External agents spawn into the target playable node's reserve slots.

**RNG:** stateless `DetRng.Hash(seed, entityId, tick, channel)` = SplitMix64 finalizer over `seed ^ (entity*0x9E3779B97F4A7C15) ^ (tick<<20) ^ channel` — used by all per-character logic (order-independent ⇒ LOD parity). `RngState.NextU64()` (XorShift64*) only inside barriers (fixed order). Channels: `const int ChDecide=1, ChRumor=2, ChBetray=3, ChGoal=4, ChDefeat=5, ChAppend=6, ChMigrate=7`.

**Snapshot schema v1** (`BinaryWriter` → `GZipStream(CompressionLevel.Fastest)`): header `uint Magic=0x4D495343 'CSIM'; ushort Version=1; ushort Flags; long Tick; RngState; SimClock fields; int NodeCount, LinkCount, CharCount, EdgeCount, PacketHead`; then sections in order: Nodes, Links, Characters, PlayerRelations, Goals, Rumors, Memories, Edges (+`EdgeStart[]`), SecuritySlots, Packets, Chronicle; trailer `ulong Fnv1a64` of uncompressed payload. Every field written explicitly (`w.Write(x)`), no reflection. Budget @6 nodes (480 chars): raw ≈ 330 KB, gzip ≤ 300 KB (expected ~90 KB). Save = (1) main thread `SnapshotBuffer.CaptureFrom(world)`: `Array.Copy` into preallocated mirror arrays, **<1 ms**, 0 alloc; (2) background `Task` encodes to `path.tmp`, `Flush(true)`, then `File.Replace(tmp, path, path.bak)` (or `File.Move` if absent) = atomic. Load rejects bad magic/version/hash with error string; future versions add `ReadV2` + migrate.

## 2. Patched math (Worker B owns; ✱ = flaw fix)
- Courage: `C_eff = Clamp(CBase − 0.6·Fear − 0.25·Stress + W_bond, 0, 100)`; `W_bond = max Weight` of Kin/Friend edges to present companions ×0.2.
- Perceived ethics: `Ê ← (1−α·conf)·Ê + (α·conf)·A`, `α·conf` clamped to [0,1]; components clamped [−1,1]. Starts at `Ê=0` (no knowledge).
- ✱(a) **Smoothed alignment:** `M_align = Clamp( (E·Ê) / ( max(‖E‖, 0.1) · sqrt(‖Ê‖² + 0.5²) ), −1, 1 )`. One action (α·conf=0.1, ‖A‖=1) ⇒ ‖Ê‖=0.1 ⇒ `|20·M| ≤ 3.93` (was ±20). Saturates only with sustained evidence.
- Friendship: `S = Clamp(0.25·I + 0.55·T + 20·M_align + 0.15·R_T^perc − P, −100, 100)`; spam brake `ΔI = Δbase / (1 + 0.8·n²)`, `n=SpamCounter++` per interaction, ✱ `SpamCounter −= SpamDecayPerDay` at day barrier (no permanent lockout).
- Bond hysteresis: enter `Friend` iff `S≥70 ∧ T≥45 ∧ (M≥0.15 ∨ B_faith≥60)`; leave iff `S<50`. Faith: confirmed crime rumor `ΔB = −sev·(1.2 − 0.5·loyalty)`; on `B→0` once: `T *= 0.5`.
- Betrayal (eval when `S<50` or `‖ΔÊ‖>0.85`): `K = 0.4·(100−S) + 30·(−e₃) + 0.3·F_enemy + 25·‖ΔÊ‖`; `K≥55 ⇒ Compromised`. Daily `ΔPlot = Clamp(5 + 0.1·(K−55), 2, 15)`; each crossing of 25/50/75/100 spawns a clue (`Clue0..3`); 50–99 ⇒ leak flag on node; turn-coat at 100 only if `Ai != PlayerControlled` (or confrontation flag).
- Utility: `U(a) = BaseWeight(a) · Π_k Curve_k(State_k) · PersonalityMod(a,E) · G_fear(a)`, `f_surv(x) = Pow25(x/100)·100`, `need = max(Hunger, Thirst)`, `G_fear = C_eff/100` for exposed actions, `1` for Hide/Flee.
- ✱(b) **Hard survival floor:** survival actions use `G_fear' = max(G_fear, f_surv(need)/100)`; if `need ≥ SoftFloor(70)`: `U(Hide|Flee) *= 1 − f_surv(need)/100`; if `need ≥ HardFloor(90)`: argmax **restricted to survival set** (fear only picks the safest of them: Forage/Eat before StealFood; StealFood allowed if `e₁<0.85 ∨ need≥95`). Fear paralysis can never starve an agent. Tie-break: ±2% jitter from `DetRng.Unit(…,ChDecide)`, then lower `ActionId`.
- Blocked goals: `Blocker==None ⇒ self-execute`; player removing blocker ⇒ `T += Lerp(20,35, DetRng.Unit(…,ChGoal))`.
- Tactical (exposed for Phase 2): `M_cd = 1 + 0.005·max(0,Fear−40) + 0.003·max(0,Stress−50)`; `M_noise = 1 + 0.006·max(0,Fear−50)`; kill-lock iff edge Kin/Friend `Weight≥75` or `e₁≥0.85`.
- Rumors: `conf *= 0.85` per hop; unknown actor & `R_T<−50` ⇒ `P_blame = Clamp((−R_T−50)/70, 0, 0.7)`. Impulse `I_d = I₀·0.45^d·W_edge/100`, stop `d≥3`, Drama Cap = top-2 affected get major reactions.
- Vacuum: leader death ⇒ `VacuumMinutes=4320`; heir `Merit = 0.4·R_T,local + 0.3·CBase + 0.3·FactionSupport`, highest Alive resident wins (ties → lower `CharacterId`).
- ✱(d) **Pure-C# distance:** `NodeGrid` (static content, not snapshotted): `byte[] Walk` (≤256×256, 1 m cells), `byte[] Zone` (≤64 zones), `ushort[] ZoneMinutes[Z·Z]` precomputed by grid BFS between zone portals at load. `TravelMinutes(cellA,cellB) = same zone ? octile(a,b)/WalkMps/60 : ZoneMinutes[za·Z+zb]`. Inter-node: Dijkstra over `WorldLink.TravelMinutes` with caller scratch. **No `UnityEngine.AI.NavMesh` in Core**; Phase 2 Editor bakes NavMesh → grid bytes and validates ±20% path-length parity on 200 samples.

## 3. Time & LOD (✱(c) Dual-Speed Clock; Worker A clock, Worker C scheduler)
- Canonical tick = **1 game minute** (`long Tick`). `SimClock{long Tick; double Accum; float Scale; long JumpTarget; JumpReason Jump}`; `Advance(realSec)` adds `realSec·GameMinutesPerSecond·Scale` (default 0.06 ⇒ 1 game h ≈ 16.7 real min; planning `Scale=0` or `0.05`) and returns whole ticks. Scale changes only via `SimCommands.SetTimeMode` (presentation never writes clock).
- Explicit jumps: Travel = route minutes; Rest = 60–720; Defeat = `720 + Hash(…,ChDefeat)%721` (12–24 h). While `JumpTarget>Tick`, `Advance` is ignored and `CatchUp(CatchUpStepsPerFrame)` runs (24 h × 480 chars ≈ 691k steps ≈ 12 frames behind a fade).
- **Exact LOD parity by construction:** `StepOne(c)` advances one character exactly +1 tick reading only its own records, its `CurrentNode` record, `Config`, `DetRng.Hash(seed, CharacterId, tick, ch)`; writes only its own records; cross-entity effects go to `EventQueue` keyed `(tick, sourceId, localSeq)`. Tiers (Active 0.15 s / SameVillage 1.5 s / Background 10 s round-robin 30 per frame) change **when** `EnsureAt(c,t)` runs, never **what** it computes.
- Barriers: hour (`Tick%60==0`) and day (`%1440==0`) require every Alive char at `LastSimTick==T` (scheduler forces `AdvanceAllTo(T)`, budgeted). Hour: drain events ≤T, `RumorPropagation.HourStep`, impulses. Day: goals, betrayal plot, spam decay, vacuum, `EnemyAdaptation.DailyStep`, security slots, migration into reserve slots (ghost-village refill), chronicle. Barrier order = node index, then char index.
- If pending ticks × chars > budget (e.g. debug Scale), scheduler auto-enters CatchUp mode.
- ✱(e) **Phase 2 note:** `CharacterViewPool` capacity **≥96** (80 node slots + player + 2 companions + ≤13 visitors/couriers/reinforcements); prewarmed, never `Instantiate/Destroy` at runtime.

## 4. Three-way disjoint file split (no shared files; signatures frozen)
**Integration order:** A lands `Data/*` + `State/SimWorld.cs` first (types exactly as §1); B and C compile against them. Each worker writes only its own test file; C owns the harness/runner.

### Worker A — "schema" (`Data/ State/ Rng/ Time/ Persistence/`, + asmdef)
Files: `Core.Simulation.asmdef`, `Data/Enums.cs`, `Data/Vec4f.cs`, `Data/SimConfig.cs`, `Data/CharacterRecord.cs`, `Data/MemoryRecords.cs` (`TransientRumor, PermanentMemory`), `Data/RelationRecords.cs` (`PlayerRelationRecord, RelationshipEdge`), `Data/WorldNodeRecord.cs` (`WorldNodeRecord, WorldLink, BreachReport, NodeSeed`), `Data/SecuritySlotState.cs`, `Data/InfoPacket.cs`, `Data/BlockedGoal.cs`, `Data/WorldChronicle.cs` (`ChronicleEntry, WorldChronicle`), `State/SimWorld.cs`, `Rng/DetRng.cs` (`DetRng, RngState`), `Time/SimClock.cs`, `Persistence/SnapshotBuffer.cs`, `Persistence/SnapshotCodec.cs`, `Persistence/SnapshotStore.cs`; test `Tests/CoreSimulation/SchemaPersistenceTests.cs`.
```csharp
public sealed class SimWorld { // public fields = SSoT arrays from §1 + int NodeCount, LinkCount, EdgeCount, PacketHead, CharacterCount; SimConfig Config; RngState Rng; SimClock Clock; WorldChronicle Chronicle; int[] EdgeStart;
  public static SimWorld Create(in SimConfig cfg, ulong seed, NodeSeed[] playable, NodeSeed[] external, WorldLink[] links, int linkCount);
  public int AppendPlayableNode(in NodeSeed seed, WorldLink[] links, int linkCount); // grows +80 chars, reveals fog, seeds 6–10 cross-node edges via ChAppend
  public int AllocateReserveSlot(int node);          // -1 if full
  public void RebuildEdgeIndex();                    // CSR by SourceId; barrier/append only
  public int EdgeBegin(int c); public int EdgeEnd(int c);
  public static int RumorBase(int c); public static int MemoryBase(int c); }
public static class DetRng { public static ulong SplitMix64(ref ulong s); public static ulong Hash(ulong seed, int entity, long tick, int ch); public static float Unit(ulong seed, int entity, long tick, int ch); }
public struct RngState { public ulong WorldSeed, Stream; public ulong NextU64(); public float NextUnit(); }
public struct SimClock { public long Tick, JumpTarget; public double Accum; public float Scale; public JumpReason Jump; public int Day { get; } public int MinuteOfDay { get; }
  public int Advance(double realSeconds, in SimConfig cfg); public void RequestJump(int minutes, JumpReason r); public bool InJump { get; } }
public sealed class SnapshotBuffer { public SnapshotBuffer(SimWorld sizedFrom); public void CaptureFrom(SimWorld w); public int RawBytes { get; } }
public static class SnapshotCodec { public const uint Magic = 0x4D495343; public const ushort Version = 1;
  public static void Write(BinaryWriter w, SnapshotBuffer b); public static bool TryRead(BinaryReader r, SimWorld into, out string error); }
public static class SnapshotStore { public static void WriteAtomic(string path, SnapshotBuffer b); public static Task SaveAsync(string path, SnapshotBuffer b);
  public static bool TryLoad(string path, SimWorld into, out string error); public static byte[] ToBytes(SnapshotBuffer b); public static ulong StateHash(SimWorld w); }
```

### Worker B — "brain" (`Math/ Psyche/ Social/ AI/ Info/ Causality/ Space/`)
Files: `Math/SimMath.cs`, `Psyche/PsycheMath.cs`, `Psyche/Physiology.cs`, `Social/FriendshipModel.cs`, `Social/BetrayalModel.cs`, `AI/UtilityBrain.cs`, `AI/BlockedGoalSystem.cs`, `AI/TacticalModifiers.cs`, `Info/RumorPropagation.cs`, `Causality/ImpulseDamper.cs`, `Causality/LeadershipVacuum.cs`, `Space/NodeGrid.cs`, `Space/WorldTravel.cs`; test `Tests/CoreSimulation/MathBehaviorTests.cs`.
```csharp
public static class SimMath { Clamp(float,float,float); Clamp01(float); Pow25(float); Lerp(float,float,float); }
public static class PsycheMath { public static float EffectiveCourage(in CharacterRecord c, float bondWeight, in SimConfig k);
  public static void UpdatePerceivedEthics(ref Vec4f ehat, in Vec4f action, float alpha, float conf);
  public static float MoralAlignment(in Vec4f e, in Vec4f ehat, in SimConfig k); }
public static class Physiology { public static void StepMinute(ref CharacterRecord c, ActionId current, in WorldNodeRecord n, in SimConfig k); } // needs, decay, DeprivedTicks→Dead
public static class FriendshipModel { public static float Score(in CharacterRecord c, in PlayerRelationRecord r, float perceivedTrust, in SimConfig k);
  public static float SpamDampedDelta(float baseDelta, int n, in SimConfig k); public static void ApplyInteraction(ref PlayerRelationRecord r, float baseDelta, in SimConfig k);
  public static void ApplyCrimeRumor(ref PlayerRelationRecord r, float severity, float loyalty, in SimConfig k);
  public static BondState EvaluateBond(in CharacterRecord c, ref PlayerRelationRecord r, float perceivedTrust, in SimConfig k); public static void DailyDecay(ref PlayerRelationRecord r, in SimConfig k); }
public static class BetrayalModel { public static float Propensity(in CharacterRecord c, float sFriend, float enemyPressure, float deceptionDelta, in SimConfig k);
  public static bool DailyPlotStep(ref PlayerRelationRecord r, float k, short nextClueId, in SimConfig cfg); // true = clue spawned
  public static bool CanTurnCoat(in CharacterRecord c, in PlayerRelationRecord r, bool atConfrontation); }
public static class UtilityBrain { public static ActionId Decide(in CharacterRecord c, in WorldNodeRecord n, in SimConfig k, ulong seed, long tick, out float bestU);
  public static float Score(ActionId a, in CharacterRecord c, in WorldNodeRecord n, in SimConfig k); public static bool IsSurvival(ActionId a); }
public static class BlockedGoalSystem { public static BlockerType Evaluate(in CharacterRecord c, in BlockedGoal g, in WorldNodeRecord n, long tick);
  public static float ResolveBlocker(ref BlockedGoal g, ref PlayerRelationRecord r, BlockerType removed, ulong seed, int charId, long tick, in SimConfig k); }
public static class TacticalModifiers { CooldownMultiplier(float fear, float stress); NoiseMultiplier(float fear); IsKillLocked(SimWorld w, int actor, int target); }
public static class RumorPropagation { public static int Emit(SimWorld w, in InfoPacket p); public static void HourStep(SimWorld w); public static float BlameProbability(float repTrust, in SimConfig k); }
public sealed class ImpulseDamper { public ImpulseDamper(int capacity); public int Propagate(SimWorld w, int sourceChar, float impulse0, out int top1, out int top2); } // owns scratch
public static class LeadershipVacuum { public static float Merit(float localTrust, float cBase, float factionSupport); public static void DailyStep(SimWorld w, int node); }
public sealed class NodeGrid { public static NodeGrid FromBytes(int w, int h, byte[] walk, byte[] zone); public void BuildZoneTable(); public int ZoneCount { get; }
  public int TravelMinutes(int cellA, int cellB, float walkMps); }
public sealed class WorldTravel { public WorldTravel(int maxNodes); public int TravelMinutes(SimWorld w, int nodeA, int nodeB); } // Dijkstra, owns scratch
```

### Worker C — "orchestrator + tools + tests" (`Sim/ Content/ Tools/`, `Tests/CoreSimulation/` runner)
Files: `Sim/EventQueue.cs`, `Sim/CharacterStepper.cs`, `Sim/BarrierSystems.cs`, `Sim/SimScheduler.cs`, `Sim/SimCommands.cs`, `Sim/EnemyAdaptation.cs`, `Content/ContentManifest.cs`, `Content/ContentValidator.cs`, `Tools/HeadlessWorldSimulator.cs`; tests `Tests/CoreSimulation/RunCoreSimTests.ps1`, `TestHarness.cs`, `Program.cs`, `SchedulerParityTests.cs`, `HeadlessValidatorTests.cs`, `ZeroGcTests.cs`.
```csharp
public struct SimEvent { public long Tick; public int SourceId, LocalSeq, A, B; public byte Kind; public float Value; }
public sealed class EventQueue { public EventQueue(int capacity); public bool Push(in SimEvent e); public bool TryPopUntil(long tick, out SimEvent e); public int Count { get; } } // binary heap, fixed cap
public static class CharacterStepper { public static void StepOne(SimWorld w, EventQueue q, int c); } // Physiology every tick; Decide when (Tick + CharacterId) % DecisionCadenceTicks == 0
public sealed class BarrierSystems { public BarrierSystems(SimWorld w); public void Hour(SimWorld w, EventQueue q); public void Day(SimWorld w, EventQueue q); }
public sealed class SimScheduler { public SimScheduler(SimWorld w); public SimWorld World { get; } public EventQueue Events { get; }
  public void SetActiveNode(int node); public void SetTier(int c, LodTier t); public LodTier GetTier(int c);
  public void Frame(double realSeconds);                       // per Unity frame
  public bool CatchUp(int maxCharacterSteps);                  // true when jump complete
  public void EnsureAt(int c, long tick); public void AdvanceAllTo(long tick); }
public static class SimCommands { SetTimeMode(SimScheduler s, float scale); PlayerInteract(SimScheduler s, int c, float baseDelta);
  ReportPlayerAction(SimScheduler s, int node, int witness, in Vec4f action, float alpha, float severity, bool actorKnown);
  RemoveBlocker(SimScheduler s, int c, BlockerType b); PlayerDefeated(SimScheduler s, int node, in BreachReport r); BeginTravel(SimScheduler s, int toNode); Rest(SimScheduler s, int minutes); }
public static class EnemyAdaptation { public static void OnPlayerDefeated(SimWorld w, int node, in BreachReport r); public static void DailyStep(SimWorld w); } // activates pre-authored slots countering r.Kind, reinforcements via AllocateReserveSlot
public sealed class ContentManifest { public NodeSeed[] Nodes; public WorldLink[] Links; public ClueDef[] Clues; public RoleDef[] Roles; public SecuritySlotDef[] Slots; }
public struct ClueDef { public int ClueId; public bool Critical; public byte RouteKind0, RouteKind1, RouteKind2 /*Living,CorpseOrHome,AllyOrMarket*/; public int HolderRole0, HolderRole1, HolderRole2; }
public struct RoleDef { public int RoleId; public short Node; public byte Pillar; public bool IsLeader; public int HeirRole0, HeirRole1; }
public struct SecuritySlotDef { public short Node; public byte SlotIndex, Counters; }
public struct ValidationIssue { public string Rule; public string Detail; }
public static class ContentValidator { public static int Validate(ContentManifest m, List<ValidationIssue> issues); }
public struct HeadlessReport { public int Days; public long Ticks; public double ElapsedMs; public int Deaths, Compromised, Friends, VacuumsResolved, NaNs, InvariantViolations; public ulong StateHash; }
public sealed class HeadlessWorldSimulator { public HeadlessReport Run(SimWorld w, int days, bool chaosMonkey); } // chaos: leader kill d3, crime rumors daily, defeat d10
// Tests/CoreSimulation/TestHarness.cs (frozen for A/B):
public delegate void TestFn(); public sealed class TestRegistry { public void Add(string name, TestFn fn); }
public static class Check { True(bool, string); Near(float, float, float tol, string); Eq(long, long, string); }
// each test file: public static class XxxTests { public static void Register(TestRegistry r) { ... } }
```
**`RunCoreSimTests.ps1`:** (1) guard: `Select-String` over `Assets/_Project/Core/Simulation/**/*.cs` for `UnityEngine|UnityEditor|System.Reflection|Newtonsoft` ⇒ exit 1; asmdef `noEngineReferences` must be `true`. (2) Compile Core + `Tests/CoreSimulation/*.cs` with Roslyn `csc.dll` (reuse SDK/reference resolution from `Tests/Foundation/RunKernelTests.ps1`), `-langversion:9 -optimize+ -unsafe- -nullable:disable`, to `Temp/CoreSimTests/CoreSimTests.dll` (+ `runtimeconfig.json`). (3) `dotnet CoreSimTests.dll [-Filter x]`; prints `PASS/FAIL name (ms)`; exit code = failures.

## 5. Content Validator rules (C)
1. **Rule of Three Clues:** every `Critical` clue has 3 routes with 3 *distinct* kinds {LivingHolder, CorpseOrHome, AllyOrBlackMarket}; holders are **roles** (never char IDs); every LivingHolder role has ≥1 heir.
2. **Pillars:** each Playable node has all 6 pillars with initial value 20–100 and ≥1 role per pillar; exactly 1 `IsLeader` role with ≥2 heirs (role-based casting).
3. **Graph:** no self/duplicate links; all Playable mutually reachable; `TravelMinutes ∈ [30, 2880]`; each AbstractExternal links ≥1 Playable via `BorderGateNode`; simulated append of a 7th node keeps connectivity and yields 6–10 cross-node edges.
4. **Capacity/slots:** 40 ≤ `ResidentCount` ≤ 65; ≥1 `SecuritySlotDef` per (node, BreachKind) used by the node; `SlotIndex < 16`.

## 6. Invariant & zero-GC test checklist (gates for Phase 1 exit)
- [A] Snapshot round-trip ⇒ identical `ToBytes`; gzip ≤ 300 KB @6 nodes; `CaptureFrom` median < 1 ms (100 runs), 0 alloc; bad magic/version/hash rejected; `File.Replace` atomic path tested.
- [A] `DetRng.Hash` stable golden values; `RngState` never 0; `AppendPlayableNode` grows exactly +80 chars, 6–10 edges, `RebuildEdgeIndex` CSR consistent (no self edges, weights in range).
- [B] ✱(a) one action ⇒ `|20·M_align| ≤ 4`; `M ∈ [−1,1]`, finite for `E=0, Ê=0`. ✱(b) `Hunger=95, Fear=100, CBase=0` ⇒ `Decide ∈ survival set`; need 75 ⇒ `U(Hide)` suppressed.
- [B] Spam brake monotone; hysteresis: 1,000 noisy steps around S∈[50,70] ⇒ ≤1 transition; faith collapse halves T once; `CanTurnCoat` false while `PlayerControlled`; P_blame ≤ 0.7; impulse stops at d=3; ✱(d) grid distances symmetric, zero for same cell, Dijkstra matches brute force.
- [C] ✱(c) **LOD parity:** world X (all Active, step every tick) vs world Y (random tiers, random budgets 1..5000) after 3 days ⇒ equal `StateHash`; Defeat jump 12–24 h; Scale=0 freezes ticks.
- [C] Determinism: two runs same seed ⇒ equal hash; different seed ⇒ different. Headless 30 days, 6 nodes × 65 residents, chaos on: **≤ 2000 ms** (Release), `NaNs==0`, `InvariantViolations==0`.
- [C] Daily invariants: needs ∈[0,100], ethics ∈[−1,1], S∈[−100,100], B_faith∈[0,100], Plot∈[0,100]; Dead never steps/decides; reserve slots unique; no `Friend` with `T<45` at entry; every Alive char `LastSimTick==T` at barriers.
- [C] **Zero-GC:** after warm-up, `GC.GetAllocatedBytesForCurrentThread()` delta == 0 across 1 game day of `Frame()` + a 24 h `CatchUp` (save excluded). Validator: fixture with a 2-route clue / disconnected node / 66 residents ⇒ each flagged.
