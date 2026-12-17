# 11 — حالة اكتمال الأنظمة (`System Status Matrix`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [08_Simulation_Systems.md](08_Simulation_Systems.md) | [10_Technical_Debt.md](10_Technical_Debt.md) | [12_Knowledge_Gaps.md](12_Knowledge_Gaps.md)

يوضح هذا المستند التصنيف الدقيق لكل نظام فرعي وأداة وأصل وفق الأدلة المباشرة في الكود والمشاهد (وليس بحسب النوايا أو التوثيق القديم).

**مفاتيح التصنيف:**
- **مكتمل (`Complete`):** منفذ بالكامل، خالٍ من فجوات جوهرية، ومغطى باختبارات أو تشغيل فعلي.
- **جزئي (`Partial`):** جزء منه يعمل فعليًا وأجزاء أخرى ناقصة أو متوقفة أو مفكوكة الربط.
- **مخطط / خامل (`Planned / Dormant`):** الكود موجود لكنه غير مُفعَّل أو بلا مستدعين أو أصوله فارغة.
- **معطل / متعارض (`Broken / Conflicting`):** مسار لا يعمل بسبب خطأ برمجي أو تعارض مشاهد/أصول.
- **قديم / ميت (`Legacy / Dead`):** متروك من مراحل سابقة ولا يُستدعى أو يُقرأ فعليًا.

---

## 1. أنظمة النواة (`WorldFoundation.Kernel`)

| النظام | التصنيف | الأدلة والأسباب المختصرة |
|---|---|---|
| **الساعة، التقويم، المناخ الحتمي** (`WorldClockClimate`) | **مكتمل** | حتمي ومختبر بـ `FoundationTests` و`VillageTests` (`0` GC في المسار الساخن؛ `ElevationMeters` فقط مهملة في الحرارة و`WorldRestored` بلا مشتركين) |
| **الفيزيولوجيا والبقاء والوفيات** (`SurvivalSimulation.Step`) | **مكتمل** | يحسب الجوع، العطش، الحرارة، البلل، الأضرار، التعافي، والوفيات بدقة؛ يحتاج فقط إصلاح عزل النوم في العراء وتصنيف موت سوء التغذية |
| **الملاحة الجماعية (`CrowdNavigation`)** | **مكتمل** (مع عنق زجاجة) | A* ثماني الاتجاهات + حجز 3 خلايا + `FreeSweep` مختبر في `NavigationTests` (`0` GC)، لكنه $O(N^2)$ عند الأعداد الكبيرة |
| **الإدراك المعرفي والشائعات والمواثيق** (`SurvivalSocial`) | **مكتمل** | الاستكشاف، provenance، الحجب بالرؤية، القيل والقال، ومواثيق البحث مختبرة بـ `SocialTests` و`SocialLivenessTests` |
| **عقود العمل والمقايضة الثنائية** (`TryTrade`, `LaborContract`) | **جزئي** | المقايضة وتقاسم الحصاد يعملان؛ تمرد الاستغلال لا يزيل ملكية رب العمل، `CurrencyMode` والأسعار الديناميكية `CalculateDynamicPrice` مهملان |
| **الإيقاع اليومي والمنافع** (`DecideCircadian`) | **جزئي** | يعمل لحلقات اليوم/العمل/السوق، لكن حسابات المنافع معظمها مُتجاوزَة بالفترات الثابتة، والترقية السكنية لا تستهلك عملات |
| **الفصائل (`UpdateFactions`)** | **جزئي / متعارض** | تكوين 5 أنواع من الفصائل وتوزيع الحصص وتطبيق القانون يعمل؛ `UnifierLeague` غير مفعل، منطق `SyndicateGang` مقلوب (يختار المستغَلين)، والمركز يعاد ضبطه كل نبضة |
| **المستودع العام وثورات الاحتكار** | **معطل / غير قابل للوصول** | `WarehouseKeeper` الافتراضي `-1` ولا يُسند أبدًا $\leftarrow$ `WarehouseLocked` و`WarehouseRevolt` و`RebelParty` و`Lockpick` لا تنشط طبيعيًا |
| **الهجرة والنقل العالمي** (`WorldTransitState` vs `TransferMigrant`) | **جزئي / معطل جزئيًا** | القوافل والمهاجرون ينطلقون في `WorldTransit`، لكن `CompleteTransitArrival` تلوّث `profiles[]` ولا تصفّر `SocialAgentState` أو `Buried`، بينما `TransferMigrant` ميت |
| **التخفي، المهارات، والفرقة التكتيكية** | **جزئي** | الرؤية والضجيج وبعض المهارات تعمل؛ `SprintBurst` بلا سرعة، الحراس لا يحققون في `InvestigateX/Z`، `SharedInventory` ميت، `RecruitCompanion`/`DismissCompanion` بلا مستدعين، و`SquadControlled` تضيع عند الوصول |
| **المهام السببية (`CausalQuestNode`)** | **جزئي (نموذج صلب)** | قصة وحيدة صلبة (`"Save Sick Mother"`) معطلة حاليًا (`EnableStoryQuests: 0`) وبها خلل فحص `ObjectiveType` |
| **النظام البيئي الزراعي والحيواني والمرافق** | **مخطط / خامل** | `TickAgriculture`, `TickProcessingFacilities`, `TickFaunaEcosystem` تعمل على مصفوفات فارغة لأن `EnsureDefaultEcosystem()` ميتة و`BuildingOwnershipState.AddContribution()` بلا مستدعين |
| **السيادة الإقليمية والمطاردة (`TerritoryNodeRecord`)** | **مخطط / خامل** | فقط `EnsureInitialTerritories` و`ExpandResidentTerritoryCells` تعملان (`CascadeLiberation` لها مستدعٍ داخلي في `DissolveFaction`)؛ أما الواجهات الـ `6` (`Confederate`, `Subjugate`, `CollectVassalTribute`, `CreateClandestineCell`, `TryGetTerritoryForObserver`, `EvaluatePursuitKinematics`) فميتة بلا مستدعين |

