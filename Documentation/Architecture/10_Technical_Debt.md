# 10 — الديون التقنية والنقد المعماري (`Technical Debt & Critical Critique`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [03_System_Architecture.md](03_System_Architecture.md) | [09_Performance_Analysis.md](09_Performance_Analysis.md) | [11_System_Status.md](11_System_Status.md)

يقوم هذا التقييم على **مراجعة صارمة وموضوعية للتنفيذ الفعلي** دون النظر إلى نيات التوثيق أو حجم الأكواد. كل مشكلة موثقة بالملف ورقم السطر.

---

## 1. مشكلات حرجة (`Critical`) — تعطل وظيفي مباشر أو فساد بيانات أو مخاطر بناء

1. **انقسام البنية إلى عالمين منفصلين وفراغ بيانات التجربة الحالية:**
   - **الأدلة:** `WorldDefinition.asset:22-262` و`WorldFoundation.unity:7267-7277` يوجّهان إلى 10 مشاهد `Proto_01..10.unity` (`VillageNPCController` + `ModularCharacterView`) بلا أي `SurvivorView` أو `ResourceSiteAuthoring` أو `Terrain`؛ بينما `SurvivalExperiment.asset:48-81` يحتوي قرية واحدة `Omar` بـ `Profiles: []` و`Placements: []` و`Resources: []`؛ ومجلدا `Population/Profiles` و`Population/Navigation` فارغان.
   - **الأثر:** المحاكاة عند تشغيل `WorldFoundation.unity` تُنتج 10 قرى فارغة (`0` سكان، `0` موارد)، وبوابة الاختيار `CharacterSelectionModal` تجمّد اللعبة لانتظار تملك `"v01_p01"` غير الموجود.

2. **اعتماد البناء بالكامل على حقن `#if UNITY_EDITOR` وغياب الأصول من `Resources`:**
   - **الأدلة:** بعد التحديث المسجل بتاريخ `2026-12-01 21:56` أصبح `ProjectSettings/EditorBuildSettings.asset:6-43` يضم `12` مشهدًا مفعّلًا (بما فيها `Sandyan.unity` المعزول عن `WorldDefinition.asset`)، بينما يظل تحميل القرى في `VillageSceneRouter.cs:103-116` يُعدّل قائمة المحرر في `#if UNITY_EDITOR`، ويعتمد الإقلاع البديل في `VillageEnvironment.cs:84, 98-99` على `Resources.Load` في وقت يحتوي `Assets/Resources/` على `0` ملفات.
   - **الأثر:** **فشل مسار البوتستراب في أي Build مستقل (Standalone Player)** وعدم اتساق قائمة مشاهد البناء (`Sandyan.unity` مسجل في `EditorBuildSettings` دون ربطه بـ `WorldDefinition` أو `VillageSceneRouter`).

3. **تلف حالة السكان والمصفوفات المشتركة أثناء الهجرة وتحميل الحفظ (`SurvivalSimulation.cs`):**
   - **أ. تلوث مصفوفة `profiles[]` (`L61, 2545`):** عند `homogeneousCohort == true` تشير كل `villageProfiles[i]` إلى المرجع ذاته `this.profiles`. استدعاء `CompleteTransitArrival` (`L2545`: `villageProfiles[targetV][targetP] = profile;`) يكتب فوق `this.profiles[targetP]`، مفسدًا ملفات الشخصيات في القرى الأخرى!
   - **ب. تحطّم الاستعادة بعد التوسعة (`L799-805`):** `RestoreSave` ينشئ `habitats[i].Placements = new SurvivorPlacement[source.Residents.Length]` بعناصر `null` كلها إذا زاد عدد السكان عبر `ExpandVillageSlot`، ثم يرمي `NullReferenceException`؛ كما أن `ValidateSocial` (`SurvivalSocial.cs:2674`) يرفض أي توسعة.
   - **ج. ترك `Buried == true` وتشابك المهاجرين (`CompleteTransitArrival:2497-2545`):** إعادة استخدام خانة مدفونة لا تصفّر `Buried` أو `SocialAgentState` (لأن `TransferMigrant` ميت)، فيفشل `ValidateSave` (`L698`: `s.Alive && s.Buried`)؛ والأسوأ أن `Arrival` يسبق لحاق القرية الهدف بالزمن في `UpdateRealtime()` كاسرًا تكافؤ LOD، بينما `MigrationTargetVillage` يُسند من فهرس `world.Villages` ويُستخدم على `states[]` (`Decisions:858-904`).

