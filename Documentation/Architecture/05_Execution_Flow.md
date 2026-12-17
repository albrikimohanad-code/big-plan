# 05 — تدفق التنفيذ (`Execution Flow`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [03_System_Architecture.md](03_System_Architecture.md) | [06_Data_Flow.md](06_Data_Flow.md) | [08_Simulation_Systems.md](08_Simulation_Systems.md)

---

## 1. تهيئة المحرر قبل التشغيل (Edit-Mode Initialization)

1. عند فتح المشروع أو بعد كل Domain Reload في Unity Editor:
   - `FoundationPlayEntry` (`FoundationSceneEditors.cs:6-28`) عبر `[InitializeOnLoad]` و`[InitializeOnLoadMethod]` يجدول `EditorApplication.delayCall` لتعيين `EditorSceneManager.playModeStartScene = Assets/_Project/Foundation/WorldFoundation.unity` (`L14-15`)، ثم يستدعي `SyncBuildScenes()` (`L27-51`) الذي يضيف مشاهد القرى في `EditorBuildSettings.scenes` **في الذاكرة**.
   - `SandyanLevelBuilderInitializer` (`SandyanLevelBuilder.cs:11-26`) عبر `[InitializeOnLoad]` يفحص `EditorPrefs.GetBool("Sandyan_Scale_Fix_Done_v2", false)`؛ إذا لم يكن مضبوطًا ينفذ `BuildMasterLevel()` تلقائيًا.

---

## 2. إقلاع اللعبة الفعلي (`WorldFoundation.unity` Play Mode)

### المرحلة أ: `Awake()` — إنشاء المحاكاة وتجهيز الموجّه
1. **`WorldFoundationRunner.Awake()`** (`WorldFoundationRunner.cs:4, 34-40`, `[DefaultExecutionOrder(-1000)]`):
   - يستدعي `Initialize(Definition, Experiment)` (`L41-65`).
   - ينشئ `World = new WorldClockClimate(Definition.Settings)` (`L49`)؛ حيث ينسخ الإعدادات عميقًا، يحسب `Minutes = (StartDay - 1) * 1440 + StartHour * 60` (`6:00` يوم `1` = `360` دقيقة)، ويحدث المناخ الأولي لجميع القرى العشر.
   - يستدعي `Survival = Experiment.Create(World)` (`L52`):
     - في الحالة الراهنة لـ `SurvivalExperiment.asset` (`VillageId: Omar`, `Profiles: []`), لا يتطابق أي سجل مع `V_Proto_01..V_Proto_10` في `WorldDefinition.asset`، فينتج `SurvivalExperiment.Create()` (`SurvivalExperiment.cs:124-144`) **10 مواطن فارغة** (`0` مقيمين، `0` موارد، شبكات ملاحة `100x100` مفتوحة).
     - داخل `new SurvivalSimulation(...)` (`SurvivalSimulation.cs:25-103`): يهيئ `CrowdNavigation`, `HabitatState`, `InitializeSocial()`, ويحسب Reflection `configurationHash`. **لا يستدعي `EnsureDefaultEcosystem()`** (`L104`).
   - إذا كان `EnableStoryQuests` (حاليًا `0` في `WorldFoundation.unity:7219`) ينشئ المهمة الافتراضية؛ ثم يستدعي `Survival.InitializeDefaultSquad("v01_p01")` (`L56`) ويشترك بأحداث `HourPassed`, `DayPassed`, `WeatherChanged` (`L59`).
2. **`VillageSceneRouter.Awake()`** (`VillageSceneRouter.cs:26-45`):
   - يحفظ مشهد الأساس (`foundation = gameObject.scene`)، يعرض كائنات الخريطة العامة `ShowOverview(true)`، يعطّل `SinglePlayer` (`L43`)، ويربط `CameraRig.Bind(null)` (`L44`, يجعل `cullingMask = 0`).
3. **`CharacterSelectionModal.Awake()`** (`CharacterSelectionModal.cs:74-78`) — لا يعمل إلا بعد إنشائه في `Start()` أدناه.