---

## 2. أنظمة التشغيل والعرض والواجهات (`WorldFoundation.Runtime` & `Shaders`)

| النظام | التصنيف | الأدلة والأسباب المختصرة |
|---|---|---|
| **منفّذ العالم والجدولة الحية** (`WorldFoundationRunner`) | **مكتمل** | EMA budget وBack-pressure يعملان؛ لكن مع `SurvivalExperiment.asset` الحالي يدير قرى فارغة؛ و`Enable500Benchmark` عليه ميت |
| **موجّه المشاهد الإضافي** (`VillageSceneRouter`) | **جزئي / هش في البناء** | تحميل القرى بالمحرر يعمل (`EditorBuildSettings.asset` يضم الآن `12` مشهدًا منذ `2026-12-01 21:56`)؛ لكن حفظ موضع اللاعب مكسور (`CurrentVillage = -1` قبل الفحص)، ومسار `EnsureBootstrap` يعتمد على `Assets/Resources` الفارغ |
| **الحفظ والاسترجاع** (`FoundationPersistence` + `link.xml`) | **جزئي / هش** | الحفظ الذري والتحقق يعملان في الاختبارات، لكن `link.xml` ناقصة 17+ نوعًا، `SaveWorld` تجمد الخيط الرئيسي، والـ Views لا تتحدث عند `LoadWorld` |
| **بيئة القرية والإقلاع البديل** (`VillageEnvironment`) | **جزئي / متعارض** | السماء والضباب والشمس تعمل (رغم تنفيذها مرتين بالإطار)؛ الإقلاع البديل مكسور بالبناء (`Assets/Resources` فارغ)، و`Update` تنفّذ 3× `FindAnyObjectByType` كل إطار |
| **عرض الكبسولات والتملك** (`SurvivorView` + `VisionConeView`) | **جزئي / متعارض** | يعمل إذا توفرت `SurvivorProfile`s (غير متوفرة حاليًا)؛ يخالف الفصل بتعديل `Stamina`/`Posture`/`X/Z`؛ وفحص المستودع يقيس للسوق لا للمستودع |
| **عارض الفصائل والحيوانات** (`FactionTerritoryView` + `Authoring`) | **جزئي / معطل وظيفيًا** | مضاف تلقائيًا في التشغيل، لكن شفافية URP مكسورة، `PurgeAllDynamicZones` يخطئ البادئة، و`Physics.RaycastAll` يعمل كل إطار دون `Terrain` |
| **راسم الضوضاء التكتيكي** (`TacticalNoiseRenderer`) | **ميت بالمشاهد** | الكود جاهز لكنه غير مضاف في أي مشهد أو كود تهيئة |
| **الشخصيات المعيارية** (`ModularCharacterView`, `PlayerCharacterController`, `VillageNPCController`, `Shaders`) | **جزئي / منفصل** | يعمل بصريًا في `Proto_*` و`Sandyan` (حركة وتنوع DNA)، لكنه منفصل تمامًا عن `SurvivalSimulation` و`NavigationGrid`؛ ونظام أقنعة التغطية و`CharacterSkinEyeURP` ميتان |
| **واجهات المستخدم (`HUDs` الستة + `DialogueLexicon`)** | **جزئي / متعارض** | تعمل مع تداخل مستطيلات وتصادم مفاتيح؛ `CharacterSelectionModal` تحاول تملك `"v01_p01"` على الخريطة العامة؛ `DialogueLexicon.asset` ينقصها 12 نمطًا؛ `SocialJournalHud` به خلل زر 6 (`Smoke Bomb` -> `SprintBurst`) |
| **المكونات المهجورة (`SurvivalResourceView`, `RegionalEconomyAuthoring`, `ProtoVillageProfile`)** | **قديم / ميت** | لا تُقرأ أو لا تتواجد في التشغيل الفعلي (`RegionalEconomyAuthoring` لا تغذي النواة؛ `ProtoVillageProfile` write-only؛ `SurvivalResourceView` 0 مراجع) |

