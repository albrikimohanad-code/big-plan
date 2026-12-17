# 13 — الملخص المعماري للوكلاء والمطورين مستقبلًا (`Architecture Summary`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [06_Data_Flow.md](06_Data_Flow.md) | [10_Technical_Debt.md](10_Technical_Debt.md) | [11_System_Status.md](11_System_Status.md)

هذا المستند هو **المرجع السريع الإلزامي** قبل تعديل أي سطر برمجي أو مشهد أو أصل في المشروع.

---

## 1. الصورة الكاملة في 60 ثانية

- **المحرك والبيئة:** `Unity 6000.6.11f1` + `URP 17.6.0` (`PC_RPAsset`) + `New Input System` فقط (`activeInputHandler: 1`) + `uGUI` للواجهات.
- **التجميعات الفاعلة (`big plan.slnx`):**
  1. `WorldFoundation.Kernel` (C# نقي، 0 مراجع Unity) — تحوي الساعة والمناخ (`WorldClockClimate`)، والملاحة (`CrowdNavigation`)، ونواة المحاكاة العملاقة (`SurvivalSimulation` `partial` في 3 ملفات: `SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SurvivalSocialDecisions.cs`).
  2. `WorldFoundation.Runtime` — التنسيق (`WorldFoundationRunner`, `VillageSceneRouter`, `FoundationPersistence`, `VillageEnvironment`)، العرض (`SurvivorView`, `FactionTerritoryView`, `VisionConeView`, `ModularCharacterView`)، والواجهات الـ 6.
  3. `WorldFoundation.Editor` — مولدات المشاهد (`PrototypePlaygroundBuilder`, `SandyanLevelBuilder`, `CharacterSetupBuilder`) وخباز الملاحة (`WorldNavigationBaker`).
- **الحقيقة التشغيلية الراهنة (انتبه!):**
  - يوجد **خطّان منفصلان**: خط المحاكاة (`SurvivalSimulation` $\leftrightarrow$ `SurvivorView`) وخط المشاهد المعيارية (`Proto_01..10.unity` / `Sandyan.unity` $\leftrightarrow$ `ModularCharacterView` + `PlayerCharacterController` + `VillageNPCController`). **لا يوجد رابط بينهما حاليًا.**
  - المشهد الأساسي `WorldFoundation.unity` مرتبط بـ `WorldDefinition.asset` (`V_Proto_01..10`) و`SurvivalExperiment.asset` الذي يحوي حاليًا قرية `Omar` فقط و`Profiles: []` — لذا تبدأ المحاكاة الحية بـ **10 قرى فارغة منطقيًا**.

---

## 2. خريطة الحقيقة الأساسية (`SSoT Cheat Sheet`)

| المجال | مصدر الحقيقة (`SSoT`) الفعلي | تحذير حرج |
|---|---|---|
| الزمن والمناخ والطقس | `WorldClockClimate` (`villages`, `Minutes`) | `WorldDefinition.asset` يُنسخ عند الإقلاع فقط؛ تعديله أثناء اللعب لا يغيّر الجلسة الجارية |
| فيزيولوجيا السكان ومواقعهم | `SurvivalSimulation.states[v].Residents[p]` | `SurvivorView` يخالف القاعدة ويعدّل `Stamina` و`Posture` و`IsPossessed` و`X/Z` مباشرًة! |
| المعرفة، العلاقات، الفصائل، الأراضي، المخزون | `SurvivalSimulation.social[v]` (`SocialHabitatState`) | عند `DiscoveryEnabled == true` يكون `Stock[]` هو SSoT ويُجمع إلى `HabitatState.Food/Water` عبر `SumStocks` |
| البيئة والمرافق والمهام والفرقة والنقل | `HabitatState` (للبيئة/الملكية) و`SurvivalSimulation` (`Quests`, `Squad`, `WorldTransit`) | **تجاهل** الحقول المماثلة المنسوخة في `SocialHabitatState` (`SocialModels.cs:392-404`) و`HabitatState.Quests` — إنها ميتة! |
| مظهر الشخصيات ثلاثية الأبعاد | `ModularCharacterView.DNA` + `ModularWardrobeCatalog.asset` | معزول كليًا عن `SurvivorTraits` و`ClothingProfile` |

---

## 3. القواعد الحمراء ومناطق الخطر (`Landmines — Do Not Break`)

1. **لا تفترض أن التعديلات على `Habitats` أو `NavigationGrid` آمنة من تلويث الأصول:**
   - `SurvivalExperiment.Create()` يشارك `VillageNavigationData.Grid` بالمرجع دون `.Copy()`، و`Apply500BenchmarkConfiguration()` يعدل `Habitats` مباشرة على الأصل!
2. **لا تخلط بين `Profiles[]` (المرتبة أبجديًا عالميًا) ومؤشر الساكن `ResidentIndex`:**
   - عند تفعيل `homogeneousCohort == true` (`SurvivalSimulation.cs:61`)، تشير كل `villageProfiles[i]` إلى `this.profiles` نفسها! احذر أي كتابة داخل `villageProfiles[v][p]` (عطل قائم حاليًا في `CompleteTransitArrival:2545`).
3. **لا تستدعِ `SandyanLevelBuilder.BuildMasterLevel()` دون إدراك خلل `L99`:**
   - يستدعي `CharacterSetupBuilder.SetupPlayerAndNPC()` (التي تعيد فتح `Sandyan.unity` عبر `OpenSceneMode.Single`) **قبل** `SaveScene`، مما يمحو التضاريس والمباني ويراكم نسخ اللاعب والـ NPCs! كما أنه مربوط بـ `[InitializeOnLoad]` عبر `EditorPrefs` (`"Sandyan_Scale_Fix_Done_v2"`).
4. **احذر مزامنة `EditorBuildSettings.asset` وغياب `Assets/Resources/` للبناء المستقل:**
   - بعد مزامنة المحرر بتاريخ `2026-12-01 21:56` أصبح `EditorBuildSettings.asset` على القرص يضم `12` مشهدًا مفعّلًا (بما فيها `Sandyan.unity` اليتيم عن `WorldDefinition.asset`)، لكن التنقل في المحرر يعتمد على حقن `#if UNITY_EDITOR` (`VillageSceneRouter.cs:103-116`) ومسار البوتستراب يعتمد في Build على `Assets/Resources/` الفارغ.
5. **احذر `link.xml` عند أي تعديل في حفظ البيانات (`SurvivalSnapshot`):**
   - أضف أي نوع متسلسل جديد داخل `Kernel`/`Runtime` إلى `link.xml` (الموجود حاليًا يفتقد 17+ نوعًا متداخلًا في `SurvivalSnapshot`).
6. **تجنب توسيع `SurvivalSimulation` أو `SocialJournalHud` بمزيد من المسؤوليات:**
   - كلاهما متضخمان (`6,956` و`1,216` سطرًا)؛ أي ميزة جديدة يجب عزلها في وحدات صافية تتصل بحدود واضحة.
7. **انتبه لتضارب المفاتيح والـ UI قبل إضافة اختصارات:**
   - مفاتيح `WASD`, `Q`, `E`, `F`, `C`, `X`, `Space`, `Tab`, `Esc`, `1..6`, `Ctrl+1..4`, `F1..F4`, `Z`, `Enter`, `T` مأخوذة عبر 6 سكربتات متداخلة بدون Input Action Map موحد (`InputSystem_Actions.inputactions` غير مستخدم).
8. **انتبه عند العمل في المشاهد الخالية من `Terrain` (`Proto_*` و`Sandyan` الحالي):**
   - `Terrain.activeTerrain == null` يجعل `FactionTerritoryAuthoring.GetTerrainHeight()` يسقط لـ `Physics.RaycastAll` كل إطار في `FactionTerritoryView.Update()`, ويجمد ارتفاع Y في `PlayerCharacterController` و`VillageNPCController`.

---

## 4. بوابات التحقق والاختبار

- **اختبارات النواة السريعة (خارج Unity — لا تحتاج Editor):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "Tests\Foundation\RunKernelTests.ps1"
  ```
  يجمع ملفات `Kernel` التسعة عبر Roslyn `csc.dll` ويشغّل الـ 7 suites (`FoundationTests`, `VillageTests`, `SurvivalTests`, `NavigationTests`, `SocialTests`, `SocialLivenessTests`, `SchedulingTests`) إلى `Temp/FoundationKernelTests`.
- **تنبيه حول اختبارات Unity الحية (`Tests/Foundation/*LiveChecks.cs` و`*SceneAudit.cs`):**
  - لا تعكس الوضع الراهن لـ `Proto_01..10` و`Omar`؛ راجع [11_System_Status.md](11_System_Status.md) و[12_Knowledge_Gaps.md](12_Knowledge_Gaps.md) قبل اعتماد نتائجها.