4. **تخريب مشهد `Sandyan.unity` (49.7 MB) بأمر البناء التلقائي (`SandyanLevelBuilder` + `CharacterSetupBuilder`):**
   - **الأدلة:** `SandyanLevelBuilder.cs:99` يستدعي `CharacterSetupBuilder.SetupPlayerAndNPC()` **قبل** `SaveScene` في `L106`. تقوم `PlaceCharactersInScene()` (`CharacterSetupBuilder.cs:821`) بفتح `Sandyan.unity` عبر `OpenSceneMode.Single` فتمسح التضاريس والمباني المنشأة بالذاكرة، وتستعمل `GameObject.Find` في `L826-880` فتحذف نسخة واحدة فقط بالاسم!
   - **الأثر:** بقاء `Sandyan.unity` بـ `0` `Terrain` (مع بقاء `Flat_Ground_Fallback`), وتراكم `49` `Player_Knight` و`259` `NPC_Villager_*` (`49.7 MB`)، وتحفيز ذلك تلقائيًا عبر `[InitializeOnLoad]` (`SandyanLevelBuilder.cs:11-26`).

5. **نقص 17+ نوعًا متسلسلًا من `link.xml` (`Assets/_Project/Foundation/Runtime/link.xml`):**
   - **الأدلة:** يحفظ 17 نوعًا فقط من `Kernel` ويغفل `FactionState`, `TerritoryNodeRecord`, `WaterSourceSiteRecord`, `AgriculturalPlotRecord`, `FaunaStateRecord`, `BuildingOwnershipState`, `CoOwnerRecord`, `NoiseEvent`, `CausalQuestNode`, `PlayerSquadState`, `PlayerSquadInventory`, `SquadMember`, `ShadowActionRecord`, `WorldTransitState`, `TravelerRecord`, `TradeCargo`, `TacticalSkillRecord`.
   - **الأثر:** خطر `IL2CPP Managed Stripping` وكسر حفظ/استرجاع `Newtonsoft.Json` في النسخ المترجمة AOT.

6. **استمرار تسرب الحالة والـ LOD بسبب `TickCausalQuests` و`WorldTransit`:**
   - **الأدلة:** `TickCausalQuests` (`SurvivalSimulation.cs:412`) يُستدعى داخل `CatchUp` لكل قرية (`V` مرات بالنبضة الواحدة!) رغم أن `Quests` مصفوفة عالمية واحدة (`L18`).

---

## 2. مشكلات عالية الخطورة (`High`) — عيوب معمارية وأخطاء منطق واختناقات قابلة للانفجار

### أ. الكلاس الإلهي (`God Class`) والترابط المفرط
1. **`SurvivalSimulation` (6,956 سطرًا عبر 3 ملفات):** يجمع 9 أنظمة في صنف `partial` واحد مع حرية تعديل متبادلة للمصفوفات الخاصة، مما يمنع اختبار أو استبدال أي نظام فرعي بمعزل عن الباقي.
2. **`SocialJournalHud` (1,216 سطرًا):** يجمع لوحة السجل + الانتقاء ثلاثي الأبعاد + شريط الـ Avatar + شريط المهارات `[1..6]` وتنفيذها + متتبع المهام + لافتة `[E]`.
3. **اختراق حدود المحاكاة والعرض (`Presentation Mutating Simulation`):**
   - `SurvivorView.cs` يكتب `Stamina` (متسابقًا مع `UpdateTacticalPerception`), `Posture`, `IsPossessed`, `X/Z`, ويدفع الضوضاء كل إطار أثناء الركض.
   - `SurvivalComparisonHud.cs:15,17,24` و`FoundationPersistence.cs:24` يستدعيان `SurvivalSimulation.Update(...)` قسرًا على الخيط الرئيسي.
   - `PlayerSquadHud.cs:250` يغيّر `Time.timeScale = 0.2f` مباشرةً.
   - `CharacterSelectionModal.cs:96-99` يفرض `runner.Paused = true` كل إطار.

