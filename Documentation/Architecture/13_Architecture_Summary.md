# 13 — الملخص المعماري المرجعي (`Architecture Summary` — As-Is @ `835abe5`)

> **آخر تحديث:** `2026-12-20` عند commit `835abe5` (بعد إزالة أصول الـ 3D، والتحول إلى نواة `Core.*` السببية والاقتصاد الحي والقوافل والقرى الست).
> **تنبيه للوكلاء:** استخدم **Graphify** أولًا (`graphify_find`, `graphify_callers`, `graphify_impact`) للاستعلام عن الكود المرفوع على `main` (`albrikimohanad-code/big-plan`) قبل `rg` أو `read_file`.

---

## 1. الصورة الكاملة في 30 ثانية

- **المحرك والبيئة:** `Unity 6000.7.0f1` + `URP 17.7.0` + `Input System` (`Assets/InputSystem_Actions.inputactions`, `activeInputHandler: 1`) + `uGUI` + `com.unity.pipeline`.
- **الحل (`big plan.slnx`) — 4 تجميعات فقط:**
  1. **`Core.Simulation`** (`Assets/_Project/Core/Simulation/`, C# نقي، صفر `UnityEngine`، صفر GC في المسارات الساخنة):
     - **Data:** `SimConfig`, `WorldNodeRecord` (يشمل `Treasury`, `Till`, `Stock*`, `Price*`, `UnpaidDays`, `B0..B2`, `PatrolIssuerId/Zone/Reason/Urgency/ExpiryTick`), `CharacterRecord` (يشمل `FamilyId`, `Profession`, `JobSite`, `Coins`, `FoodPts`, `WorkMin`, `ToolDur`, `Energy`, `LastReason`, `CurrentAction`), `CaravanRecord`, `GoodId` (8 سلع بما فيها `Timber` و`Salt`), `ProfessionId` (11 مهنة), `RelationRecords`, `MemoryRecords`, `SecuritySlotState`, `WorldChronicle`.
     - **State & Time & RNG:** `SimWorld`, `SimClock`, `DetRng`.
     - **AI & Causality:** `UtilityBrain` (`Score()` و`Decide()` موحّدان عبر `ScoreSingle` + `DecisionContext` + `AggressiveInlining`)، `CausalEnums` (`DecisionReason`, `DirectiveReason`, `CausalLabels`), `CausalUtility` (`Energy`, `DarkRisk`, طلب كل مهنة، الغياب/التأخر السببي، حفظ `skipReason`)، `CommandChain` (أوامر `PatrolDirective` من `LeaderId` أو أقدم `Guard`، احترام `PatrolExpiryTick`، وطاعة الحراس وفق الأخلاق والرواتب والطاقة)، `BlockedGoalSystem`, `TacticalModifiers`, `ImpulseDamper`, `LeaderScoring`, `LeadershipVacuum`.
     - **Economy:** `EconomyRules`, `EconomyInit`, `EconomySystem`, `CaravanSystem` (14 مسارًا و`EscrowCoins` لحفظ الكتلة النقدية `100000/100000`).
     - **Psyche / Social / Info:** `Physiology`, `PsycheMath`, `FriendshipModel`, `BetrayalModel`, `RumorPropagation`.
     - **Space:** `SimZones` (19 منطقة `0..18`: `0..5` منازل عائلية، `6..11` الأساسية، `12..18` `Bakery/Mine/Smithy/Clinic/Barracks/Manor/TradeGate`)، `NodeGrid`, `WorldTravel`.
     - **Sim:** `SimScheduler`, `CharacterStepper` (`StepSpan` == `StepOne` بتًا)، `BarrierSystems` (`Hour` يستدعي `RumorPropagation`, `_economy`, `CaravanSystem`, `CommandChain.EvaluateAll`)، `EnemyAdaptation`, `EventQueue`, `SimCommands`.
     - **Persistence:** `SnapshotBuffer`, `SnapshotCodec` (**`Version = 4`**)، `SnapshotStore` (`StateHash`).
     - **Content / Tools:** `ContentManifest`, `ContentValidator`, `HeadlessWorldSimulator`.
  2. **`Core.Data`** (`Assets/_Project/Core/Data/`): `GreyboxMaterialPalette`, `SimConfigAsset`, `SkillCatalogAsset`, `SpecialistSkillCatalog`, `StoryChapterCatalog`, `VillageWhiteboxAsset`, `IConfigProvider`, `AddressablesConfigProvider`.
  3. **`Core.Presentation`** (`Assets/_Project/Core/Presentation/`):
     - **Bridge:** `SimBridge`, `PresentationEventBus`.
     - **Pooling (قراءة فقط):** `CharacterViewPool` (`Capacity=96`), `CharacterViewRig`, `NavPathBudget`, `VillageLiveSyncController`, `VillageLifePresenter` (يعكس `ch.CurrentAction == Work` بدقة 1:1 مع `CarryDot` + حركة عمل `4.5 Hz` + `StateQuad`)، `CaravanPresenter`.
     - **Gameplay:** `PlayerMotor`, `PartyController`, `UniversalActionExecutor`, `CampaignGameLoop`, `CampaignHudOverlay`, `ChapterTracker`, `TravelController`, `PlayerDefeatController`, `VillageInteractable`, `ActivityZone`, `FamilyHomeZone`, `RecoveryAnchor`.
     - **Stealth:** `GuardAwarenessController` (يتبع `PatrolDirective` النشطة عند وجود قائد ورواتب غير متوقفة، مع احتياط `PatrolWaypoints`)، `VisionConeSensor`, `SoundField`, `AlarmNode`, `RestrictedZone`, `LanternNode`, `CoverVolume`, `CrowdZone`, `NoiseMaskZone`, `HidingSpot`, `ShadowVolume`, `SecurityAdaptationController`, `SecuritySlotMarker`.
     - **Input / UI / Tactics / Rendering / Persistence:** `InputRouter`, `GreyboxHud`, `ContextualInteractPrompt`, `SocialWebController`, `SocialWebGraphView`, `SocialWebInspectorPanel` (يعرض `Action`, `Energy`, `Why: LastReason`, وأمر القرية `Order`), `SocialWebPools`, `TacticalPlanner`, `TacticalPreviewRenderer`, `WallCutoutController`, `SaveLoadController`.
  4. **`Core.Editor`** (`Assets/_Project/Core/Editor/`): `CorePlayEntry`, `MultiVillageSceneBuilder` (يبني `V2..V6` من `SimZones` مباشرة ويزيّن `V1` موضعيًا دون مسح جدرانك اليدوية)، `NodeGridBaker`, `WhiteboxVillageBuilder`, `WhiteboxVillage02Builder`, `Phase2SmokeChecks..Phase5SmokeChecks`.

---

## 2. المشاهد الفاعلة (`Assets/_Project/Core/Scenes/`)
- `Whitebox_Village01.unity` (`100×100` تعديلات يدوية + `Whitebox_Village01/NavMesh-VillageFloor.asset` المرجعي `guid: 63a8faba0db828547abb4ba4b4708fa9`)
- `Whitebox_Village02.unity` (`River Port`, `72×72`) .. `Whitebox_Village06.unity` (`Salt Oasis`, `84×84`) + ملفات `*_NodeGrid.json`.
- **تحذير مواد:** بعد إعادة بناء `V2..V6` عبر `MultiVillageSceneBuilder.BuildAllMenu()`، تأكد من بقاء `null(B/V/Q)=0/0/0` على `CharacterViewPool` (`fix_all6_mats` أو التحقق داخل `MultiVillageSceneBuilder`).

---

## 3. القواعد الحمراء (`Invariants`)
1. **صفر `UnityEngine` وصفر GC** داخل `Core.Simulation`؛ أي تغيير في `CharacterStepper` يجب أن يبقي `StepSpan` == `StepOne` بتًا (`Scheduler.LodParity_3Days_ExactHash`).
2. **حفظ الكتلة النقدية:** `EconomyRules.SumTotalMoney(w) == w.MoneySupply` (`100000/100000`).
3. **العرض مرآة قراءة فقط:** لا يكتب `Core.Presentation` في حالة المحاكاة، ولا يضيف تجاوزًا بصريًا مزيفًا (`isWorking = ch.CurrentAction == Work`).
4. **صفر كود ميت/متناقض:** مسار واحد في `SimZones` (4 معاملات + `node`) ومسار واحد في `UtilityBrain` (`ScoreSingle` + `DecisionContext`).
5. **أدوات ممنوعة في `Core/Presentation`:** `Time.timeScale=`, `FindAnyObjectByType`, `RaycastAll`, `new Material\b` (حتى في التعليقات)، `MaterialPropertyBlock`.
6. **حماية التعديل في `V1`:** لا تمسح الأرضية أو الجدران اليدوية في `Whitebox_Village01.unity`.

---

## 4. بوابات التحقق
- **اختبارات النواة (`61/61 PASS` عند `835abe5` — `30d = 1774.2 ms`, `ZeroGC = 0 B`, `Snapshot v4 = 0.015 ms`):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "Tests\CoreSimulation\RunCoreSimTests.ps1"
  ```
- **فحص المشاهد في Unity:** `Phase2SmokeChecks`, `Phase3SmokeChecks`, `Phase4SmokeChecks`, `Phase5SmokeChecks` عبر `unity.exe command script eval`، ثم التحقق من `consoleErrors: 0`.
