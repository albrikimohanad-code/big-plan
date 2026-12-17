# 04 — خريطة الاعتماديات (`Dependency Graph`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [03_System_Architecture.md](03_System_Architecture.md) | [06_Data_Flow.md](06_Data_Flow.md) | [07_Script_Reference.md](07_Script_Reference.md)

---

## 1. اعتماديات التجميعات والحزم (`.asmdef` Dependencies)

```mermaid
flowchart BT
    KERNEL["WorldFoundation.Kernel\n(noEngineReferences: true)"]
    UI["UnityEngine.UI"]
    INPUT["Unity.InputSystem"]
    AINAV["Unity.AI.Navigation"]
    NEWTON["Newtonsoft.Json 3.2.2\n(via com.unity.pipeline, autoReferenced)"]

    RUNTIME["WorldFoundation.Runtime"] --> KERNEL
    RUNTIME --> UI
    RUNTIME --> INPUT
    RUNTIME -. "implicit autoReferenced" .-> NEWTON

    EDITOR["WorldFoundation.Editor\n(Editor only)"] --> KERNEL
    EDITOR --> RUNTIME
    EDITOR --> AINAV
```

### ملاحظات حرجة على حدود التجميعات:
- **`WorldFoundation.Kernel` (`WorldFoundation.Kernel.asmdef`):** صفر مراجع خارجية (`references: []`, `noEngineReferences: true`). مع ذلك يحتوي داخل حدوده نوعًا مخصصًا للعرض فقط (`CharacterDNA`) وفئة استيفاء مرئي (`MotionTrail` داخل `CrowdNavigation.cs`).
- **`WorldFoundation.Runtime` (`WorldFoundation.Runtime.asmdef`):** يتضمن كودًا خاصًا بالمحرر داخل `#if UNITY_EDITOR` يعتمد ضمنيًا على `UnityEditor` في:
  - `VillageSceneRouter.cs:29-41, 93-117` (`AssetDatabase`, `EditorBuildSettings`).
  - `VillageEnvironment.cs:81-83, 94-96, 109-111` (`AssetDatabase.LoadAssetAtPath`).
  - `VillageSceneDefinition.cs:9-21` (`SceneAsset`, `AssetDatabase`).
- **تبعية خفية لـ `Newtonsoft.Json`:** يستخدم `FoundationPersistence.cs:4` (و`SocialLiveChecks.cs:1`) حزمة `com.unity.nuget.newtonsoft-json` (`3.2.2`) المثبتة فقط كتبعية من الدرجة الأولى لحزمة `com.unity.pipeline` (`Packages/packages-lock.json:88-107`) دون ذكرها في `WorldFoundation.Runtime.asmdef`.

---

## 2. الاعتماديات الداخلية داخل `WorldFoundation.Kernel`

```mermaid
flowchart LR
    SM["SocialModels.cs"]
    SVMOD["SurvivalModels.cs"]
    WCC["WorldClockClimate.cs"]
    WFS["WorldFoundationSystems.cs"]
    DNA["CharacterDNA.cs"]
    CNAV["CrowdNavigation.cs"]
    SSIM["SurvivalSimulation.cs"]
    SSOC["SurvivalSocial.cs"]
    SDEC["SurvivalSocialDecisions.cs"]

    WCC <--> |"partial WorldClockClimate + VillageGeography"| WFS
    WFS --> |"ResourceKind"| SM
    SVMOD --> |"WeatherKind"| WCC
    SVMOD --> |"NavigationGrid, NavigationStatus, Save"| CNAV
    SVMOD --> |"ShelterKind, DayPhase, SocialRules, BuildingOwnershipState, SocialHabitatState"| SM
    CNAV --> |"SurvivorTraits.Range, SurvivorState"| SVMOD

    SSIM <--> |"partial SurvivalSimulation"| SSOC
    SSIM <--> |"partial SurvivalSimulation"| SDEC
    SSOC <--> |"partial SurvivalSimulation"| SDEC

    SSIM --> WCC
    SSIM --> WFS
    SSIM --> CNAV
    SSIM --> SVMOD
    SSIM --> SM
```

