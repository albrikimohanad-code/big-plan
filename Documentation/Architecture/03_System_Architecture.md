# 03 — معمارية الأنظمة (`System Architecture`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [04_Dependency_Graph.md](04_Dependency_Graph.md) | [05_Execution_Flow.md](05_Execution_Flow.md) | [06_Data_Flow.md](06_Data_Flow.md) | [10_Technical_Debt.md](10_Technical_Debt.md)

---

## 1. المعمارية الفعلية مقارنة بالمعمارية المقصودة

تستهدف التعليقات والـ `.asmdef` فصل المشروع إلى **ثلاث طبقات نظيفة** (نواة منطقية معزولة `Kernel`، طبقة عرض وتنسيق `Runtime`، وأدوات محرر `Editor`) بحيث تكون **الطبقة المرئية قراءةً فقط (Read-Only Presentation)** (`SurvivalSimulation.cs:295`).

**الواقع التنفيذي الفعلي** يُظهر معمارية هجينة من **ثلاث طبقات متداخلة مع خطّي تشغيل متوازيين منفصلين**:

1. **طبقة النواة (`WorldFoundation.Kernel`):** معزولة برمجيًا بالفعل عن `UnityEngine` (`noEngineReferences: true`)، لكنها:
   - تجمع كل منطق العالم في كلاس `partial` مركزي ضخم (`SurvivalSimulation`: 6,956 سطرًا عبر 3 ملفات) يضم 9 أنظمة متشابكة.
   - تحتوي بنى خاصة بالعرض البصري لا تستهلكها النواة (`CharacterDNA.cs` و`MotionTrail` في `CrowdNavigation.cs:207`).
2. **طبقة التشغيل (`WorldFoundation.Runtime`):** مقسّمة فعليًا إلى **خطّين متوازيين لا يتواصلان**:
   - **الخط أ (المحاكاة الحيوية والاجتماعية):** `WorldFoundationRunner` $\rightarrow$ `SurvivalSimulation` / `WorldClockClimate` $\rightarrow$ `VillageEnvironment.EnsureCohortSpawned()` $\rightarrow$ `SurvivorView` (كبسولات) + `VisionConeView` + `FactionTerritoryView` + `SocialJournalHud` + `PlayerSquadHud` + `WorldTravelersHud` + `SurvivalComparisonHud`.
   - **الخط ب (النموذج الرمادي والشخصيات المعيارية):** `VillageSceneRouter` (`SinglePlayer` = `Prefab_Proto_Player`) + مشاهد `Proto_01..10` (`Prefab_Proto_NPC`) + `PlayerCharacterController` + `VillageNPCController` + `ModularCharacterView`. هذا الخط لا يقرأ ولا يحدّث `SurvivalSimulation` أو `NavigationGrid`.
   - **اختراق الفصل:** عدة سكربتات في `Runtime` (`SurvivorView`, `SocialJournalHud`, `PlayerSquadHud`, `SurvivalComparisonHud`, `WorldTravelersHud`, `CharacterSelectionModal`) **تعدّل حالة المحاكاة أو `Time.timeScale` أو تستدعي خطوات التحديث `Update()` مباشرةً**.
3. **طبقة المحرر (`WorldFoundation.Editor`):** تدير خبز الملاحة (`WorldNavigationBaker`) وبناء المشاهد (`SandyanLevelBuilder`, `PrototypePlaygroundBuilder`)، وفي الوضع الحالي تتصادم فيما بينها (`SandyanLevelBuilder` يعتمد على `CharacterSetupBuilder` الذي يفتح المشهد ويحذف التضاريس غير المحفوظة، بينما `PrototypePlaygroundBuilder` يمسح كل التضاريس ويوجه اللعبة لـ `Proto_01..10`).

---

## 2. مخطط المعمارية الفعلية للأنظمة

