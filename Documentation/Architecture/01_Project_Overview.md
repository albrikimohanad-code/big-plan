# 01 — النظرة العامة على المشروع (`Project Overview`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [02_Project_Structure.md](02_Project_Structure.md) | [03_System_Architecture.md](03_System_Architecture.md) | [11_System_Status.md](11_System_Status.md)

---

## 1. هوية المشروع والمحرك والتقنيات

| العنصر                    | القيمة المؤكدة                                                                                                                                                                                            | المصدر في المشروع                                                                                                     |
| ------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------- |
| اسم المشروع               | `big plan` (`DefaultCompany`)                                                                                                                                                                             | `ProjectSettings/ProjectSettings.asset:15-16`                                                                         |
| إصدار Unity               | `6000.6.11f1` (`34837772f4f8`)                                                                                                                                                                            | `ProjectSettings/ProjectVersion.txt:1-2`                                                                              |
| خط التصيير النشط          | **URP (`Universal Render Pipeline`) `17.6.0`** (`QualitySettings` مستوى `1` = `PC`)                                                                                                                       | `Packages/manifest.json:9`, `ProjectSettings/QualitySettings.asset:64-105`                                            |
| ملفات URP الفاعلة         | `Assets/Settings/PC_RPAsset.asset` + `PC_Renderer.asset` (ومستوى `Mobile`: `Mobile_RPAsset.asset` + `Mobile_Renderer.asset`)                                                                              | `ProjectSettings/QualitySettings.asset:51,105`, `Assets/Settings/`                                                    |
| نظام الإدخال النشط        | **Input System الجديد فقط** (`activeInputHandler: 1`)، الحزمة `com.unity.inputsystem: 1.20.1`                                                                                                             | `ProjectSettings/ProjectSettings.asset:934`, `Packages/manifest.json:6`                                               |
| الملاحة والذكاء الاصطناعي | `com.unity.ai.navigation: 2.0.16` (للخبز في المحرر فقط؛ الحركة الفعلية في النواة عبر `CrowdNavigation` A*)                                                                                                | `Packages/manifest.json:3`, `WorldFoundation.Editor.asmdef`                                                           |
| التسلسل (`Serialization`) | `Newtonsoft.Json` (`com.unity.nuget.newtonsoft-json: 3.2.2` عبر `com.unity.pipeline`) + `UnityEngine.JsonUtility` (في `SurvivalLiveChecks`)                                                               | `Packages/packages-lock.json:88-107`, `FoundationPersistence.cs:4`                                                    |
| واجهة المستخدم            | **uGUI (`com.unity.ugui: 2.6.0` / `UnityEngine.UI`)** — لا يوجد IMGUI أو UI Toolkit في الكود الفعلي                                                                                                       | `WorldFoundation.Runtime.asmdef`, [SocialJournalHud.cs](../../Assets/_Project/Foundation/Runtime/SocialJournalHud.cs) |
| فضاء الأسماء الأساسي      | `WorldFoundation` عبر كل سكربتات `Kernel` و`Runtime` و`Editor`                                                                                                                                            | ملفات `Assets/_Project/Foundation/`                                                                                   |
| الحجم الكلي للأكواد       | `53` ملف `.cs` في `Assets/_Project/Foundation/` (`22,231` سطرًا: `8,952 Kernel + 9,559 Runtime + 3,720 Editor`) + `12` ملف `.cs` في `Tests/Foundation/` (`327` سطرًا) + `3` ملفات `.shader` (`766` سطرًا) | جرد الملفات الفعلي                                                                                                    |

---

## 2. الحزم والاعتماديات الخارجية (`Packages/manifest.json`)

### الحزم المثبتة والمستخدمة فعليًا
- **`com.unity.render-pipelines.universal` (`17.6.0`)** + **`com.unity.shadergraph` (`17.6.0`)**: خط التصيير الفعلي عبر `QualitySettings` (`PC_RPAsset` مع `ScreenSpaceAmbientOcclusion` و`GPUResidentDrawerMode: 1`, `PC_RPAsset.asset:85`, `PC_Renderer.asset:37,71`).
- **`com.unity.inputsystem` (`1.20.1`)**: مستخدم عبر استطلاع مباشر لـ `Keyboard.current` و`Mouse.current` في `PlayerCharacterController`, `VillageCamera`, `SurvivorView`, `SocialJournalHud`, `PlayerSquadHud`, `FactionTerritoryView`, `VisionConeView`، وعبر `InputSystemUIInputModule` في `VillageEnvironment` و`CharacterSelectionModal`.
- **`com.unity.ugui` (`2.6.0`)**: يبني كل لوحات الواجهة في `WorldFoundation.unity` والـ HUDs الديناميكية.
- **`com.unity.ai.navigation` (`2.0.16`)**: مستخدم حصريًا في `WorldFoundation.Editor` داخل [WorldNavigationBaker.cs](../../Assets/_Project/Foundation/Editor/WorldNavigationBaker.cs) لخبز `NavMeshSurface` واستخراج شبكة الملاحة `NavigationGrid`.
- **`com.unity.pipeline` (`1.0.1`)**: يوفّر أتمتة Editor، ويجلب معه تبعية **`com.unity.nuget.newtonsoft-json` (`3.2.2`)** التي يعتمد عليها [FoundationPersistence.cs](../../Assets/_Project/Foundation/Runtime/FoundationPersistence.cs) مباشرة رغم عدم تصريح `WorldFoundation.Runtime.asmdef` بها صراحةً (تصل عبر `autoReferenced: true`).