> **مسار الإقلاع البديل (`VillageEnvironment.Awake()`, `VillageEnvironment.cs:33-36, 74-147`):**
> إذا شُغّل أحد مشاهد القرى مباشرةً بدون `WorldFoundation.unity`، يتحقق `EnsureBootstrap()` من غياب `WorldFoundationRunner` فينشئ `[AutoBootstrap_WorldRunner]`، يضيف له `WorldFoundationRunner`, `SocialJournalHud` (بدون مراجع UI), `FactionTerritoryView`, يهيئ `Main Camera` بلا `VillageCamera`, ثم يستدعي `EnsureCanvasAndEventSystem()`. في بناء Standalone سيفشل المسار `#else` لأن `Assets/Resources` فارغ.

### المرحلة ب: `Start()` — توليد واجهات الـ UI وفخ شاشة الاختيار
1. **`WorldFoundationRunner.Start()`** (`WorldFoundationRunner.cs:67-74`):
   - يضيف `FactionTerritoryView` إن لم يكن موجودًا على الكائن نفسه (`L69-72`).
   - يستدعي `VillageEnvironment.EnsureCanvasAndEventSystem()` (`L73` $\rightarrow$ `VillageEnvironment.cs:149-197`) الذي يجد أول `Canvas` (`World Overview` في `WorldFoundation.unity`) وينشئ عليه برمجيًا:
     - `CharacterSelectionModal` + `EnsureUIHierarchy()` (`L169-176`)
     - `PlayerSquadHud` + `EnsureSquadUI()` (`L178-185`)
     - `WorldTravelersHud` + `EnsureTravelersUI()` (`L187-194`)
2. **`CharacterSelectionModal.Start()`** (`CharacterSelectionModal.cs:80-90`):
   - يغطي الشاشة بلوحة اختيار البطل (`Tariq Al-Nakhl`, `v01_p01`) ويضع `runner.Paused = true` (`L86`, ويستمر بفرضه كل إطار في `Update()` عند `L96-99`).
   - **الفجوة المؤكدة:** لأن `AutoEnterFirstVillage = 0` (`WorldFoundation.unity:7293`)، لم يُحمل أي مشهد قرية بعد؛ وعند نقر `"SELECT & PLAY"` يستدعي `SelectProtagonistAndPlay("v01_p01")` (`L472-496`) الدالة `SurvivorView.PossessAvatar("v01_p01")` التي تعيد `false` لخلو `SurvivorView.AllViews`.
3. **`VillageSceneRouter.Start()`** (`VillageSceneRouter.cs:46-52`): لا يدخل أي قرية تلقائيًا لأن `AutoEnterFirstVillage == false`.

---

## 3. الانتقال إلى القرى (`VillageSceneRouter.Transition()`)

عند ضغط المستخدم على زر قرية في `FoundationHud.SelectVillage(index)` $\rightarrow$ `VillageSceneRouter.Enter(index)`:

```mermaid
sequenceDiagram
    participant UI as FoundationHud
    participant Router as VillageSceneRouter
    participant Runner as WorldFoundationRunner
    participant SceneMgr as SceneManager
    participant Env as VillageEnvironment
    participant Cam as VillageCamera

    UI->>Router: Enter(index)
    Router->>Runner: TransitionInProgress = true
    Router->>Cam: Bind(null)
    Router->>Runner: World.SelectVillage(-1)
    Router->>SceneMgr: UnloadSceneAsync(loaded)
    Router->>SceneMgr: LoadSceneAsync(entry.Path, Additive)
    SceneMgr-->>Router: Scene loaded
    Router->>Env: Find VillageEnvironment and verify VillageId
    Router->>SceneMgr: SetActiveScene(loaded)
    Router->>Runner: World.SelectVillage(target)
    loop while VillagePendingTicks(id) > 0
        Note over Router,Runner: Paused -> UpdateRealtime else wait Runner.Update()
    end
    Router->>Cam: Bind(Environment)
    opt target == PlayerHomeVillageIndex
        Router->>Cam: SetTrackingTarget(SinglePlayer)
    end
    Router->>Runner: TransitionInProgress = false
```

- **سلوك حرج موثق (`VillageSceneRouter.cs:75-87`):** يُصفَّر `CurrentVillage = -1` قبل محاولة حفظ موضع `SinglePlayer` (`L81`)، لذا لا يُحفظ موضع اللاعب أبدًا عند الخروج.

---

## 4. حلقة التنفيذ لكل إطار (`Frame Execution Loop`)