```mermaid
flowchart TB
    subgraph EditorLayer["WorldFoundation.Editor (أدوات المحرر والخبز)"]
        ED_PLAY["FoundationPlayEntry\n(InitializeOnLoad)"]
        ED_PROTO["PrototypePlaygroundBuilder\n(يمتلك التوجيه الحالي Proto_01..10)"]
        ED_SAND["SandyanLevelBuilder + CharacterSetupBuilder"]
        ED_BAKE["WorldNavigationBaker\n(NavMesh -> NavigationGrid)"]
    end

    subgraph RuntimeOrch["WorldFoundation.Runtime — التنسيق والواجهات"]
        RUNNER["WorldFoundationRunner\n(Composition Root, EMA Budget)"]
        ROUTER["VillageSceneRouter\n(Additive Scenes + SinglePlayer)"]
        PERSIST["FoundationPersistence\n(JSON v5 Save/Load)"]
        ENV["VillageEnvironment\n(Fallback Bootstrap + Capsule Spawner + Sky)"]
        CAM["VillageCamera\n(Pan / Orbit / TrackingTarget)"]
    end

    subgraph RuntimeViews["WorldFoundation.Runtime — العرض والتحكم"]
        SV["SurvivorView\n(كبسولات + تحكم Avatar + كشف تفاعل)"]
        VC["VisionConeView\n(Raycast Job Mesh)"]
        FTV["FactionTerritoryView + Authoring\n(مضلعات الفصائل والحيوانات)"]
        TNR["TacticalNoiseRenderer\n(غير مضاف في أي مشهد!)"]
        MCV["ModularCharacterView\n(MPFB2 + 66 BlendShapes + 8 Slots)"]
        CTRL["PlayerCharacterController / VillageNPCController\n(معزولان عن Kernel)"]
    end

    subgraph RuntimeHUDs["WorldFoundation.Runtime — واجهات uGUI"]
        FHUD["FoundationHud (Scene)"]
        CHUD["SurvivalComparisonHud (Scene)"]
        JHUD["SocialJournalHud (Scene / God HUD)"]
        SQHUD["PlayerSquadHud (Runtime Spawn)"]
        TRHUD["WorldTravelersHud (Runtime Spawn)"]
        MODAL["CharacterSelectionModal (Runtime Spawn)"]
    end

    subgraph KernelLayer["WorldFoundation.Kernel (Pure C# / Zero UnityEngine)"]
        WCC["WorldClockClimate\n(Clock, Seasons, Climate, LOD)"]
        SIM["SurvivalSimulation (Partial God Class)\nSurvivalSimulation + SurvivalSocial + Decisions"]
        NAV["CrowdNavigation + NavigationGrid\n(A*, Reservations, FreeSweep)"]
        DNA["CharacterDNA (بيانات مظهر فقط)"]
        MODS["SurvivalModels + SocialModels"]
    end

    RUNNER --> WCC
    RUNNER --> SIM
    SIM --> WCC
    SIM --> NAV
    SIM --> MODS

    ROUTER --> RUNNER
    ROUTER --> ENV
    ROUTER --> CAM
    PERSIST --> RUNNER

    ENV --> SV
    SV --> SIM
    SV --> VC
    FTV --> SIM
    TNR -. "غير مضاف في المشهد" .-> SIM

    JHUD --> SIM
    JHUD --> SV
    SQHUD --> SIM
    SQHUD --> SV
    CHUD --> SIM
    FHUD --> WCC
    FHUD --> SIM
    TRHUD --> SIM
    TRHUD --> WCC
    MODAL --> SV

    CTRL --> MCV
    MCV --> DNA
    CTRL -. "معزول — لا يتصل بـ Kernel" .-> SIM
```

---

## 3. حدود المسؤولية والكلاسات المركزية