### الاعتماديات الدائرية / الثنائية داخل النواة (حقائق مؤكدة):
1. **`WorldClockClimate.cs` $\leftrightarrow$ `WorldFoundationSystems.cs`:** كلاهما يكمل `public sealed partial class WorldClockClimate`؛ بالإضافة إلى أن `VillageDefinition` (`WorldClockClimate.cs:18`) يملك `VillageGeography` (`WorldFoundationSystems.cs:7`)، و`WorldFoundationSystems.cs:36` يستورد `ResourceKind` من `SocialModels.cs:6` فقط لدالة `ResourceDifficulty`.
2. **`SurvivalModels.cs` $\leftrightarrow$ `CrowdNavigation.cs`:** `SurvivalModels.cs` (`HabitatDefinition`, `HabitatState`, `SurvivorState`) يعتمد على `NavigationGrid`, `NavigationStatus`, `NavigationVillageSave` في `CrowdNavigation.cs`، بينما `CrowdNavigation.cs` يستورد `SurvivorState` و`SurvivorTraits.Range` من `SurvivalModels.cs`!
3. **كتلة `SurvivalSimulation` الثلاثية (`partial class`):** `SurvivalSimulation.cs` و`SurvivalSocial.cs` و`SurvivalSocialDecisions.cs` تتشارك حقولًا خاصة (`states`, `social`, `navigation`, `world`, `rules`, `habitats`) بترابط دائري كامل على مستوى المصدر.
4. **عزلة `CharacterDNA`:** `CharacterDNA.cs` لا يعتمد عليه ولا يستورده أي ملف آخر في `WorldFoundation.Kernel`.

---

## 3. الاعتماديات في `WorldFoundation.Runtime` والمحاور المركزية

```mermaid
flowchart TD
    RUNNER["WorldFoundationRunner"] --> WDEF["WorldDefinition"]
    RUNNER --> SEXP["SurvivalExperiment"]
    RUNNER --> WCC["WorldClockClimate"]
    RUNNER --> SIM["SurvivalSimulation"]
    RUNNER --> FTV["FactionTerritoryView"]
    RUNNER --> ENV["VillageEnvironment"]

    ROUTER["VillageSceneRouter"] --> RUNNER
    ROUTER --> CAM["VillageCamera"]
    ROUTER --> VDEF["VillageSceneDefinition"]
    ROUTER --> ENV

    PERSIST["FoundationPersistence"] --> RUNNER
    PERSIST --> NEWTON["Newtonsoft.Json"]

    ENV --> RUNNER
    ENV --> SV["SurvivorView"]
    ENV --> MODAL["CharacterSelectionModal"]
    ENV --> SQHUD["PlayerSquadHud"]
    ENV --> TRHUD["WorldTravelersHud"]
    ENV -. "Fallback Bootstrap" .-> JHUD["SocialJournalHud"]
    ENV -. "Fallback Bootstrap" .-> FTV

    SV --> RUNNER
    SV --> SIM
    SV --> VC["VisionConeView"]
    SV --> CAM
    SV --> JHUD

    JHUD --> RUNNER
    JHUD --> ROUTER
    JHUD --> LEX["DialogueLexicon"]
    JHUD --> SV
    JHUD --> BLD["BuildingAuthoring"]
    JHUD --> FTA["FactionTerritoryAuthoring"]
    JHUD -. "FindAnyObjectByType (null)" .-> TNR["TacticalNoiseRenderer"]

    SQHUD --> RUNNER
    SQHUD --> SV
    SQHUD --> CAM
    SQHUD --> MODAL

    FTV --> RUNNER
    FTV --> ROUTER
    FTV --> JHUD
    FTV --> FTA

    FHUD["FoundationHud"] --> RUNNER
    FHUD --> ROUTER
    FHUD --> PERSIST
    CHUD["SurvivalComparisonHud"] --> RUNNER
    TRHUD --> RUNNER

    SEXP --> SP["SurvivorProfile"]
    SP --> CP["ClothingProfile"]
    SEXP --> VND["VillageNavigationData"]

    PCC["PlayerCharacterController"] --> MCV["ModularCharacterView"]
    PCC --> CAM
    NPCC["VillageNPCController"] --> MCV
    MCV --> CAT["ModularWardrobeCatalog"]
    MCV --> DNA["CharacterDNA"]
```