```mermaid
flowchart TD
    UPD["1. WorldFoundationRunner.Update() [Order -1000]"]
    UPD --> |Paused?| RET1["توقف Clock & Survival"]
    UPD --> |Active| ADMIT["حساب admitted عبر MaxGameMinutesPerFrame\nو MaxVillageLagTicks و EMA SimulationBudget"]
    ADMIT --> WADV["World.Advance(admitted, Speed)\n[تحديث الساعة + حواف الساعة/الطقس + LOD المناخي]"]
    WADV --> SURV["Survival.UpdateRealtime(MaxSurvivalTicksPerFrame, SimulationBudgetMs)"]

    SURV --> TRANSIT["TickWorldTransit(transitTime, StepMinutes)\n[تحديث القوافل والمهاجرين حتى world.Minutes]"]
    TRANSIT --> RR["حلقة Round-Robin على القرى (dispatchCursor)\nحتى انتهاء الميزانية 6ms أو maxTicks"]
    RR --> CATCH["CatchUp(i, CompletedTicks + 1) [نبضة 1 ثانية لعبة = 1/60 دقيقة]"]

    CATCH --> C1["1. World.SampleClimate(tickMidpoint)"]
    C1 --> C2["2. SocialTick(...) أو نمو بسيط للموارد"]
    C2 --> C3["3. DecideCircadian (أو Decide) بترتيب دوار"]
    C3 --> C4["4. MoveResidents (10 خطوات فرعية 0.1s + MotionSampled)"]
    C4 --> C5["5. Step (الفيزيولوجيا والاحتياجات والموت)"]
    C5 --> C6["6. UpdateTacticalPerception (الرؤية والضوضاء والتنبيه)"]
    C6 --> C7["7. TickCausalQuests (المهام السببية)"]
    C7 --> C8["8. CompletedTicks++ و MotionSampled"]

    C8 --> MONO["2. Update() لبقية MonoBehaviours"]
    MONO --> ENVU["VillageEnvironment.Update()\n(EnsureCohortSpawned + Synchronize + Present)"]
    MONO --> RTR["VillageSceneRouter.Update()\n(Present مكرر!)"]
    MONO --> SVU["SurvivorView.Update()\n(إدخال Avatar أو استيفاء MotionTrail)"]
    MONO --> AUTHU["ResourceSiteAuthoring / BuildingAuthoring.Update()\n(نصوص ومؤشرات 2–2.5 Hz)"]
    MONO --> FTVU["FactionTerritoryView.Update()\n(مناطق الفصائل والحيوانات)"]
    MONO --> HUDS["HUDs Update() (SocialJournal, PlayerSquad, Foundation, Travelers, Comparison)"]
    MONO --> CTRL["PlayerCharacterController / VillageNPCController\n(في مشاهد Proto و Sandyan)"]

    CTRL --> LATE["3. LateUpdate()"]
    LATE --> VCL["VisionConeView.LateUpdate()\n(إكمال Job Raycast وتحديث Mesh)"]
    LATE --> CAML["VillageCamera.LateUpdate()\n(تدوير Q/E، تحريك، تقريب، تثبيت Bounds)"]
```

### تفاصيل المرحلة الأهم — داخل نبضة المحاكاة الواحدة (`CatchUp`, `SurvivalSimulation.cs:394-416`):
1. **المناخ (`L400`):** حساب درجة الحرارة والطقس اللحظي في منتصف النبضة (`time + 0.5 * StepMinutes`) بلا تغيير على حالة `WorldClockClimate`.
2. **النظام الاجتماعي والبيئي (`SocialTick`, `SurvivalSocial.cs:412-810`):**
   - تجديد مخزون مواقع الموارد (`h.Stock[r]`) وتنفيذ العمل التعاوني (`Working`) وتوزيع حصيلة الجماعة، ثم `SumStocks(v)`.
   - تشغيل `TickAgriculture`، `TickProcessingFacilities`، `TickFaunaEcosystem` (خاملة فعليًا لعدم استدعاء `EnsureDefaultEcosystem`).
   - فحص تبرعات المستودع العام وثورات الجوع (`WarehouseKeeper == -1` دائمًا فتتخطى الثورة).
   - تحديث اليأس `Desperation`، تلاشي `Resentment` و`Visits`، وإطلاق `ObserveResource` وفحوص رؤية السكان `Visible()` كل `3s` (`PerceptionSeconds`).
   - تشغيل `UpdateFactions`: صيانة الفصائل وحلّ الفارغة وإعادة حساب المراكز والتضييق والتوزيع والقانون الإقليمي وتوليد فصائل جديدة بعد الدقيقة `1440`.
