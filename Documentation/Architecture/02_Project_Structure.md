# 02 — بنية المجلدات والملفات (`Project Structure`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [01_Project_Overview.md](01_Project_Overview.md) | [04_Dependency_Graph.md](04_Dependency_Graph.md) | [07_Script_Reference.md](07_Script_Reference.md)

---

## 1. الهيكل العام للمشروع (`Workspace Root`)

```text
big plan/
├── Assets/
│   ├── _Project/
│   │   ├── Foundation/          # قلب الكود والمشاهد وبيانات المحاكاة (Kernel, Runtime, Editor, Villages, Population)
│   │   ├── Art/                 # أصول ثلاثية الأبعاد ومواد وإكساءات (Characters, MedievalVillage, NatureKit, Terrain...)
│   │   ├── Prefabs/Authoring/   # قوالب التأليف (9 Prefabs + ModularWardrobeCatalog.asset)
│   │   └── Prototype/           # نماذج Proto الأولية (Prefab_Proto_Player/NPC, Proto_Animator, مواد Proto_01..10)
│   ├── Settings/                # إعدادات URP (PC_RPAsset, Mobile_RPAsset, Renderers, DefaultVolumeProfile)
│   ├── Resources/               # فارغ تمامًا (0 ملفات) رغم استدعاءات Resources.Load في Runtime
│   ├── HDRPDefaultResources/    # مخلفات HDRP غير مستخدمة
│   ├── TerrainSampleAssets/     # حزمة تضاريس قياسية غير مستخدمة في _Project
│   ├── InputSystem_Actions.inputactions
│   └── New Terrain.asset        # أصل تضاريس (300x30x300) محدّث عبر SandyanLevelBuilder لكن غير مرتبط بمشهد
├── Tests/Foundation/            # 12 ملف اختبار وفحص حي + RunKernelTests.ps1 + PerformanceNotes.md
├── ProjectSettings/             # إعدادات المحرك وURP والفيزياء والمدخلات والبناء
├── Packages/                    # manifest.json و packages-lock.json
├── Documentation/Architecture/  # قاعدة المعرفة المعمارية (هذا المجلد)
├── .agents/skills/              # مهارة blender-unity-character-pipeline
├── scratch/                     # ملفات وأصول Blender/MPFB2/FBX التجريبية والوسيطة (خارج البناء)
├── SchedulingTests/             # مجلد متبقي يحوي Temp/.../SocialLivenessTests.rsp فقط
├── big plan.slnx                # الحل الحالي (يحوي فقط WorldFoundation.Kernel/Runtime/Editor.csproj)
└── *.csproj (قديمة ومهجورة)    # PersistentWorldSim.Core.csproj, Assembly-CSharp*.csproj, glTFast.*, ProBuilder.*
```

---

## 2. تفاصيل تنظيم `Assets/_Project/Foundation/` والـ Assemblies

### أ. تجميعات الكود (`.asmdef`)