| الكلاس المركزي | النطاق الفعلي للمسؤولية | التداخل أو تجاوز الحدود المثبت |
|---|---|---|
| `SurvivalSimulation` (`6,956` سطرًا) | تخزين حالات 10 قرى، التوقيت التراكمي، الفيزيولوجيا، الملاحة، الإدراك الاجتماعي، الشائعات، الفصائل، الأراضي، العقود، التجارة، الزراعة/الحيوانات، المهام السببية، الفرقة التكتيكية، النقل العالمي | كلاس إلهي (`God Class`) يحتكر 9 مجالات في صنف واحد؛ بيانات `HabitatState` و`SocialHabitatState` مكررة ومقسمة داخله |
| `WorldFoundationRunner` (`114` سطرًا) | جذر التركيب (`Composition Root`) لـ `World` و`Survival`، ميزانية الـ CPU، ضغط الإرجاع الزمني (`Back-pressure`) | يضيف `FactionTerritoryView` ويستدعي `VillageEnvironment.EnsureCanvasAndEventSystem()` في `Start()`، ولا يمتلك آلية DI فيضطر الجميع لـ `FindAnyObjectByType` |
| `VillageEnvironment` (`522` سطرًا) | بيئة القرية المحلية (سماء/ضباب/شمس/مطر)، إقلاع بديل (`EnsureBootstrap`)، توليد الكبسولات، إنشاء `Canvas` والـ HUDs، تنظيف المشهد | ينفّذ `Present()` بالتكرار مع `VillageSceneRouter.Update()`، ويغيّر `World.SelectedVillage`، ويستدعي `FindAnyObjectByType` 3 مرات كل إطار |
| `SocialJournalHud` (`1,216` سطرًا) | 6 أنظمة في صنف واحد: لوحة السجل، الانتقاء ثلاثي الأبعاد وحلقة التحديد، شريط الـ Avatar، شريط المهارات `[1..6]` وتنفيذها، متتبع المهام، ولافتة التفاعل `[E]` | ينفّذ `ExecuteSkill` و`EnsureSkills` وتفاعل المهام والنهب والبحث مباشرةً من كود الواجهة |
| `SurvivorView` (`809` سطرًا) | عرض الكبسولة والاسم، استيفاء الحركة (`MotionTrail`)، إدخال اللاعب عند التملك (`WASD`/`Shift`/وضعيات)، تشكيل المرافقين، كشف التفاعل والبحث الجنائي | يعدّل `state.Stamina` و`state.Posture` و`state.IsPossessed` و`state.X/Z` مباشرةً، متناقضًا مع تعليق `SurvivalSimulation.cs:295` |
| `ModularCharacterView` (`1,238` سطرًا) | ربط العظام، 66 BlendShape من `CharacterDNA`، ملابس من 8 خانات، تلوين `MaterialPropertyBlock` | معزول كليًا عن `SurvivalSimulation`؛ نظام أقنعة التغطية ثنائية الأبعاد فيه ميت |

---

## 4. أنماط التصميم المستخدمة فعليًا

1. **`Partial Class` لتقسيم كلاس عملاق:** `WorldClockClimate` (ملفان) و`SurvivalSimulation` (3 ملفات).
2. **`ScriptableObject` كقوالب بيانات ومصانع:** `WorldDefinition`, `VillageSceneDefinition`, `SurvivalExperiment` (مصنع `Create()`), `SurvivorProfile`, `ClothingProfile`, `DialogueLexicon`, `ModularWardrobeCatalog`, `VillageNavigationData`. (بعضها يُعدّل أثناء التشغيل في المحرر مثل `SurvivalExperiment.Apply500BenchmarkConfiguration()`).
3. **السجل الساكن (`Static Registry` / `Singleton` غير مقنن):**
   - `SurvivorView.AllViews`, `SurvivorView.PossessedAvatar`, `SurvivorView.ActiveInteractionTarget*`
   - `FactionTerritoryAuthoring.ActiveTerritoryZones`
   - `PlayerSquadHud.Instance`, `CharacterSelectionModal.Instance`, `CharacterSelectionModal.IsAnyModalOpen`
4. **مجمع الكائنات (`Object Pooling`):** في `WorldTravelersHud.pooledCards[32]`، `FactionTerritoryView.faunaVisualPool[32]`، و`TacticalNoiseRenderer.linePool[16]`.
5. **المخازن الدائرية الثابتة (`Fixed Ring Buffers`):** `SocialHabitatState.Journal[256]`, `MotionTrail.points[256]`, `HabitatState.NoiseEvents[16]`, `SurvivorState.RecentMeals[4]`.
6. **الاعتماد العكسي الخفي (`Ad-hoc Service Locator`):** استدعاء `Object.FindAnyObjectByType<WorldFoundationRunner>()` و`Camera.main` داخل `Awake/Start/Update` في أكثر من 12 سكربتًا.
7. **حفظ اللقطات الذري (`Atomic Snapshot Swap`):** في `FoundationPersistence` عبر كتابة `.tmp` ثم `File.Replace` مع `.bak` بعد التحقق الثنائي من التطابق والتكامل.

---