3. **اتخاذ القرار (`DecideCircadian`, `SurvivalSocialDecisions.cs:752-1008`):**
   - فحص الطوارئ الحيوية (`Hunger > 75`, `Thirst > 75`, `Critical >= 80`, أو انعدام الموارد) $\rightarrow$ تفويض فوري لـ `DecideSocial`.
   - حساب منافع `uRevolt`, `uMigrate`, `uWater`, `uFood`, `uPatrol`, `uSleep`، ثم التبديل إلى معالجات `DayPhase` (`NightSleep`, `Breakfast`, `MorningWork`, `Lunch`, `AfternoonWork`, `Market`, `EveningSocial`).
4. **الحركة والملاحة (`MoveResidents`, `SurvivalSimulation.cs:433-554`):**
   - تنفيذ 10 خطوات فرعية (`0.1s` لكل خطوة) عبر `CrowdNavigation.Move()`، استدعاء `WithinResourceReach` أو `SocialArrival` أو `SocialBlocked`، وبث `MotionSampled`.
5. **الفيزيولوجيا (`Step`, `SurvivalSimulation.cs:555-621`):**
   - تحديث الجوع، العطش، الإرهاق، المغذيات، السموم، البلل، الحرارة الجسدية (`BodyResponseHours`)، أضرار البرد/الحر/الجوع/العطش/الإرهاق، التعافي، والوفاة مع تسجيل سبب الوفاة الدقيق.
6. **الإدراك التكتيكي والمهام (`L411-412`):** تحديث `Stamina` والمهارات ومخاريط الرؤية للضحايا/الحرس، وفحص انتهاء مهل `CausalQuestNode`.

---

## 5. مسار المحاكاة غير المتصلة / الفحص (`SurvivalSimulation.Update()`)

على عكس `UpdateRealtime()` الذي يوزع العمل بالمساواة على جميع القرى، تستخدم الدالة `Update(bool synchronizeAll, int maxTicks)` (`SurvivalSimulation.cs:326-372`) — المستدعاة فقط في `SurvivalSimulation.CaptureSave()`, `SurvivalComparisonHud.Synchronize()/Export()`, والاختبارات:
- عند `synchronizeAll == true`: تزامن كافة القرى حتى `target`.
- عند `synchronizeAll == false`: تعطي الأولوية للقرية `SimulationLOD.Active` بنصف الميزانية، ولا تدفع القرى `Nearby`/`Distant` إلا إذا تجاوز التأخير `NearbyIntervalMinutes` أو `DistantIntervalMinutes`.

---

## 6. تدفق الحفظ والاسترجاع (`FoundationPersistence`)

1. **الحفظ (`SaveWorld()`, `FoundationPersistence.cs:18-30`):**
   - يستدعي `Runner.Survival.CaptureSave()` $\leftarrow$ يفرض `Update(true)` متزامنًا على جميع القرى (`SurvivalSimulation.cs:640`) $\leftarrow$ ينسخ بعمق `Quests`, `Squad`, `WorldTransit`, `Social`, `Navigation`, `Habitats` $\leftarrow$ يسلسل إلى `world-population-v5.json.tmp` عبر `JsonConvert.SerializeObject` $\leftarrow$ يستبدل الملف الأصلي ذريًا مع إنشاء `.bak`.
2. **الاسترجاع (`LoadWorld()`, `FoundationPersistence.cs:31-47`):**
   - يقرأ النص $\leftarrow$ يفك تسلسل `PopulationWorldSave` $\leftarrow$ يتحقق من `save.Version == 5` $\leftarrow$ يتحقق `Runner.World.ValidateSave(save.World)` ثم `Runner.Survival.ValidateSave(save.Population, save.World.Minutes)` **قبل تعديل أي حالة حية** $\leftarrow$ يطبق `RestoreSave` على الطرفين.
   - **نقص لاحق للاستعادة:** لا يعاد بناء كائنات `SurvivorView` أو مناطق `FactionTerritoryView` أو `ResourceSiteAuthoring` في المشهد المفتوح بعد الاسترجاع.