### حزم وأصول مثبتة لكنها غير مستخدمة أو متعارضة
- **`com.unity.render-pipelines.high-definition` (`17.6.0`)** + مجلد `Assets/HDRPDefaultResources/`: مسجل في `manifest.json` و`GraphicsSettings.asset:70`، لكنه غير نشط (0 سكربتات أو مشاهد تستخدم HDRP).
- **`com.unity.terrain-tools` (`5.3.3`)** + `Assets/TerrainSampleAssets/`: التضاريس أُزيلت من المشاهد عبر `PrototypePlaygroundBuilder.PurgeAllTerrains()` (`Assets/New Terrain.asset` موجود على القرص وغير مرتبط بأي مشهد حاليًا).
- **`com.unity.visualscripting` (`1.9.13`)**, **`com.unity.timeline` (`6.6.0`)**, **`com.unity.multiplayer.center` (`2.1.0`)**, **`com.unity.test-framework` (`1.8.0`)**: مثبتة دون أي استخدام في `_Project/Foundation/` أو `Tests/Foundation/` (الاختبارات لا تستخدم NUnit بل دوال `Main()` مستقلة).
- **`Assets/InputSystem_Actions.inputactions`**: مربوط في `ProjectSettings/EditorBuildSettings.asset:12` كـ `com.unity.input.settings.actions`، لكن **لا يوجد أي سكربت في `_Project` يقرؤه أو يولّد غلاف C# منه**.

---

## 3. الإعدادات المؤثرة على سلوك المشروع

1. **إعدادات مشاهد البناء (`ProjectSettings/EditorBuildSettings.asset:6-43`):**
   - بعد تحديث `2026-12-01 21:56`، يحتوي الملف على القرص حاليًا `12` مشهدًا مفعّلًا: `Assets/_Project/Foundation/WorldFoundation.unity` (`index 0`)، ومشاهد `Proto_01..10.unity`، بالإضافة إلى `Sandyan.unity`.
   - **الأثر الحرج:** رغم تسجيل الـ `12` مشهدًا حاليًا على القرص، إلا أن `FoundationPlayEntry.SyncBuildScenes()` (`FoundationSceneEditors.cs:27-51`) و`VillageSceneRouter.Transition()` (`VillageSceneRouter.cs:103-116`) ما زالت تعتمدان على إعادة حقن `Villages/*.unity` في الذاكرة ضمن `#if UNITY_EDITOR`، كما يظل `Assets/Resources` فارغًا (ما يعطّل الإقلاع البديل `EnsureBootstrap()` في Standalone Player)، بينما `Sandyan.unity` مدرج في مشاهد البناء لكنه غير مدرج في `WorldDefinition.asset`.
2. **إعدادات المحرر (`ProjectSettings/EditorSettings.asset`):**
   - `m_SerializationMode: 2` (Force Text)، `m_EnterPlayModeOptionsEnabled: 1` مع `m_EnterPlayModeOptions: 0` (Domain & Scene Reload مفعّلان بالكامل عند الدخول في Play Mode)، و`m_ForceAssetUnloadAndGCOnSceneLoad: 1`.
   - بسبب تفعيل Domain Reload، يتكرر تنفيذ `[InitializeOnLoad]` في `FoundationPlayEntry` و`SandyanLevelBuilderInitializer` مع كل إعادة تجميع أو تشغيل.
3. **إعدادات الزمن والفيزياء (`TimeManager.asset` و`DynamicsManager.asset`):**
   - `Fixed Timestep: 0.02`, `m_TimeScale: 1`, `m_AutoSimulation: 1`, `m_AutoSyncTransforms: 0` (`WorldNavigationBaker` يستدعي `Physics.SyncTransforms()` يدويًا).
   - نطاق الفيزياء `m_WorldBounds` محدود بـ `Extent: (250, 250, 250)`، بينما مشهد `Sandyan.unity` يتمركز عند `(500, 0, 500)` في التحويل الفعلي لـ `VillageEnvironment` (`Sandyan.unity:709604`)!