### ب. ازدواجية الملكية وتكرار الهياكل والمنطق (`Data & Logic Duplication`)
1. **ازدواجية ميتة في `SocialHabitatState` (`SocialModels.cs:392-404`) مقابل `HabitatState` (`SurvivalModels.cs:576-590`):** تكرار كامل لمصفوفات `WaterSources`, `AgriculturalPlots`, `Fauna`, و4 حقول `*Ownership`، مع استنساخها وتنظيفها في `Copy`/`TerminateSurvivor` رغم أن `SocialHabitatState` لا تُقرأ أبدًا.
2. **ازدواجية مكسورة في `SocialAgentState` (`SocialModels.cs:252-255`) مقابل `SurvivorState`:** `IsPossessed`, `Posture`, `AlertState`, `IsUnconscious` تُحدَّث في `SurvivorState` دون مزامنة موحدة مع `SocialAgentState`، مما يجمّد `DecideCircadian`/`DecideSocial` عندما يترك `SwitchControlledSquadMember` القيمة `a.IsPossessed = true`.
3. **نسختا خط رؤية مستقلتان:** `SurvivalSimulation.HasLineOfSight` (Bresenham, `L997`) مقابل `SurvivalSocial.Visible` (step sampling, `L401`).
4. **تكرار منطق واسع:** `UpdateFactions` يكرر قالب تأسيس الفصيل 6 مرات، `DecideSocial` يكرر منطق الحصاد وتوزيع العقود للماء والغذاء (~160 سطرًا)، `ExchangeTopic`/`Exchange` تكرران نفس التبادل، و`VillageEnvironment.Update()` + `VillageSceneRouter.Update()` تكرران `Present()` مرتين كل إطار.

### ج. عيوب ميكانيكية وأخطاء برمجية مؤكدة
1. **ضياع حفظ موضع اللاعب عند مغادرة القرية (`VillageSceneRouter.cs:75,78,81`):** `CurrentVillage = -1` يُنفَّذ قبل فحص `CurrentVillage == PlayerHomeVillageIndex`.
2. **مسح حالة الغثيان فورًا (`SurvivalSocialDecisions.cs:399-401`):** `s.Action = SickNauseated;` متبوعة فورًا بـ `CancelGoal()` التي تضع `Action = Idle`.
3. **فقدان `SquadControlled` في المرافقين (`SurvivalSimulation.cs:549`):** `SocialArrival` تضع `s.Action = Idle` عند بلوغ الوجهة مع `DiscoveryEnabled=true`.
4. **تصنيف موت سوء التغذية كـ `ColdExposure` (`SurvivalSimulation.cs:572, 614`)** وتجاهل شرط `!atHome` أثناء النوم (`L577-586`: `sheltered = sleeping || ...` مما يمنح عزل المأوى المعين — بما فيه عزل `House` الكامل `1.2` لمن سكنه بيت — رغم نومه في العراء).
5. **أخطاء الواجهة والأوامر:**
   - `SocialJournalHud`: الزر `6` مكتوب عليه `"Smoke Bomb"` وينفذ `SprintBurst` (`L23,259`)؛ مدى `SilentTakedown` بالواجهة `2.5m` والنواة `2.0m` (`L287` مقابل `SurvivalModels:553`)؛ وأسماء لوحات التنظيف في `VillageEnvironment.PurgeAllVisualEntities:424` لا تطابق أسماءها الحقيقية.
   - `SurvivorView:654-656`: يقيس مسافة تفاعل سرقة المستودع نحو `MarketX/Z` بينما النواة تفحص `WarehouseX/Z` (~26m فرقًا في `Sandyan`).
   - `PlayerSquadHud:454`: عطل `cachedActive` يخفي نص `[+ RECRUITABLE]`.
   - `VillageCamera:101` + `PlayerCharacterController:69` + `VisionConeView:114` + `PlayerSquadHud:201-239`: تضارب اختصارات `[Tab]`, `[Ctrl+1..4]`, `[Esc]`, وتحرك اللاعب بدون التفات لزاوية الكاميرا أو وجود التصادم/الـ NavGrid.
   - `VillageNPCController:78,91`: `return` مبكر يترك `Animator` عالقًا على المشي أثناء التوقف.