---

## 3. أدوات المحرر والمشاهد والبيانات (`Editor`, `Scenes`, `Assets`, `Tests`)

| المكون / الأصل | التصنيف | الأدلة والأسباب المختصرة |
|---|---|---|
| **مشهد الأساس `WorldFoundation.unity`** | **نشط (مع مخلفات)** | يعمل كنقطة إقلاع، لكنه يحمل 3 مثيلات `Player_Proto` مكررة معطلة، ويربط `SurvivalExperiment.asset` الفارغ |
| **مشاهد `Proto_01..10.unity`** | **نشط (نموذج أولي)** | تمثل القرى الحالية المرتبطة في `WorldDefinition.asset`؛ تفتقر تمامًا لـ `SurvivorView` و`ResourceSiteAuthoring` و`Terrain` و`NavMesh` المخبوز |
| **مشهد `Sandyan.unity` + `SandyanLevelBuilder`** | **معطل / متضخم ومهجور** | يتيم خارج التوجيه، `49.7 MB` بـ `49` لاعبًا و`259` NPC مكررين، بلا `Terrain`، وخلل حفظ قبل `OpenScene` |
| **خبز الملاحة `WorldNavigationBaker`** | **مكتمل تقنيًا / معطل بالبيانات** | الخوارزمية والتحقق دقيقان، لكنه يفشل/يتوقف مع وضع `SurvivalExperiment.asset` (`Omar`) ومشاهد `Proto_*` (0 موارد، 0 مساكن مخبوزة) |
| **اختبارات النواة المستقلة (`RunKernelTests.ps1` — 7 ملفات)** | **مكتملة (لم تُشغّل هنا لقيد القراءة فقط)** | تغطية ممتازة للنواة النقية (233 تحققًا مسجلة في `PerformanceNotes.md`) |
| **اختبارات وفحوصات Unity الحية (`LiveChecks` + `SceneAudit`)** | **معطلة / متعارضة مع الأصول الحالية** | تفترض وجود 10 قرى × 10–50 `SurvivorView` و6 مواقع موارد و5+ Colliders، ما لم يعد متحققًا في `Proto_01..10` و`Omar` |