4. **إعدادات الجودة والتصيير (`GraphicsSettings.asset` و`QualitySettings.asset`):**
   - `GraphicsSettings.m_CustomRenderPipeline: {fileID: 0}` بينما `QualitySettings` تحدد `Mobile` (`Mobile_RPAsset`, `RenderScale: 0.8`, `vSyncCount: 0`) و`PC` (`PC_RPAsset`, نشط حاليًا، `vSyncCount: 0`, `MSAA: 1`, `ShadowDistance: 50`, `SSAO` مفعّل).
5. **إعدادات المدخلات (`ProjectSettings.asset:934`):**
   - `activeInputHandler: 1` (New Input System فقط) — استخدام `UnityEngine.Input` القديم غير متاح وسيرمي استثناءً لو استُخدم.

---

## 4. نقاط الدخول وبدء تشغيل اللعبة (`Entry Points`)

| نقطة الدخول | النوع | السياق | الآلية الفعلية |
|---|---|---|---|
| `Assets/_Project/Foundation/WorldFoundation.unity` | مشهد الدخول الأساسي | Runtime & Editor | يحدده `FoundationPlayEntry` كـ `EditorSceneManager.playModeStartScene` (`FoundationSceneEditors.cs:14`) ويحتل `index 0` في `EditorBuildSettings.asset` (التي تضم حاليًا `12` مشهدًا منذ `2026-12-01 21:56`). يحوي `WorldFoundationRunner` (`[DefaultExecutionOrder(-1000)]`) و`VillageSceneRouter` |
| `VillageEnvironment.Awake() -> EnsureBootstrap()` | دخول احتياطي (Fallback) | فتح مشهد قرية مباشرةً | إذا فُتح مشهد قرية بدون `WorldFoundation.unity`، ينشئ `[AutoBootstrap_WorldRunner]` ويحمل الأصول عبر `AssetDatabase` (Editor) أو `Resources.Load` (Player — مكسور حاليًا لخلو `Assets/Resources`) |
| `FoundationPlayEntry` & `SandyanLevelBuilderInitializer` | `[InitializeOnLoad]` | Editor Domain Reload | يفرض الأول مشهد البداية ومزامنة مشاهد البناء؛ ويراقب الثاني مفتاح `EditorPrefs` `"Sandyan_Scale_Fix_Done_v2"` لإعادة بناء `Sandyan.unity` |
| `Tests/Foundation/RunKernelTests.ps1` | سكريبت اختبارات خارج Unity | CLI / .NET Roslyn | يجمع ملفات `Kernel` التسعة مباشرةً عبر `csc.dll` ويشغّل 7 ملفات اختبار Console مستقل عن Unity |
| `Assets/_Project/Foundation/README.md` (مقارنة بالواقع) | توثيق قديم | — | يصف وضعًا قديمًا (`Population/Profiles`, `100` مقيمًا، `SimulationLOD` يجمّع القرى البعيدة) لم يعد مطابقًا لـ `SurvivalExperiment.asset` الحالي (`Omar` الفارغ) ولا لـ `UpdateRealtime()` |

---

## 5. الفجوة بين المخطط الأصلي والواقع الحالي (حقيقة مؤكدة + استنتاج)

- **حقيقة مؤكدة:** تصف أصول ومستندات المشروع نظام محاكاة بقاء واجتماع لـ 10 قرى × 10–50 ساكنًا (`README.md`, `SurvivalExperiment.asset.bak`, `SocialSceneAudit.cs`, `SurvivalLiveChecks.cs`)، ولكن في اللقطة الحالية للمستودع:
  1. تم تحويل التوجيه الرئيسي في `WorldDefinition.asset` و`WorldFoundation.unity` عبر `PrototypePlaygroundBuilder` إلى 10 مشاهد `Proto_01..10.unity` تحتوي شخصيات `Prefab_Proto_NPC` (`VillageNPCController`) بدون أي `SurvivorView` أو `ResourceSiteAuthoring` أو `Terrain`.
  2. تم إفراغ `SurvivalExperiment.asset` إلى سجل وحيد `VillageId: Omar` مع `Profiles: []` و`Placements: []` و`Resources: []` و`Navigation: []`، بينما بقي المجلدان `Population/Profiles/` و`Population/Navigation/` فارغين تمامًا.
  3. فُصل مشهد `Sandyan.unity` (`V_Sandyan`) عن `WorldDefinition.asset` و`VillageSceneRouter`.
- **استنتاج معماري:** المشروع في منتصف مرحلة انتقالية غير مكتملة من نموذج محاكاة مجردة بكبسولات (`SurvivorView`) إلى عالم بشخصيات معيارية متحركة (`ModularCharacterView`) ومبانٍ مؤلفة (`BuildingAuthoring`)، ولم يُبنَ بعدُ الجسر الموحِّد بين النواة المنطقية والمشاهد الجديدة.