6. **أخطاء الفصائل والمستودع (`SurvivalSocial.cs`):**
   - `WarehouseKeeper` دائمًا `-1` $\leftarrow$ ثورات المستودع و`RebelParty` و`Lockpick` مستحيلة الحدوث.
   - `SyndicateGang` يقيس ضحايا الاستغلال كقادة وأعضاء للعصابة (`L1427,1442`).
   - معدلات فصائل ومخبز ثابتة لكل نبضة بدون ضرب في `StepMinutes` / `hours` (تتضاعف 60× بالافتراضي `StepMinutes = 1/60`).
   - `DecideWorkShift:1224-1225`: تمرد العامل لا يزيل `OwnedResource` من رب العمل.
   - `FactionTerritoryView:82`: `PurgeAllDynamicZones()` تبحث عن بادئات خاطئة (`"Territory_"` بدل `"TerritoryZone_"`).
7. **اختناقات $O(N^2)$:** في `FreeSweep`, `SocialTick`, `ChooseContact`, `UpdateTacticalPerception`, و`Physics.RaycastAll` كل إطار في `FactionTerritoryAuthoring.GetTerrainHeight` عند غياب `Terrain.activeTerrain`.

---

## 3. مشكلات متوسطة الخطورة (`Medium`) — تعقيد، تجريد مفرط، ومظللات معطوبة

1. **مخالفة عقد الـ Shaders والمواد (`CharacterBodyMaskURP`, `CharacterWardrobeMaskURP`, `CharacterSkinEyeURP`):**
   - `32` مادة ملابس/شعر/عيون `M_MPFB_*.mat` تستخدم `CharacterWardrobeMaskURP` (`34` مادة إجمالًا بعد احتساب `Body` و`Lips`)، وتحمل `19` مادة منها `m_InvalidKeywords` غير فارغة (`13` نظيفة `[]`) لتجاهل `_NORMALMAP` و`_ALPHATEST_ON`؛ المظللان النشطان يفتقدان `DepthOnly`/`DepthNormals` ولا يستقبلان ظلالًا ولا يحسبان `_Smoothness`، بينما `CharacterSkinEyeURP` (الأغنى جودةً) معزول تمامًا.
   - شفافية `URP/Unlit` مكسورة في `FactionTerritoryAuthoring`, `VisionConeView`, و`TacticalNoiseRenderer` (غياب `_SrcBlend`/`_DstBlend` وتجاهل Vertex Colors)، مع تسريب `Material` في الثلاثة + `PlayerSquadHud`.
2. **تجريدات وميزات غير مكتملة أو ميتة:**
   - واجهات السيادة الإقليمية الـ `6` غير المستدعاة (`ConfederateTerritory`, `SubjugateTerritory`, `CollectVassalTribute`, `CreateClandestineCell`, `TryGetTerritoryForObserver`, `EvaluatePursuitKinematics` في `SurvivalSocial.cs:171-384`؛ بينما `CascadeLiberation` يستدعيها `DissolveFaction` في `L865`) + `BuildingOwnershipState.AddContribution` + `CheckCivicInfrastructureProgression` + `EnsureDefaultEcosystem` + `RecruitCompanion`/`DismissCompanion` + `TravelThroughGateToVillage` + `FactionKind.UnifierLeague` + `PlayerSquadState.SharedInventory`.
   - نظام `2D Coverage Mask` (`ApplyMergedMaskToRenderer`, `SlotLayerOrders`) ميت في `ModularCharacterView`؛ و`ApplySubmeshMask` يمسح `SK_Hide_Feet` لـ `0` في `Luxury`.
3. **أخطاء فهرسة بين السكان والملفات (`Profiles[]` vs `Residents[]`):**
   - `FactionTerritoryView`, `SocialJournalHud`, و`SurvivalEditors` تفهرس `Profiles[]` بمؤشر الساكن `ResidentIndex` أو العكس، وهو افتراض ينكسر مع التوسيع أو عدم تجانس السكان.