## 5. إدارة الحالات والأحداث وآليات التواصل

### أ. الأحداث (`C# Events`)
- `WorldClockClimate.HourPassed` و`DayPassed` و`WeatherChanged`: يشترك فيها `WorldFoundationRunner` (`WorldFoundationRunner.cs:59`) لتحديث العدادات فقط (`HoursObserved`, `DaysObserved`, `WeatherChangesObserved`).
- `WorldClockClimate.WorldRestored`: يُطلق في `RestoreSave` (`WorldFoundationSystems.cs:154`)، لكن **لا يوجد أي مشترك فيه** عبر المشروع بأكمله.
- `SurvivalSimulation.MotionSampled`: يشترك فيه كل `SurvivorView` حيّ (`SurvivorView.cs:145`) لتسجيل نقاط المسار في `MotionTrail`.

### ب. التواصل المباشر والاستطلاع (`Polling`)
- الغالبية العظمى من التواصل بين `Kernel` و`Runtime` تتم **بالاستطلاع الزمني الدوري** (`0.25s`–`0.5s`) أو **كل إطار** (`Update()` / `LateUpdate()`):
  - HUDs تستطلع `Runner.World` و`Runner.Survival` كل `0.25s–0.5s` (باستثناء `SocialJournalHud` الذي يحدّث شريط الـ Avatar والمهارات كل إطار).
  - `VillageEnvironment` و`FactionTerritoryView` و`VisionConeView` تستطلع حالة المحاكاة كل إطار.
  - `BuildingAuthoring`, `ResourceSiteAuthoring`, `RegionalEconomyAuthoring` تستطلع كل `0.4s–0.5s`.
- **ترابط غير مباشر عبر حالة ساكنة مشتركة:** `VillageCamera` يتواصل مع `SurvivorView` عبر `SurvivorView.HasActiveInteractionPrompt` لمنع تدوير الكاميرا بـ `[E]` عند وجود تفاعل قريب (`VillageCamera.cs:101`).
- **تضارب الاختصارات لغياب مدير إدخال مركزي:**
  - `[Tab]` يبدّل عضو الفرقة في `PlayerSquadHud.cs:205` ويضيء مخاريط الرؤية في كل `VisionConeView.cs:114` في آنٍ واحد.
  - `[Ctrl+1..4]` في `PlayerSquadHud.cs:201` يطلق المهارات `[1..4]` في `SocialJournalHud.cs:254` في آنٍ واحد.
  - `[Esc]` يلغي تخطيط الظل في `PlayerSquadHud.cs:239` ويفك تملك الشخصية في `SurvivorView.cs:465` في الإطار نفسه.

---

## 6. الفصل بين منطق المحاكاة والعرض والتحكم (الوضع الفعلي)

| المجال | التقييم الفعلي | الأدلة من الكود |
|---|---|---|
| **الفيزيولوجيا والطقس والملاحة الجماعية** | **مفصول بنجاح نسبيًا** | `WorldClockClimate` و`CrowdNavigation` و`SurvivalSimulation.Step` لا تلمس `UnityEngine`. `SurvivorView` يستوفي الحركة عبر `MotionTrail` دون تعديل `state.Y` في الوضع المستقل (`PerformanceLiveChecks.cs:16`) |
| **التملك والتحكم والمهارات والتفاعل** | **مختلط ومتداخل بشدة** | `SurvivorView` يكتب `Stamina` و`Posture` و`IsPossessed` و`X/Z`؛ `SocialJournalHud` يشغّل `ExecuteSkill` و`EnsureSkills`؛ `PlayerSquadHud` يفرض `Time.timeScale = 0.2f` |
| **لوحة المقارنة والحفظ** | **غير مفصول** | `SurvivalComparisonHud.Toggle/Synchronize/Export` و`FoundationPersistence.SaveWorld` تستدعي `SurvivalSimulation.Update` وتجمّد الخيط الرئيسي لتصيير المحاكاة والكتابة على القرص |
| **شخصيات `Proto_*` و`Sandyan` المعيارية** | **منفصلة لدرجة الانقطاع** | `PlayerCharacterController` و`VillageNPCController` يتحكمان بالحركة مباشرة بالاعتماد على `Transform` و`Terrain.SampleHeight` دون أي محاكاة |