| التجميعة | المسار | الاعتماديات (`references`) | `noEngineReferences` | المنصات | عدد الملفات |
|---|---|---|---|---|---|
| `WorldFoundation.Kernel` | `Assets/_Project/Foundation/Kernel/WorldFoundation.Kernel.asmdef` | `[]` (لا يوجد) | `true` (C# نقي) | الكل | 9 `.cs` |
| `WorldFoundation.Runtime` | `Assets/_Project/Foundation/Runtime/WorldFoundation.Runtime.asmdef` | `WorldFoundation.Kernel`, `UnityEngine.UI`, `Unity.InputSystem` | `false` | الكل | 33 `.cs` + `link.xml` |
| `WorldFoundation.Editor` | `Assets/_Project/Foundation/Editor/WorldFoundation.Editor.asmdef` | `WorldFoundation.Kernel`, `WorldFoundation.Runtime`, `Unity.AI.Navigation` | `false` | `Editor` فقط | 11 `.cs` |

> **ملاحظة محققة:** لا توجد أي ملفات `.cs` خارج `Assets/_Project/Foundation/` و`Tests/Foundation/` في مجلد `Assets/` بأكمله.

### ب. المجلدات الفرعية لـ `Assets/_Project/Foundation/`

1. **`Kernel/` (9 ملفات `.cs`, ~8,952 سطرًا):**
   - نماذج البيانات وقواعد المحاكاة: `WorldClockClimate.cs`, `WorldFoundationSystems.cs`, `SurvivalModels.cs`, `SocialModels.cs`, `CharacterDNA.cs`.
   - خوارزميات المحاكاة والملاحة والقرار: `CrowdNavigation.cs`, `SurvivalSimulation.cs` (2,618 سطرًا), `SurvivalSocial.cs` (2,957 سطرًا), `SurvivalSocialDecisions.cs` (1,381 سطرًا).
2. **`Runtime/` (`33` ملف `.cs` + `link.xml`، `9,559` سطرًا):**
   - التنسيق والتشغيل والحفظ: `WorldFoundationRunner.cs`, `VillageSceneRouter.cs`, `FoundationPersistence.cs`, `VillageEnvironment.cs`, `link.xml`.
   - أصول البيانات (`ScriptableObject`) ومكونات التأليف: `WorldDefinition.cs`, `VillageSceneDefinition.cs`, `SurvivalExperiment.cs`, `SurvivorProfile.cs`, `ClothingProfile.cs`, `VillageNavigationData.cs`, `VillageNavigationAuthoring.cs`, `ProtoVillageProfile.cs`, `ResourceSiteAuthoring.cs`, `BuildingAuthoring.cs`, `RegionalEconomyAuthoring.cs`, `DialogueLexicon.cs`, `ModularWardrobeCatalog.cs`.
   - التحكم والكاميرا: `VillageCamera.cs`, `PlayerCharacterController.cs`, `VillageNPCController.cs`.
   - التمثيل المرئي والعتاد والشخصيات: `SurvivorView.cs`, `ModularCharacterView.cs`, `FactionTerritoryAuthoring.cs`, `FactionTerritoryView.cs`, `VisionConeView.cs`, `TacticalNoiseRenderer.cs`, `SurvivalResourceView.cs` (قديم/مهجور).
   - واجهات المستخدم (uGUI HUDs): `FoundationHud.cs`, `PlayerSquadHud.cs`, `SocialJournalHud.cs`, `SurvivalComparisonHud.cs`, `WorldTravelersHud.cs`, `CharacterSelectionModal.cs`.
3. **`Editor/` (`11` ملف `.cs`، `3,720` سطرًا):**
   - أدوات الخبز والتأليف: `WorldNavigationBaker.cs`, `AuthoringPrefabGenerator.cs`, `CharacterSetupBuilder.cs`, `TerrainLayerSetup.cs`.
   - مولدات المشاهد: `SandyanLevelBuilder.cs`, `PrototypePlaygroundBuilder.cs`.
   - محررات الـ Inspector والمشاهد: `FoundationSceneEditors.cs`, `ModularCharacterViewEditor.cs`, `SurvivalEditors.cs`, `WeatherPercentagesDrawer.cs`, `WorldDefinitionEditor.cs`.
4. **`Shaders/` (`3` ملفات `.shader`، `766` سطرًا):**
   - `CharacterBodyMaskURP.shader` (`159` سطرًا) — مستخدم في `M_MPFB_Body.mat`, `M_MPFB_Lips.mat` (`2` مادتان).
   - `CharacterWardrobeMaskURP.shader` (`205` أسطر) — مستخدم في `32` مادة `M_MPFB_*.mat` (بقية الـ `34` مادة `M_MPFB_*`).
   - `CharacterSkinEyeURP.shader` (`402` سطرًا) — مستخدم فقط في `M_ManBase_Skin.mat` (معزول حاليًا عن الشخصيات النشطة).
5. **`Population/`:**
   - `SurvivalExperiment.asset` (82 سطرًا، حالياً `VillageId: Omar`, `Profiles: []`, `Resources: []`, `Placements: []`).
   - `SurvivalExperiment.asset.bak` (1,399 سطرًا، نسخة احتياطية قديمة لـ 10 قرى × 100 مقيم و60 موردًا).
   - `DialogueLexicon.asset` (139 سطرًا، يغطي الأنماط `0..26` من أصل 39 قيمة في `SocialEventKind`).
   - `Clothing/*.asset` (5 أصول `ClothingProfile`: السترة القياسية، معطف القطب، عباءة الصحراء، المشمع المقاوم للماء، الخرق البالية).
   - `Profiles/` و`Navigation/`: **مجلدان فارغان** حاليًا (أفرغا عند التحول إلى `Proto_*`).
   - مواد أولية: `ForageAccess.mat`, `NavigationRock.mat`, `Survivor.mat`, `WaterAccess.mat`.
6. **`Environment/`:**
   - `Precipitation.mat` و9 أصول `Soil1..Soil9.asset` (`Texture2D` 4×4) و`Soil1..Soil9.terrainlayer`.
7. **`Villages/` و`Scenes/` و`WorldFoundation.unity`:**
   - انظر تفصيل المشاهد في القسم 3 أدناه.

---

## 3. المشاهد (`Scenes`) والـ Prefabs الفعلية

### أ. المشاهد الموجودة في `Assets/_Project/Foundation/` (13 مشهدًا)

| المشهد | الحجم | المكونات الرئيسية المثبتة بداخله | الحالة الفعلية في البناء والتوجيه |
|---|---|---|---|
| `WorldFoundation.unity` | `492 KB` | `WorldFoundationRunner`, `VillageSceneRouter` (`Proto_01..10`), `FoundationPersistence`, `VillageCamera`, `FoundationHud`, `SocialJournalHud`, `SurvivalComparisonHud`, 4× `Prefab_Proto_Player` (معطلة؛ 3 زائدة مكررة) | **نشط** — مشهد الدخول الأساسي (`index 0` في `EditorBuildSettings.asset`) |
| `Villages/Proto_01_Ironforge.unity` .. `Proto_10_Obsidiankiln.unity` | `~160 KB` لكل واحد | `VillageEnvironment` (`Proto_XX.asset`), `ProtoVillageProfile`, `FlatGround`, 3 مكعبات معالم، `10 × Prefab_Proto_NPC` (`VillageNPCController`)، **0 `SurvivorView`، 0 `ResourceSiteAuthoring`، 0 `Terrain`** | **مربوط حاليًا في `WorldDefinition.asset` و`VillageSceneRouter`** ومسجل في `EditorBuildSettings.asset` (مزامنة `2026-12-01 21:56`) |
| `Villages/Sandyan.unity` | `49.7 MB` (`1,437,852` سطرًا) | `VillageEnvironment` (`Sandyan.asset`), `3 × ResourceSiteAuthoring`, `Flat_Ground_Fallback` (**0 `Terrain`**)، `49 × Prefab_PlayerCharacter`, `259 × Prefab_VillageNPC`, مبانٍ وأشجار (`Prefab_House:6`, `CampTent:4`, `CommunalWarehouse:1`, `MarketBazaar:1`, `FruitTree:8`, `WaterWell:1`) | **يتيم ومضخّم** — غير مدرج في `WorldDefinition.asset` أو `VillageSceneRouter` (رغم إدراجه في `EditorBuildSettings.asset`) |
| `Scenes/Greybox_Playground.unity` | `9.15 MB` | `VillageCamera`, `10 × ProtoVillageProfile`, `1 × Prefab_Proto_Player`, `100 × Prefab_Proto_NPC` | **معمل اختبار رمادي مستقل** — غير مربوط بـ `WorldFoundationRunner` أو `VillageSceneRouter` |

### ب. الـ Prefabs في المشروع

1. **`Assets/_Project/Prefabs/Authoring/` (9 Prefabs + `ModularWardrobeCatalog.asset`):**
   - `Prefab_House.prefab`, `Prefab_CampTent.prefab`, `Prefab_CommunalWarehouse.prefab`, `Prefab_MarketBazaar.prefab` (تحمل `BuildingAuthoring` + `BoxCollider`).
   - `Prefab_WaterWell.prefab`, `Prefab_FruitTree.prefab` (تحمل `ResourceSiteAuthoring` + Collider).
   - `Prefab_SurvivorAgent.prefab` (تحمل `SurvivorView` + `Capsule` — القالب الموروث غير المستخدم في المشاهد الحالية).
   - `Prefab_PlayerCharacter.prefab` (اسم الكائن الجذر على القرص `Prefab_PlayerCharacter` بعد حفظ `2026-12-01 21:56`؛ يحمل `ModularCharacterView` مع `UseAnimator=0` + `PlayerCharacterController`، بينما `CharacterSetupBuilder.cs:354` يستعمل `.tmp.prefab` كملف وسيط أثناء التوليد).
   - `Prefab_VillageNPC.prefab` (اسم الكائن الجذر على القرص `Prefab_VillageNPC` بعد حفظ `2026-12-01 21:55`؛ يحمل `ModularCharacterView` مع `UseAnimator=0` + `VillageNPCController`).
   - `ModularWardrobeCatalog.asset` (15 عنصر ملابس: 8 مدمجة + 7 `Ddog`، كل `CoverageMask` فارغ).
2. **`Assets/_Project/Prototype/Prefabs/`:**
   - `Prefab_Proto_Player.prefab` (`ModularCharacterView` مع `UseAnimator=1` + `PlayerCharacterController` مربوط بالـ `Proto_Animator.controller`).
   - `Prefab_Proto_NPC.prefab` (`ModularCharacterView` مع `UseAnimator=1` + `VillageNPCController` مربوط بالـ `Proto_Animator.controller`).
3. **`Assets/_Project/Art/Characters/Wardrobe_Ddog/`:**
   - 7 Prefabs ملابس خارجية (`Ddog_*`) + `Wardrobe_Ddog.fbx` + ملف بيانات JSON.

---

## 4. ملفات قديمة ومخلفات متروكة (لا تنتمي للبنية الفاعلة)

| الملف/المجلد | الدليل المؤكد | التفسير (حقيقة / استنتاج) |
|---|---|---|
| `PersistentWorldSim.Core.csproj` (`11/10/2026`) | يشير إلى `Assets\_Parked\LegacySimulation\Core\*.cs` غير الموجودة الآن؛ غير مدرج في `big plan.slnx` | **حقيقة:** مخلفات IDE قديمة لنسخة سابقة محذوفة من المحاكاة |
| `Assembly-CSharp.csproj`, `Assembly-CSharp-Editor.csproj`, `glTFast.*.csproj`, `Unity.ProBuilder.*.csproj` | تواريخ قديمة (`11/10`–`11/22`) غير مدرجة في `big plan.slnx` ولا في `Packages/manifest.json` | **حقيقة:** ملفات مشاريع IDE متبقية بعد إزالة حزم `glTFast`/`ProBuilder` أو التحول إلى `.asmdef` |
| `SchedulingTests/Temp/.../SocialLivenessTests.rsp` | ملف `.rsp` مؤقت قديم | **حقيقة:** بقايا تشغيل قديم قبل نقل المجلد المؤقت إلى `Temp/FoundationKernelTests` |
| `Assets/_Project/Foundation/Population/SurvivalExperiment.asset.bak` | يحوي 100 مقيم و10 قرى (`region_oak_village` + 9 GUIDs) | **حقيقة:** نسخة احتياطية قبل إعادة التهيئة لـ `Proto_*` و`Omar` |