4. **عدم تطابق `DialogueLexicon`:** 39 نوع حدث $\rightarrow$ 34 في `SetDefaults()` $\rightarrow$ 27 فقط في `DialogueLexicon.asset`.
5. **نقاط فشل ونسخ أصول مباشرة:** `SurvivalExperiment.Create()` تمرر `NavigationGrid` بالمرجع (خطر تلويث الأصل) و`Apply500BenchmarkConfiguration()` تعدّل الأصل؛ و`PrototypePlaygroundBuilder.cs:31` يشير لمسار كتالوج خاطئ؛ و`WorldFoundation.unity` يحوي 3 نسخ معطلة زائدة من `Player_Proto`.
6. **تداخلات واجهة المستخدم:** تداخل مستطيلات `TacticalAvatarBar`, `WorldTravelersHud`, `CausalQuestTracker`, `FactionTerritoryView` مع `Top Bar` في `WorldFoundation.unity`؛ وحاويات Canvas مختلفة المقياس (`1600x900` مقابل `1920x1080`).

---

## 4. مشكلات منخفضة الخطورة (`Low`) — تعليقات مضللة ومخلفات وتسميات

1. **مخلفات جذرية:** `.csproj` قديمة (`PersistentWorldSim.Core.csproj`, `Assembly-CSharp*.csproj`, `glTFast.*`, `ProBuilder.*`) و`SchedulingTests/Temp/`.
2. **التفاف `.tmp.prefab` في بناء الـ Prefabs:** `CharacterSetupBuilder.cs:354-358` يحفظ التحديثات عبر ملف مؤقت `tmpPath` ثم `File.Copy` مع حذف المؤقت (أما الـ `.prefab` النهائية المحفوظة على القرص بتاريخ `2026-12-01 21:55–21:56` فباتت تحمل اسمًا نظيفًا: `Prefab_PlayerCharacter` و`Prefab_VillageNPC`).
3. **تعليقات مضللة لا تطابق الكود:**
   - `CharacterDNA.cs:31` يدّعي `"25-byte value struct"` (الفعلي `49` بايت) و`L357` يدّعي `"Zero allocations"` (`GenerateRandom` يخصص `new System.Random`).
   - `SurvivorState` (`SurvivalModels.cs:463-475`) يدّعي `"Blittable, 8-byte aligned"` داخل `class` يحوي `string` ومصفوفات.
   - `ModularCharacterView.cs:69, 685` يدّعي `"7 Slots"` و`"49 BlendShape"` (الفعلي `8` و`66`).
   - `CharacterSetupBuilder.cs:864` يدّعي `"283-item wardrobe"` (الفعلي `15`).
   - `VillageNPCController.cs:9` يدّعي `"zero garbage collection"` (`Start` يخصص `List<Vector3>`).
4. **أصول وملفات ميتة بالكامل:** `SurvivalResourceView.cs`, `RegionalEconomyAuthoring.cs`, `ProtoVillageProfile.cs` (عدا الكتابة من المحرر), `InputSystem_Actions.inputactions`, `Assets/HDRPDefaultResources`, `Assets/TerrainSampleAssets`, `M_ManBase_Skin.mat`.

---

## 5. قرارات حالية قد تعيق التطوير مستقبلًا (`Future Blockers`)

1. **إدخال `partial class SurvivalSimulation` في كل الميزات الجديدة:** سيؤدي استمرار الإضافة إليه (حاليًا ~7,000 سطر) إلى تضخم متزايد في الاقتران واستحالة صيانة الملكية أو تقسيم المهام أو التوازي مستقبلاً.
2. **حفظ الحالة الكاملة عبر انعكاس `Newtonsoft.Json` على مصفوفات متشابكة الحجم:** أي تغيير في عدد السكان أو أنواع العناصر سيكسر `ConfigurationHash` (`ComputeHash` باستخدام Reflection) ويبطل ملفات الحفظ دون آلية ترحيل (`Migration`)، بينما `link.xml` ناقصة.
3. **استمرار تطور شخصيات `ModularCharacterView` بمعزل تام عن `SurvivorView`:** دمج المحاكاة مع الشخصيات ثلاثية الأبعاد لاحقًا سيتطلب بناء طبقة ربط أو إعادة توحيد للتحكم (`PlayerCharacterController` vs `SurvivorView.Possess`), والملاحة (`NavigationGrid` vs `Transform`), والحركة (`Animator` vs كبسولات).