### الاعتماديات غير المباشرة ومخاطر الترابط الخفي:
1. **اعتمادية `FindAnyObjectByType` الضمنية:** 14 مكونًا في `Runtime` تكتشف `WorldFoundationRunner`, `VillageCamera`, `SocialJournalHud`, `Canvas`, أو `Terrain` عبر بحث المشهد الديناميكي بدل الحقن، مما يجعل ترتيب `Awake()`/`Start()` وتواجد المشهد الأساسي شروطًا خفيةً لصحتها.
2. **تبعية `VillageCamera` $\leftarrow$ `SurvivorView` الساكنة:** `VillageCamera.LateUpdate()` (`VillageCamera.cs:101`) تقرأ `SurvivorView.HasActiveInteractionPrompt`، مما يربط كاميرا المشهد بنظام تفاعل الكبسولات حتى لو كان المشهد يستخدم `PlayerCharacterController` فقط (`Greybox_Playground`).
3. **تبعية `ResourceSiteAuthoring` و`BuildingAuthoring` للمخبوزات:** لا تتصل هذه المكونات بـ `SurvivalSimulation` أثناء التوليد إلا عبر تطابق `VillageId` و`Definition.Id` الذي يفترض تشغيل `WorldNavigationBaker` مسبقًا وحفظ نتائجه في `SurvivalExperiment.asset`.
4. **أصول `Shaders` $\leftrightarrow$ `ModularCharacterView`:** يرسل `ModularCharacterView.ApplyTint()` خصائص `_SkinTint` و`_EyeTint` و`_EyeTintStrength` و`_HideMask` معًا إلى `BodySkinnedRenderer`؛ لكن `M_MPFB_Body.mat` يستخدم `CharacterBodyMaskURP.shader` (يقرأ `_HideMask` و`_BaseColor` فقط)، بينما `CharacterSkinEyeURP.shader` (يقرأ `_SkinTint` و`_EyeTint`) مرتبط فقط بـ `M_ManBase_Skin.mat` المهجور.

---

## 4. الاعتماديات في `WorldFoundation.Editor` والاختبارات

- **تدفق اعتماديات المحرر:**
  - `WorldNavigationBaker.cs` يعتمد على `WorldFoundation.unity` $\rightarrow$ `WorldFoundationRunner` + `VillageSceneRouter` $\rightarrow$ فتح مشاهد `router.Villages` $\rightarrow$ `VillageEnvironment` + `ResourceSiteAuthoring` + `BuildingAuthoring` + `SurvivorView` + `NavMeshSurface` (`Unity.AI.Navigation`) $\rightarrow$ يكتب في `VillageNavigationData` و`SurvivalExperiment.Habitats`.
  - `PrototypePlaygroundBuilder.cs` يعيد كتابة `WorldDefinition.asset` و`WorldFoundation.unity` (`VillageSceneRouter`) و`Proto_01..10.unity` + `.asset`، ويمسح كل `Terrain` حتى في `Sandyan.unity`.
  - `SandyanLevelBuilder.cs` يستدعي `AuthoringPrefabGenerator.GeneratePrefabs()` (`L47`) و`CharacterSetupBuilder.SetupPlayerAndNPC()` (`L99`).
  - `SurvivalEditors.cs` و`FoundationSceneEditors.cs` و`ModularCharacterViewEditor.cs` و`WorldDefinitionEditor.cs` و`WeatherPercentagesDrawer.cs` تُحفّز من الـ Inspector وقوائم `World Foundation/*`.
- **اعتماديات الاختبارات (`Tests/Foundation/`):**
  - 7 اختبارات نواة (`FoundationTests`, `VillageTests`, `SurvivalTests`, `NavigationTests`, `SocialTests`, `SocialLivenessTests`, `SchedulingTests`): تعتمد على `WorldFoundation.Kernel` فقط (`RunKernelTests.ps1` يجمع الـ 9 ملفات مباشرة).
  - 5 فحوصات Editor/Play (`PerformanceLiveChecks`, `SocialLiveChecks`, `SurvivalLiveChecks`, `SocialSceneAudit`, `VillageSceneAudit`): تعتمد على `WorldFoundation.Kernel` + `WorldFoundation.Runtime` (+ `UnityEditor` في `SocialSceneAudit` و`VillageSceneAudit`)، وتفترض بنية مشاهد وبيانات تختلف عن الحالة الحالية في `SurvivalExperiment.asset` و`Proto_01..10.unity`.
